using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    public sealed class AsusProtocol : HidProtocol
    {
        public override string Name { get { return "ASUS HID"; } }
        public override bool Matches(DeviceGroup group)
        {
            if (group.Vid != 0x0B05) return false;
            string name = (group.Name + " " + group.Product).ToLowerInvariant();
            return name.Contains("rog") || name.Contains("asus") || name.Contains("tuf") || name.Contains("strix")
                || name.Contains("delta") || name.Contains("cetra") || name.Contains("pelta") || name.Contains("clavis")
                || name.Contains("harpe") || name.Contains("gladius") || name.Contains("keris") || name.Contains("chakram")
                || name.Contains("spatha") || name.Contains("pugio") || name.Contains("azoth") || name.Contains("falchion");
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => i.FeatureLength >= 6 && (i.UsagePage >= 0xFF00 || i.UsagePage == 0x0001)).OrderByDescending(i => i.UsagePage >= 0xFF00).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                foreach (byte reportId in new byte[] { 0x00, 0x02, 0x03, 0x05 })
                {
                    byte[] response;
                    if (!Transact(iface, BuildRequest(iface.FeatureLength, reportId), out response)) continue;
                    bool charging, full;
                    int? percent = ParseBattery(response, out charging, out full);
                    if (!percent.HasValue) continue;
                    return Result(percent, charging, full, false, Name, "ASUS 0x12/0x07 · 报告 ID " + reportId);
                }
            }
            var outputCandidates = group.Interfaces.Where(i => i.OutputLength >= 6 && i.UsagePage >= 0xFF00).OrderByDescending(i => i.OutputLength).ToList();
            foreach (HidInterfaceInfo iface in outputCandidates)
            {
                foreach (byte reportId in new byte[] { 0x00, 0x02, 0x03, 0x05 })
                {
                    byte[] response;
                    if (!TransactOutput(iface, BuildRequest(iface.OutputLength, reportId), out response)) continue;
                    bool charging, full;
                    int? percent = ParseBattery(response, out charging, out full);
                    if (!percent.HasValue) continue;
                    return Result(percent, charging, full, false, Name, "ASUS 0x12/0x07 · OUT 报告 ID " + reportId);
                }
            }
            return null;
        }

        public static byte[] BuildRequest(int featureLength, byte reportId)
        {
            var buffer = new byte[Math.Max(6, featureLength)];
            buffer[0] = reportId; buffer[1] = 0x12; buffer[2] = 0x07;
            return buffer;
        }

        public static int? ParseBattery(byte[] response, out bool charging, out bool full)
        {
            charging = false; full = false;
            if (response == null || response.Length < 6 || response[1] != 0x12 || response[2] != 0x07) return null;
            int percent = response[5];
            if (percent < 0 || percent > 100) return null;
            charging = response.Length > 10 && response[10] != 0;
            full = charging && percent >= 100;
            return percent;
        }

        private static bool Transact(HidInterfaceInfo iface, byte[] request, out byte[] response)
        {
            response = null; string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null || !handle.SetFeature(request)) return false;
                Thread.Sleep(140);
                var buffer = new byte[request.Length];
                buffer[0] = request[0];
                if (!handle.GetFeature(buffer)) return false;
                response = buffer;
                return true;
            }
        }

        private static bool TransactOutput(HidInterfaceInfo iface, byte[] request, out byte[] response)
        {
            response = null; string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return false;
                bool sent = handle.Write(request, 500) || handle.SetOutputReport(request);
                if (!sent) return false;
                Thread.Sleep(160);
                int readLength = Math.Max(6, Math.Max(request.Length, iface.InputLength));
                response = handle.Read(readLength, 500);
                if (response == null)
                {
                    var buffer = new byte[readLength];
                    if (handle.GetInputReport(buffer)) response = buffer;
                }
                return response != null;
            }
        }
    }

    public sealed class MchoseProtocol : HidProtocol
    {
        private const byte ReportCommand = 0x11, ReportInput = 0x13, PushStatus = 0xE2, CmdProfileReload = 0x0B, ReloadSub = 0xAA;
        private static readonly ushort[] VendorIds = new ushort[] { 0x3837, 0x5253 };

        public override string Name { get { return "MCHOSE 2.4G"; } }
        public override bool Matches(DeviceGroup group) { return VendorIds.Contains(group.Vid) && group.Interfaces.Any(i => i.UsagePage == 0xFF01); }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.Where(i => i.UsagePage == 0xFF01).OrderByDescending(i => i.InputLength >= 20).FirstOrDefault();
            if (iface == null) return null;
            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return null;
                int readLength = Math.Max(21, iface.InputLength);
                ProbeResult pending = ReadStatus(handle, group, readLength, 2, 180);
                if (pending != null) return pending;
                byte[] packet = BuildBatteryRequest(iface.OutputLength);
                bool sent = handle.Write(packet, 700) || handle.SetOutputReport(packet) || handle.SetFeature(packet);
                if (!sent) return null;
                Thread.Sleep(40);
                ProbeResult status = ReadStatus(handle, group, readLength, 12, 250);
                if (status != null) return status;
                if (group.Known != null && group.Known.Wireless)
                    return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
                return null;
            }
        }

        internal static byte[] BuildBatteryRequest(int outputLength)
        {
            int length = outputLength >= 3 && outputLength <= 21 ? outputLength : 21;
            var packet = new byte[length];
            packet[0] = ReportCommand;
            for (int i = 1; i < packet.Length; i++) packet[i] = 0xFF;
            packet[1] = (byte)(CmdProfileReload ^ 0xFF);
            if (packet.Length > 2) packet[2] = (byte)(ReloadSub ^ 0xFF);
            return packet;
        }

        internal static ProbeResult ParseStatus(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 3) return null;
            int offset = buffer[0] == ReportInput ? 1 : buffer[0] == PushStatus ? 0 : -1;
            if (offset < 0 || buffer.Length - offset < 17) return null;
            var data = new byte[buffer.Length - offset];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(buffer[offset + i] ^ 0xFF);
            if (data[0] != PushStatus) return null;
            int percent = data[4];
            bool charging = data[3] != 0;
            string name = ReadName(data);
            if (data[9] == 0 && data[6] == 0)
                return Result(null, false, false, true, "MCHOSE 2.4G", "设备休眠");
            if (data[9] == 0) return null;
            if (percent < 0 || percent > 100) return null;
            ProbeResult result = Result(percent, charging, percent >= 100, false, "MCHOSE 2.4G", "2.4G 接收器");
            result.ModelName = group != null && group.Known != null ? group.Known.Name : (string.IsNullOrEmpty(name) ? (group != null ? group.Name : "MCHOSE") : name);
            return result;
        }

        private static ProbeResult ReadStatus(HidHandle handle, DeviceGroup group, int length, int attempts, int timeoutMs)
        {
            for (int i = 0; i < attempts; i++)
            {
                byte[] response = handle.Read(length, timeoutMs);
                ProbeResult parsed = ParseStatus(response, group);
                if (parsed != null) return parsed;
            }
            return null;
        }

        private static string ReadName(byte[] data)
        {
            var chars = new List<char>();
            for (int i = 9; i < Math.Min(17, data.Length); i++)
            {
                byte b = data[i];
                if (b == 0) break;
                if (b >= 0x20 && b <= 0x7E) chars.Add((char)b);
            }
            return new string(chars.ToArray()).Trim();
        }
    }

    public sealed class LamzuProtocol : HidProtocol
    {
        public override string Name { get { return "Lamzu HID"; } }
        public override bool Matches(DeviceGroup group) { return group.Vid == 0x373E || group.Vid == 0x37B0; }

        public override ProbeResult Probe(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => i.FeatureLength >= 9).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = BuildRequest(iface.FeatureLength);
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null || !handle.SetFeature(request)) continue;
                    Thread.Sleep(140);
                    var response = new byte[request.Length];
                    if (!handle.GetFeature(response)) continue;
                    bool charging;
                    int? percent = ParseBattery(response, out charging);
                    if (!percent.HasValue) continue;
                    return Result(percent, charging && percent.Value < 100, charging && percent.Value >= 100, false, Name, "Lamzu 0x83 特性报告");
                }
            }
            if (group.Known != null && group.Known.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
            return null;
        }

        public static byte[] BuildRequest(int featureLength)
        {
            var report = new byte[Math.Max(65, featureLength)];
            report[0] = 0x00; report[3] = 0x02; report[4] = 0x02; report[6] = 0x83;
            return report;
        }

        public static int? ParseBattery(byte[] response, out bool charging)
        {
            charging = false;
            if (response == null || response.Length < 9 || response[1] != 0xA1 || response[6] != 0x83) return null;
            charging = response[7] == 0x01;
            int percent = response[8];
            if (percent < 0 || percent > 100) return null;
            return percent;
        }
    }

    public sealed class HyperXProtocol : HidProtocol
    {
        private static readonly ushort[] FlightPids = new ushort[] { 0x0E90, 0x1723, 0x1749, 0x16C4, 0x1718 };
        private static readonly ushort[] FlightThresholds = new ushort[] { 3328, 3584, 3674, 3704, 3732, 3744, 3754, 3764, 3774, 3784, 3794, 3804, 3824, 3840, 3860, 3890, 3910, 3940, 3960, 3970 };
        private static readonly byte[] FlightPercents = new byte[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100 };

        public override string Name { get { return "HyperX HID"; } }
        public override bool Matches(DeviceGroup group)
        {
            if (group.Vid != 0x03F0 && group.Vid != 0x0951) return false;
            if (group.Known != null && group.Known.Kind == DeviceKind.Headset && !group.Known.Wireless) return false;
            if (FlightPids.Contains(group.Pid) || group.Pid == 0x098D || group.Pid == 0x05B7) return true;
            string name = (group.Name + " " + group.Product).ToLowerInvariant();
            return name.Contains("hyperx") || name.Contains("cloud");
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (FlightPids.Contains(group.Pid)) return ProbeFlight(group);
            if (group.Pid == 0x05B7) return ProbeCloudIII(group);
            return ProbeAlpha(group);
        }

        private ProbeResult ProbeFlight(DeviceGroup group)
        {
            var small = group.Interfaces.Where(i => i.OutputLength >= 5 && i.OutputLength <= 32).OrderBy(i => Math.Abs(i.OutputLength - 20)).ThenByDescending(i => i.UsagePage == 0xFF90).ToList();
            foreach (HidInterfaceInfo iface in small)
            {
                int length = Math.Max(20, iface.OutputLength);
                var request = new byte[length];
                request[0] = 0x21; request[1] = 0xFF; request[2] = 0x05;
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null || (!handle.Write(request, 500) && !handle.SetFeature(request))) continue;
                    byte[] response = handle.Read(length, 700);
                    int percent; bool charging, full;
                    if (!ParseFlight20(response, out percent, out charging, out full)) continue;
                    return Result(percent >= 0 ? (int?)percent : null, charging, full, false, Name, charging ? "HyperX Cloud Flight · 充电中" : "HyperX Cloud Flight 20 字节电量包");
                }
            }
            var candidates = group.Interfaces.Where(i => i.OutputLength >= 64).OrderByDescending(i => i.UsagePage == 0xFF00).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                var request = new byte[Math.Max(64, iface.OutputLength)];
                request[0] = 0x21; request[1] = 0xFF; request[2] = 0x05;
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null || (!handle.Write(request, 500) && !handle.SetFeature(request))) continue;
                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
                    while (DateTime.UtcNow < deadline)
                    {
                        byte[] response = handle.Read(64, 250);
                        if (response == null) continue;
                        int percent; bool charging;
                        if (!ParseFlight(response, out percent, out charging)) continue;
                        return Result(percent >= 0 ? (int?)percent : null, charging, false, false, Name, charging ? "HyperX Cloud Flight · 充电中" : "HyperX Cloud Flight 电量包");
                    }
                }
            }
            if (small.Count > 0 || candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        public static bool ParseFlight20(byte[] response, out int percent, out bool charging, out bool full)
        {
            percent = -1; charging = false; full = false;
            if (response == null || response.Length < 5 || response[0] != 0x21 || response[1] != 0xFF || response[2] != 0x05) return false;
            int state = response[3];
            int gauge = response[4] != 0 ? response[4] : state;
            if (state == 0x10)
            {
                if (gauge >= 11) { percent = 100; full = true; } else { charging = true; }
                return true;
            }
            if (state == 0x0F)
            {
                if (gauge >= 130) percent = 100; else if (gauge >= 120) percent = 95; else if (gauge >= 100) percent = 90; else if (gauge >= 70) percent = 85; else if (gauge >= 50) percent = 80; else if (gauge >= 20) percent = 75; else percent = 70;
                return true;
            }
            if (state == 0x0E)
            {
                if (gauge > 240) percent = 65; else if (gauge >= 220) percent = 60; else if (gauge >= 208) percent = 55; else if (gauge >= 200) percent = 50; else if (gauge >= 190) percent = 45; else if (gauge >= 180) percent = 40; else if (gauge >= 169) percent = 35; else if (gauge >= 159) percent = 30; else if (gauge >= 148) percent = 25; else if (gauge >= 119) percent = 20; else if (gauge >= 90) percent = 15; else percent = 10;
                return true;
            }
            return false;
        }

        public static bool ParseFlight(byte[] response, out int percent, out bool charging)
        {
            percent = -1; charging = false;
            if (response == null || response.Length < 5 || response[0] != 0x21 || response[1] != 0xFF || response[2] != 0x05) return false;
            int upper = response[3], lower = response[4];
            if ((upper == 16 && lower >= 20) || upper >= 17) { charging = true; return true; }
            int millivolts = (upper << 8) | lower, index = 0;
            for (int i = 0; i < FlightThresholds.Length; i++) { if (millivolts >= FlightThresholds[i]) index = i; else break; }
            percent = FlightPercents[index];
            return true;
        }

        private ProbeResult ProbeAlpha(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => i.OutputLength >= 3).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = Pad(new byte[] { 0x21, 0xBB, 0x0B }, Math.Max(3, iface.OutputLength));
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null || (!handle.Write(request, 500) && !handle.SetOutputReport(request) && !handle.SetFeature(request))) continue;
                    byte[] response = handle.Read(10, 700);
                    int? percent = ParseAlpha(response);
                    if (!percent.HasValue) continue;
                    return Result(percent, false, percent.Value >= 100, false, Name, "HyperX 0x21BB0B");
                }
            }
            if (group.Known != null && group.Known.Kind == DeviceKind.Headset) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        public static int? ParseAlpha(byte[] response)
        {
            if (response == null || response.Length < 4 || response[2] != 0x0B) return null;
            int percent = response[3];
            if (percent < 0 || percent > 100) return null;
            return percent;
        }

        private ProbeResult ProbeCloudIII(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => i.OutputLength >= 62).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    int? percent = QueryCloudIII(handle, iface.OutputLength, iface.FeatureLength, 0x89, 0x0D);
                    if (!percent.HasValue) continue;
                    int? chargingValue = QueryCloudIII(handle, iface.OutputLength, iface.FeatureLength, 0x8A, 0x0C);
                    bool charging = chargingValue.HasValue && chargingValue.Value == 1;
                    return Result(percent, charging && percent.Value < 100, charging && percent.Value >= 100, false, Name, "HyperX Cloud III 0x66");
                }
            }
            if (group.Known != null && group.Known.Kind == DeviceKind.Headset) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private static int? QueryCloudIII(HidHandle handle, int reportLength, int featureLength, byte command, byte expected)
        {
            int length = Math.Max(62, reportLength);
            var request = new byte[length];
            request[0] = 0x66; request[1] = command;
            if (!handle.Write(request, 500) && !handle.SetOutputReport(request))
            {
                if (featureLength < 5) return null;
                request = Pad(request, Math.Max(featureLength, length));
                if (!handle.SetFeature(request)) return null;
            }
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = handle.Read(62, 250);
                if (response != null && response.Length >= 5 && response[1] == expected)
                {
                    if (expected == 0x0C) return response[2];
                    int percent = response[4];
                    if (percent >= 0 && percent <= 100) return percent;
                }
            }
            return null;
        }
    }
}
