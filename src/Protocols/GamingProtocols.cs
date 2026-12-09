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
        private const byte ReportCommand = 0x11, ReportLong = 0x12, ReportInput = 0x13, PushStatus = 0xE2;
        private const byte CmdStatus = 0x06, CmdProfileReload = 0x0B, ReloadSub = 0xAA;
        private static readonly HashSet<ushort> Realtek3837Pids = new HashSet<ushort>(new ushort[]
        {
            0x1001, 0x4150, 0x4022, 0x1009, 0x100A, 0x100B, 0x100C, 0x4018
        });
        private static readonly HashSet<ushort> A5Gen1Pids = new HashSet<ushort>(new ushort[]
        {
            0xF013, 0xF015, 0xF019
        });

        public override string Name { get { return "MCHOSE 2.4G"; } }

        internal static bool IsRealtekMouseTarget(DeviceGroup group)
        {
            if (group == null) return false;
            bool knownId = group.Vid == 0x5253
                || (group.Vid == 0x3837 && Realtek3837Pids.Contains(group.Pid))
                || (group.Vid == 0x41E4 && (group.Pid == 0x1101 || group.Pid == 0x1102))
                || (group.Vid == 0x0BDA && group.Pid == 0x4762);
            return knownId && group.Interfaces.Any(i => i.UsagePage == 0xFF01 || i.UsagePage == 0xFF0B);
        }

        internal static bool IsV2MouseTarget(DeviceGroup group)
        {
            if (group == null) return false;
            return group.Vid == 0x3837 && group.Pid == 0x1018 &&
                   group.Interfaces.Any(i => i.UsagePage == 0xFF01 && i.Usage == 0x0001 && i.InputLength >= 64 && i.OutputLength >= 64);
        }

        internal static bool IsA5Gen1Target(DeviceGroup group)
        {
            if (group == null) return false;
            return group.Vid == 0x2023 && A5Gen1Pids.Contains(group.Pid) &&
                   group.Interfaces.Any(i => i.UsagePage == 0xFFFF && i.FeatureLength >= 65);
        }

        internal static bool IsG7Target(DeviceGroup group)
        {
            if (group == null) return false;
            return group.Vid == 0xA8A5 && group.Pid == 0x2255 &&
                   group.Interfaces.Any(i => i.UsagePage == 0xFF01 && i.Usage == 0x0010);
        }

        public override bool Matches(DeviceGroup group)
        {
            return IsV2MouseTarget(group) || IsRealtekMouseTarget(group) || IsA5Gen1Target(group) || IsG7Target(group);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (IsV2MouseTarget(group)) return ProbeV2Mouse(group);
            if (IsA5Gen1Target(group)) return ProbeA5Gen1(group);
            if (IsG7Target(group)) return ProbeG7(group);
            if (IsRealtekMouseTarget(group)) return ProbeRealtekMouse(group);
            return null;
        }

        private ProbeResult ProbeRealtekMouse(DeviceGroup group)
        {
            // 1) Preferred: read-only inverted Feature 0x11/0x12 cmd 0x06 status query (M HUB RealTek)
            var featCandidates = group.Interfaces
                .Where(i => (i.UsagePage == 0xFF01 || i.UsagePage == 0xFF0B) && i.FeatureLength >= 21)
                .OrderByDescending(i => i.UsagePage == 0xFF01)
                .ThenByDescending(i => i.FeatureLength >= 21)
                .ToList();
            foreach (HidInterfaceInfo iface in featCandidates)
            {
                string err;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
                {
                    if (handle == null) continue;
                    ProbeResult status = QueryRealtekFeatureStatus(handle, iface, group);
                    if (status != null) return status;
                }
            }

            // 2) Fallback: legacy 0x11 0x0B 0xAA push for 5253 / whitelisted 3837 mice on 0xFF01
            if (group.Vid == 0x5253 || group.Vid == 0x3837)
            {
                HidInterfaceInfo iface = group.Interfaces.Where(i => i.UsagePage == 0xFF01).OrderByDescending(i => i.InputLength >= 20).FirstOrDefault();
                if (iface != null)
                {
                    string error;
                    using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                    {
                        if (handle != null)
                        {
                            int readLength = Math.Max(21, iface.InputLength);
                            ProbeResult pending = ReadStatus(handle, group, readLength, 2, 180);
                            if (pending != null) return pending;
                            byte[] packet = BuildBatteryRequest(iface.OutputLength);
                            bool sent = handle.Write(packet, 700) || handle.SetOutputReport(packet) || handle.SetFeature(packet);
                            if (sent)
                            {
                                Thread.Sleep(40);
                                ProbeResult status = ReadStatus(handle, group, readLength, 10, 220);
                                if (status != null) return status;
                            }
                        }
                    }
                }
            }

            if (group.Known != null && group.Known.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
            return null;
        }

        private ProbeResult QueryRealtekFeatureStatus(HidHandle handle, HidInterfaceInfo iface, DeviceGroup group)
        {
            byte[] reportIds = iface.FeatureLength >= 65 ? new byte[] { ReportCommand, ReportLong } : new byte[] { ReportCommand };
            foreach (byte rid in reportIds)
            {
                int payloadLen = rid == ReportCommand ? 20 : 64;
                int reportLen = payloadLen + 1;
                if (iface.FeatureLength > 0 && iface.FeatureLength < reportLen) continue;
                byte[] req = BuildRealtekStatusRequest(rid, payloadLen);
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (!handle.SetFeature(req, 500)) break;
                    Thread.Sleep(70);
                    var resp = new byte[Math.Max(reportLen, iface.FeatureLength)];
                    resp[0] = rid;
                    if (!handle.GetFeature(resp, 500)) continue;
                    ProbeResult parsed = ParseRealtekStatus(resp, group);
                    if (parsed != null) return parsed;
                }
            }
            return null;
        }

        private ProbeResult ProbeV2Mouse(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF01 && i.Usage == 0x0001 && i.InputLength >= 64 && i.OutputLength >= 64);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                int readLen = Math.Max(64, iface.InputLength);
                byte[] req = BuildV2MouseInfoRequest(iface.OutputLength);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    if (!handle.Write(req, 600)) return null;
                    for (int r = 0; r < 5; r++)
                    {
                        byte[] reply = handle.Read(readLen, 200);
                        if (reply == null) break;
                        bool retryable;
                        ProbeResult parsed = ParseV2MouseInfoReply(reply, group, out retryable);
                        if (parsed != null) return parsed;
                        if (retryable) break;
                    }
                    Thread.Sleep(60);
                }
            }
            return Result(null, false, false, true, "MCHOSE V2", "接收器在线，鼠标休眠或未唤醒");
        }

        private ProbeResult ProbeA5Gen1(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces
                .Where(i => i.UsagePage == 0xFFFF && i.FeatureLength >= 65)
                .OrderByDescending(i => i.Usage == 0x0001)
                .FirstOrDefault();
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] req = BuildA5Gen1Request(iface.FeatureLength);
                if (!handle.SetFeature(req, 500)) return null;
                Thread.Sleep(35);
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    if (attempt == 3)
                    {
                        if (!handle.SetFeature(req, 500)) return null;
                        Thread.Sleep(35);
                    }
                    var resp = new byte[Math.Max(65, iface.FeatureLength)];
                    if (handle.GetFeature(resp, 500))
                    {
                        ProbeResult parsed = ParseA5Gen1Reply(resp, group);
                        if (parsed != null) return parsed;
                    }
                    Thread.Sleep(30);
                }
            }
            if (group.Known != null && group.Known.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");
            return null;
        }

        private ProbeResult ProbeG7(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF01 && i.Usage == 0x0010);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] req = BuildG7Request(iface.OutputLength);
                if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
                int readLen = Math.Max(64, iface.InputLength);
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    byte[] reply = handle.Read(readLen, 60);
                    if (reply == null) continue;
                    ProbeResult parsed = ParseG7Reply(reply, group);
                    if (parsed != null) return parsed;
                }
            }
            return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");
        }

        internal static byte[] BuildRealtekStatusRequest(byte reportId, int payloadLength)
        {
            var packet = new byte[payloadLength + 1];
            packet[0] = reportId;
            for (int i = 1; i < packet.Length; i++) packet[i] = 0xFF;
            packet[1] = (byte)(CmdStatus ^ 0xFF);
            return packet;
        }

        internal static ProbeResult ParseRealtekStatus(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 13) return null;
            if ((resp[0] != ReportCommand && resp[0] != ReportLong) || resp[1] != (byte)(CmdStatus ^ 0xFF))
                return null;

            int payLen = resp.Length - 2;
            if (payLen < 11) return null;
            var pay = new byte[payLen];
            for (int i = 0; i < payLen; i++) pay[i] = (byte)(resp[i + 2] ^ 0xFF);

            ushort vid = (ushort)(pay[0] | (pay[1] << 8));
            if (vid != 0x5253 && vid != 0x3837 && vid != 0x41E4 && vid != 0x0BDA) return null;

            ushort model = (ushort)(pay[2] | (pay[3] << 8));
            int level = pay[9];
            byte charge = pay[10];
            if (level > 100) return null;
            if (level == 0) return Result(null, false, false, true, "MCHOSE 2.4G", "鼠标休眠或未唤醒");

            bool charging = charge == 1;
            bool full = charge == 2 || (!charging && level >= 100);
            ProbeResult res = Result(level, charging && level < 100, full, false, "MCHOSE 2.4G", "RealTek 状态查询");
            if (model == 0x0031) res.ModelName = "MCHOSE M7 Ultra";
            else if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }

        internal static byte[] BuildV2MouseInfoRequest(int outputLength)
        {
            int len = outputLength >= 64 ? outputLength : 64;
            var packet = new byte[len];
            packet[0] = 0x4D; packet[1] = 0x01; packet[2] = 0x01; packet[3] = 0x00;
            packet[4] = 0x00; packet[5] = 0x09; packet[6] = 0x00; packet[7] = 0x00;
            packet[8] = 0x08;
            return packet;
        }

        internal static ProbeResult ParseV2MouseInfoReply(byte[] resp, DeviceGroup group, out bool retryable)
        {
            retryable = false;
            if (resp == null || resp.Length < 10) return null;
            if (resp[0] != 0x4D || resp[1] != 0x01 || resp[2] != 0x01 || resp[4] != 0x00 || resp[5] != 0x09)
                return null;
            int dataLen = resp[3];
            int end = 8 + dataLen;
            if (dataLen == 0 || end >= resp.Length) return null;
            byte xor = 0;
            for (int i = 2; i < end; i++) xor ^= resp[i];
            if (resp[end] != xor) return null;
            for (int i = end + 1; i < resp.Length; i++)
                if (resp[i] != 0) return null;

            if (resp[8] == 0xFF) { retryable = true; return null; }
            if (dataLen < 13 || resp[8] != 0x37 || resp[9] != 0x38) return null;
            byte charge = resp[19];
            int level = resp[20];
            if ((charge != 0 && charge != 1) || level > 100) return null;
            if (level == 0) { retryable = true; return null; }

            bool charging = charge == 1;
            ProbeResult res = Result(level, charging && level < 100, !charging && level >= 100, false, "MCHOSE V2", "2.4G 鼠标");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }

        internal static byte[] BuildA5Gen1Request(int featureLength)
        {
            int len = Math.Max(65, featureLength);
            var frame = new byte[len];
            frame[3] = 0x02; frame[4] = 0x02; frame[5] = 0x00; frame[6] = 0x83;
            return frame;
        }

        internal static ProbeResult ParseA5Gen1Reply(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 9) return null;
            int at = resp[0] == 0xA1 ? 0 : (resp[1] == 0xA1 ? 1 : -1);
            if (at < 0 || resp.Length < at + 8) return null;
            if (resp[at + 4] != 0x00 || resp[at + 5] != 0x83) return null;
            bool charging = resp[at + 6] > 0;
            int level = resp[at + 7];
            if (level > 100) return null;
            if (level == 0 && !charging) return Result(null, false, false, true, "MCHOSE 2.4G", "鼠标休眠或未唤醒");
            ProbeResult res = Result(level, charging && level < 100, level >= 100, false, "MCHOSE 2.4G", "A5 Pro Max 特性报告");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }

        internal static byte[] BuildG7Request(int outputLength)
        {
            int len = outputLength >= 64 ? outputLength : 65;
            var frame = new byte[len];
            byte[] payload = new byte[] { 0x55, 0x30, 0xA5, 0x0B, 0x2E, 0x01, 0x01, 0x01 };
            int offset = len == 64 ? 0 : 1;
            Buffer.BlockCopy(payload, 0, frame, offset, payload.Length);
            return frame;
        }

        internal static ProbeResult ParseG7Reply(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 10) return null;
            int off = (resp[0] == 0x00 && resp.Length >= 11 && resp[1] == 0xAA) ? 1 : 0;
            if (resp.Length - off < 10 || resp[off] != 0xAA || resp[off + 1] != 0x30) return null;
            int level = resp[off + 8];
            if (level > 100) return null;
            bool charging = resp[off + 9] != 0;
            ProbeResult res = Result(level, charging && level < 100, level >= 100, false, "MCHOSE G7", "2.4G 鼠标");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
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

    /// <summary>
    /// MCHOSE wireless headsets over Report 0x55:
    /// - V9 Turbo+ (3837:6008 dongle / 3837:600A headset): M HUB AA cmd 0x0B + 65 01 status fallback
    /// - MCHOSE X9 (3837:6045): M HUB BLK profile 65 01 on 0xFF90:0x0001 only (never touches wired 6044)
    /// - MCHOSE V9 Pro (291D:385D): C-Media 65 01 on vendor collection (&gt;= 0xFF00)
    /// </summary>
    public sealed class MchoseHeadsetProtocol : HidProtocol
    {
        private const byte AudioReportId = 0x55;

        public override string Name { get { return "MCHOSE 耳机 2.4G"; } }

        internal static bool IsV9TurboTarget(DeviceGroup group)
        {
            return group != null && group.Vid == 0x3837 && (group.Pid == 0x6008 || group.Pid == 0x600A) &&
                   group.Interfaces.Any(i => i.UsagePage >= 0xFF00);
        }

        internal static bool IsX9Target(DeviceGroup group)
        {
            return group != null && group.Vid == 0x3837 && group.Pid == 0x6045 &&
                   group.Interfaces.Any(i => i.UsagePage == 0xFF90);
        }

        internal static bool IsV9ProTarget(DeviceGroup group)
        {
            return group != null && group.Vid == 0x291D && group.Pid == 0x385D &&
                   group.Interfaces.Any(i => i.UsagePage >= 0xFF00);
        }

        public override bool Matches(DeviceGroup group)
        {
            return IsV9TurboTarget(group) || IsX9Target(group) || IsV9ProTarget(group);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group == null) return null;
            bool isX9 = IsX9Target(group);
            bool isV9Pro = IsV9ProTarget(group);
            bool isV9Turbo = IsV9TurboTarget(group);
            if (!isX9 && !isV9Pro && !isV9Turbo) return null;

            var cols = isX9
                ? group.Interfaces.Where(i => i.UsagePage == 0xFF90).OrderByDescending(i => i.Usage == 0x0001).ToList()
                : group.Interfaces.Where(i => i.UsagePage >= 0xFF00).OrderByDescending(i => i.UsagePage == 0xFF90).ToList();

            foreach (HidInterfaceInfo iface in cols)
            {
                string err;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
                {
                    if (handle == null) continue;
                    int readLen = Math.Max(64, iface.InputLength);

                    if (isV9Turbo)
                    {
                        byte[] aaReq = BuildAudioAARequest(iface.OutputLength);
                        if (handle.Write(aaReq, 400) || handle.SetOutputReport(aaReq))
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                byte[] reply = handle.Read(readLen, 300);
                                if (reply == null) break;
                                ProbeResult parsed = ParseAudioAA(reply, group);
                                if (parsed != null) return parsed;
                            }
                        }
                    }

                    byte[] req65 = BuildStatus65Request(iface.OutputLength);
                    if (handle.Write(req65, 400) || handle.SetOutputReport(req65))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            byte[] reply = handle.Read(readLen, 350);
                            if (reply == null) break;
                            ProbeResult parsed = isV9Pro ? ParseV9ProStatus(reply, group) : ParseStatus55(reply, group);
                            if (parsed != null) return parsed;
                        }
                    }
                }
            }

            if (cols.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        internal static byte[] BuildAudioAARequest(int outputLength)
        {
            int len = Math.Max(64, outputLength);
            var packet = new byte[len];
            packet[0] = AudioReportId; packet[1] = 0xAA; packet[2] = 0x01; packet[3] = 0x00;
            packet[4] = 0x01; packet[5] = 0x00; packet[6] = 0x01; packet[7] = 0x0B;
            return packet;
        }

        internal static byte[] BuildStatus65Request(int outputLength)
        {
            int len = Math.Max(64, outputLength);
            var packet = new byte[len];
            packet[0] = AudioReportId; packet[1] = 0x65; packet[2] = 0x01;
            return packet;
        }

        internal static ProbeResult ParseAudioAA(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 11) return null;
            if (resp[0] != AudioReportId || resp[1] != 0xAA || resp[5] != 0x00) return null;
            bool isReply = resp[6] == 0x01 && resp[7] == 0x0B;
            bool isPush = resp[6] == 0x04 && resp[7] == 0x22;
            if (!isReply && !isPush) return null;

            byte flags = resp[3];
            byte length = resp[4];
            if (length < 3 || 8 + length > resp.Length) return null;
            byte xor = 0;
            for (int i = 3; i < 7 + length; i++) xor ^= resp[i];
            byte expected = flags == 1 ? xor : (byte)0;
            if (resp[7 + length] != expected) return null;

            if (resp[8] == 0) return Result(null, false, false, true, "MCHOSE 耳机 2.4G", "耳机未开机或休眠");
            int percent = resp[9] & 0x7F;
            if (percent > 100) return null;
            bool charging = (resp[9] & 0x80) != 0;
            ProbeResult res = Result(percent, charging && percent < 100, percent >= 100, false, "MCHOSE 耳机 2.4G", "M HUB 2.4G 耳机");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }

        internal static ProbeResult ParseStatus55(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 4 || resp[0] != AudioReportId || resp[1] != 0x65) return null;
            int level = resp[2];
            byte state = resp[3];
            if (state == 26) return Result(null, false, false, true, "MCHOSE 耳机 2.4G", "耳机未开机或休眠");
            if (state != 2 && state != 3 && state != 4) return null;
            if (level > 100) return null;
            bool charging = state == 3;
            bool full = state == 4 || (!charging && level >= 100);
            ProbeResult res = Result(level, charging && level < 100, full, false, "MCHOSE 耳机 2.4G", "M HUB 2.4G 耳机");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }

        internal static ProbeResult ParseV9ProStatus(byte[] resp, DeviceGroup group)
        {
            if (resp == null || resp.Length < 4 || resp[0] != AudioReportId || resp[1] != 0x65) return null;
            int level = resp[2];
            if (level > 100) return null;
            if (level == 0 && resp[3] == 0x00)
                return Result(null, false, false, true, "MCHOSE 耳机 2.4G", "耳机未开机或休眠");
            bool charging = resp[3] == 0x00;
            ProbeResult res = Result(level, charging && level < 100, !charging && level >= 100, false, "MCHOSE 耳机 2.4G", "V9 Pro 2.4G");
            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
            return res;
        }
    }

    /// <summary>
    /// Read-only 2.4G battery protocols for MCHOSE wireless keyboards (M HUB):
    /// 1) 0xFF02:0x0002 20-byte additive-checksum Output Report (0x13 0x4A 0x01)
    ///    for G87 V2 (3837:201B), G87/K87 (41E4:2001), and G98 Pro (41E4:2004).
    /// 2) M HUB GLW 64-byte read block (command 0x05) for shared 3837:3033
    ///    keyboard receivers (G87 V2 / G75 V2 / K87S / K99 V3).
    /// 3) M HUB Protocol V2 (0x4D over 0xFF80:0x0001 64-byte Interrupt-OUT,
    ///    read-only 0x0904 battery / 0x0900 device-info queries) for shared
    ///    3837:1015 receivers (K87 V3 / G87 V3).
    /// Strictly restricted to verified VID:PID + collection whitelists.
    /// </summary>
    public sealed class MchoseKeyboardProtocol : HidProtocol
    {
        private const byte Report13Id = 0x13;
        private const byte Report13Cmd = 0x4A;
        private const byte Report13Sub = 0x01;
        private const byte GlwReqFlag = 0x55;
        private const byte GlwReplyFlag = 0xAA;
        private const byte GlwCmdReadConfig = 0x05;
        private const byte GlwReadSize = 0x38;
        private const byte V2ReportId = 0x4D;
        private const byte V2Version = 0x01;
        private const ushort V2CmdDeviceInfo = 0x0900;
        private const ushort V2CmdBattery = 0x0904;
        private static int v2Sequence;

        public override string Name { get { return "MCHOSE 键盘 2.4G"; } }

        internal static bool IsReport13Target(DeviceGroup group)
        {
            if (group == null) return false;
            bool knownId = (group.Vid == 0x3837 && group.Pid == 0x201B)
                || (group.Vid == 0x41E4 && (group.Pid == 0x2001 || group.Pid == 0x2004))
                || (group.Vid == 0x391D && (group.Pid == 0x2A01 || group.Pid == 0x2A02))
                || (group.Vid == 0x258A && (group.Pid == 0x027B || group.Pid == 0x024F || group.Pid == 0x027F));
            return knownId && group.Interfaces.Any(i => i.UsagePage == 0xFF02 && i.Usage == 0x0002);
        }

        internal static bool IsGlwTarget(DeviceGroup group)
        {
            if (group == null) return false;
            if (group.Vid != 0x3837 || group.Pid != 0x3033) return false;
            return group.Interfaces.Any(i =>
                i.OutputLength >= 64 &&
                ((i.UsagePage == 0xFF31 && i.Usage == 0x0074) ||
                 (i.UsagePage == 0x0001 && i.Usage == 0x0000 && i.InterfaceNumber == 1)));
        }

        internal static bool IsV2Target(DeviceGroup group)
        {
            if (group == null) return false;
            if (group.Vid != 0x3837 || group.Pid != 0x1015) return false;
            return group.Interfaces.Any(i =>
                i.UsagePage == 0xFF80 && i.Usage == 0x0001 && i.InputLength >= 64 && i.OutputLength >= 64);
        }

        public override bool Matches(DeviceGroup group)
        {
            return IsReport13Target(group) || IsGlwTarget(group) || IsV2Target(group);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (IsReport13Target(group)) return ProbeReport13(group);
            if (IsGlwTarget(group)) return ProbeGlw(group);
            if (IsV2Target(group)) return ProbeV2(group);
            return null;
        }

        private ProbeResult ProbeReport13(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF02 && i.Usage == 0x0002);
            if (iface == null) return null;
            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return null;
                int readLength = Math.Max(20, iface.InputLength);
                DrainInput(handle, readLength, 2);
                byte[] request = BuildReport13Request(iface.OutputLength);
                bool sent = handle.Write(request, 700) || handle.SetOutputReport(request);
                if (!sent) return null;
                Thread.Sleep(30);
                for (int i = 0; i < 6; i++)
                {
                    byte[] reply = handle.Read(readLength, 220);
                    ProbeResult parsed = ParseReport13Reply(reply, group);
                    if (parsed != null) return parsed;
                }
            }
            return Result(null, false, false, true, "MCHOSE 2.4G", "接收器在线，键盘休眠或未唤醒");
        }

        private ProbeResult ProbeGlw(DeviceGroup group)
        {
            var candidates = new List<HidInterfaceInfo>();
            HidInterfaceInfo vendorCol = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF31 && i.Usage == 0x0074 && i.OutputLength >= 64);
            if (vendorCol != null) candidates.Add(vendorCol);
            HidInterfaceInfo desktopCol = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0x0001 && i.Usage == 0x0000 && i.InterfaceNumber == 1 && i.OutputLength >= 64);
            if (desktopCol != null && desktopCol != vendorCol) candidates.Add(desktopCol);

            bool openedAny = false;
            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    openedAny = true;
                    int readLength = Math.Max(65, iface.InputLength);
                    DrainInput(handle, readLength, 2);
                    byte[] request = BuildGlwReadRequest(iface.OutputLength);
                    bool sent = handle.Write(request, 700) || handle.SetOutputReport(request);
                    if (!sent) continue;
                    Thread.Sleep(30);
                    for (int i = 0; i < 6; i++)
                    {
                        byte[] reply = handle.Read(readLength, 220);
                        ProbeResult parsed = ParseGlwReply(reply, group);
                        if (parsed != null) return parsed;
                    }
                }
            }
            if (!openedAny) return null;
            return Result(null, false, false, true, "MCHOSE GLW", "接收器在线，键盘休眠或未唤醒");
        }

        private ProbeResult ProbeV2(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF80 && i.Usage == 0x0001 && i.InputLength >= 64 && i.OutputLength >= 64);
            if (iface == null) return null;

            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return null;
                int readLength = Math.Max(64, iface.InputLength);
                DrainInput(handle, readLength, 2);

                // 1) Read-only QHW battery query (0x0904) over interrupt-OUT
                byte[] batReq = BuildV2BatteryRequest(iface.OutputLength, NextV2Sequence());
                if (handle.Write(batReq, 700))
                {
                    Thread.Sleep(25);
                    for (int i = 0; i < 4; i++)
                    {
                        byte[] reply = handle.Read(readLength, 200);
                        if (reply == null) break;
                        ProbeResult parsed = ParseV2BatteryReply(reply, group);
                        if (parsed != null && !parsed.Asleep) return parsed;
                    }
                }

                // 2) Fallback to read-only DeviceInfo query (0x0900) verified on 3837:1015
                byte[] infoReq = BuildV2DeviceInfoRequest(iface.OutputLength);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(120);
                    if (!handle.Write(infoReq, 700)) continue;
                    Thread.Sleep(25);
                    for (int i = 0; i < 5; i++)
                    {
                        byte[] reply = handle.Read(readLength, 220);
                        if (reply == null) break;
                        ProbeResult parsed = ParseV2DeviceInfoReply(reply, group);
                        if (parsed != null) return parsed;
                    }
                }
            }
            return Result(null, false, false, true, "MCHOSE V2", "接收器在线，键盘休眠或未唤醒");
        }

        private static byte NextV2Sequence()
        {
            int next = Interlocked.Increment(ref v2Sequence);
            return (byte)(((next & 0x7FFFFFFF) % 255) + 1);
        }

        private static void DrainInput(HidHandle handle, int length, int maxFrames)
        {
            for (int i = 0; i < maxFrames; i++)
            {
                byte[] stale = handle.Read(length, 25);
                if (stale == null || stale.Length == 0) break;
            }
        }

        internal static byte[] BuildReport13Request(int outputLength)
        {
            int length = outputLength >= 20 ? outputLength : 20;
            var packet = new byte[length];
            packet[0] = Report13Id;
            packet[1] = Report13Cmd;
            packet[2] = Report13Sub;
            int sum = 0;
            for (int i = 0; i < 19; i++) sum += packet[i];
            packet[19] = (byte)(sum & 0xFF);
            return packet;
        }

        internal static ProbeResult ParseReport13Reply(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 6) return null;
            int offset;
            if (buffer.Length >= 7 && buffer[0] == Report13Id && buffer[1] == Report13Cmd && buffer[2] == Report13Sub)
            {
                offset = 0;
                if (buffer.Length >= 20)
                {
                    int sum = 0;
                    for (int i = 0; i < 19; i++) sum += buffer[i];
                    if ((byte)(sum & 0xFF) != buffer[19]) return null;
                }
            }
            else if (buffer[0] == Report13Cmd && buffer[1] == Report13Sub)
            {
                offset = -1;
                if (buffer.Length >= 19)
                {
                    int sum = Report13Id;
                    for (int i = 0; i < 18; i++) sum += buffer[i];
                    if ((byte)(sum & 0xFF) != buffer[18]) return null;
                }
            }
            else
            {
                return null;
            }

            if (buffer[offset + 3] != 0x00 || buffer[offset + 4] != 0x02) return null;
            int percent = buffer[offset + 5];
            if (percent < 0 || percent > 100) return null;
            byte flags = (offset + 6 < buffer.Length) ? buffer[offset + 6] : (byte)0;
            bool charging = (flags & 0xF0) == 0x10;
            bool full = percent >= 100 || (!charging && (flags & 0x0F) == 0x01 && percent >= 95);
            ProbeResult result = Result(percent, charging, full, false, "MCHOSE 2.4G", "2.4G 键盘");
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
        }

        internal static byte[] BuildGlwReadRequest(int outputLength)
        {
            int length = outputLength >= 64 ? outputLength : 65;
            var packet = new byte[length];
            int offset = length >= 65 ? 1 : 0;
            packet[offset + 0] = GlwReqFlag;
            packet[offset + 1] = GlwCmdReadConfig;
            packet[offset + 2] = 0x00;
            packet[offset + 3] = GlwReadSize; // checksum = size (0x38) + offset (0)
            packet[offset + 4] = GlwReadSize;
            return packet;
        }

        internal static ProbeResult ParseGlwReply(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 41) return null;
            int offset = -1;
            if (buffer.Length >= 65 && buffer[0] == 0x00 && buffer[1] == GlwReplyFlag) offset = 1;
            else if (buffer.Length >= 64 && buffer[0] == GlwReplyFlag) offset = 0;
            if (offset < 0) return null;

            if (buffer[offset + 0] != GlwReplyFlag || buffer[offset + 1] != GlwCmdReadConfig || buffer[offset + 2] != 0x00)
                return null;
            int size = buffer[offset + 4];
            if (size < 33 || offset + 8 + size > buffer.Length) return null;

            int sum = 0;
            for (int i = offset + 4; i < offset + 8 + size; i++) sum += buffer[i];
            if ((byte)(sum & 0xFF) != buffer[offset + 3]) return null;

            byte batt = buffer[offset + 8 + 32];
            bool charging = (batt & 0x80) != 0;
            int percent = batt & 0x7F;
            if (percent > 100) return null;
            if (percent == 0 && !charging)
                return Result(null, false, false, true, "MCHOSE GLW", "键盘休眠或未唤醒");

            ProbeResult result = Result(percent, charging, percent >= 100, false, "MCHOSE GLW", "2.4G 键盘");
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
        }

        internal static byte[] BuildV2BatteryRequest(int outputLength, byte seq)
        {
            int length = outputLength >= 64 ? outputLength : 64;
            var packet = new byte[length];
            packet[0] = V2ReportId;
            packet[1] = V2Version;
            packet[2] = 0x03;
            packet[3] = 0x00;
            packet[4] = (byte)(V2CmdBattery & 0xFF);
            packet[5] = (byte)(V2CmdBattery >> 8);
            packet[6] = 0x00;
            packet[7] = seq;
            byte xor = 0;
            for (int i = 2; i <= 7; i++) xor ^= packet[i];
            packet[8] = xor;
            return packet;
        }

        internal static ProbeResult ParseV2BatteryReply(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 10) return null;
            if (buffer[0] != V2ReportId || buffer[1] != V2Version || buffer[2] != 0x03) return null;
            if (buffer[3] < 0x02 || buffer[4] != (byte)(V2CmdBattery & 0xFF) || buffer[5] != (byte)(V2CmdBattery >> 8))
                return null;

            byte state = buffer[8];
            int percent = buffer[9];
            if (state > 2 || percent > 100) return null;
            if (percent == 0 && state == 0)
                return Result(null, false, false, true, "MCHOSE V2", "键盘休眠或未唤醒");

            bool charging = state == 1;
            bool full = state == 2 || (!charging && percent >= 100);
            int? finalPercent = state == 2 ? 100 : (percent > 0 ? (int?)percent : null);
            if (!finalPercent.HasValue && !charging && !full) return null;

            ProbeResult result = Result(finalPercent, charging, full, false, "MCHOSE V2", "2.4G 键盘");
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
        }

        internal static byte[] BuildV2DeviceInfoRequest(int outputLength)
        {
            int length = outputLength >= 64 ? outputLength : 64;
            var packet = new byte[length];
            packet[0] = V2ReportId;
            packet[1] = V2Version;
            packet[2] = 0x01;
            packet[3] = 0x10;
            packet[4] = (byte)(V2CmdDeviceInfo & 0xFF);
            packet[5] = (byte)(V2CmdDeviceInfo >> 8);
            byte xor = 0;
            for (int i = 2; i <= 23; i++) xor ^= packet[i];
            packet[24] = xor;
            return packet;
        }

        internal static ProbeResult ParseV2DeviceInfoReply(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 21) return null;
            if (buffer[0] != V2ReportId || buffer[4] != (byte)(V2CmdDeviceInfo & 0xFF) || buffer[5] != (byte)(V2CmdDeviceInfo >> 8))
                return null;
            int len = buffer[3];
            if (len < 13 || 8 + len >= buffer.Length) return null;

            ushort vid = (ushort)(buffer[8] | (buffer[9] << 8));
            if (vid != 0x3837 && vid != 0x3554) return null;

            byte connection = buffer[18];
            byte charge = buffer[19];
            int percent = buffer[20];
            if (percent > 100 || charge > 2) return null;
            if (connection == 0 || (percent == 0 && charge == 0))
                return Result(null, false, false, true, "MCHOSE V2", "键盘休眠或未唤醒");

            bool charging = charge == 1;
            bool full = charge == 2 || (!charging && percent >= 100);
            int? finalPercent = charge == 2 ? 100 : (percent > 0 ? (int?)percent : null);
            if (!finalPercent.HasValue && !charging && !full) return null;

            string note = connection == 2 ? "2.4G 键盘" : "有线键盘";
            ProbeResult result = Result(finalPercent, charging, full, false, "MCHOSE V2", note);
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
        }
    }

    /// <summary>
    /// Read-only 33-byte Feature Report 0x0C 0x01 0x20 0x00 &lt;seq&gt; battery protocol
    /// over 0xFF00:0x0001 for shared OEM 2.4G wireless mouse receivers:
    /// - 248D:5B5F / 248D:5B5E (MECHREVO M510, AULA SC580se, and sibling OEM mice)
    /// - 248A:5B2F / 248A:5B2E (Delux M800 Pro and sibling OEM mice)
    /// Does not hardcode a single firmware tag or sensor ID so multi-brand variants
    /// sharing 248D:5B5F remain supported while rejecting echoed zero-payload frames.
    /// </summary>
    public sealed class Feature0C20MouseProtocol : HidProtocol
    {
        private const byte ReportId = 0x0C;
        private const byte CmdStatus = 0x20;
        private const int PercentIndex = 0x12;
        private const int ChargeStateIndex = 0x13;
        private const int AwakeIndex = 0x15;
        private static int sequence;

        public override string Name { get { return "2.4G Feature HID"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null) return false;
            bool knownId = (group.Vid == 0x248D && (group.Pid == 0x5B5F || group.Pid == 0x5B5E))
                || (group.Vid == 0x248A && (group.Pid == 0x5B2F || group.Pid == 0x5B2E));
            if (!knownId) return false;
            return group.Interfaces.Any(i =>
                i.UsagePage == 0xFF00 && i.Usage == 0x0001 && i.FeatureLength >= 33);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF00 && i.Usage == 0x0001 && i.FeatureLength >= 33);
            if (iface == null) return null;

            int length = Math.Max(33, iface.FeatureLength);
            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error) ?? HidHandle.Open(iface.Path, false, out error))
            {
                if (handle == null) return null;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    byte[] request = BuildStatusRequest(length, NextSequence());
                    if (!handle.SetFeature(request, 700))
                    {
                        Thread.Sleep(30);
                        continue;
                    }
                    Thread.Sleep(20);
                    for (int poll = 0; poll < 5; poll++)
                    {
                        var response = new byte[length];
                        response[0] = ReportId;
                        if (handle.GetFeature(response, 700))
                        {
                            ProbeResult parsed = ParseStatusReply(response, group);
                            if (parsed != null) return parsed;
                        }
                        Thread.Sleep(15);
                    }
                }
            }

            if (group.Known != null && group.Known.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");
            return null;
        }

        private static byte NextSequence()
        {
            int next = Interlocked.Increment(ref sequence);
            return (byte)(((next & 0x7FFFFFFF) % 255) + 1);
        }

        internal static byte[] BuildStatusRequest(int featureLength, byte seq)
        {
            int length = featureLength >= 33 ? featureLength : 33;
            var request = new byte[length];
            request[0] = ReportId;
            request[1] = 0x01;
            request[2] = CmdStatus;
            request[3] = 0x00;
            request[4] = seq;
            return request;
        }

        internal static ProbeResult ParseStatusReply(byte[] report, DeviceGroup group)
        {
            if (report == null || report.Length <= AwakeIndex) return null;
            if (report[0] != ReportId || report[2] != CmdStatus || report[3] != 0x00) return null;

            // Reject echoed request frames whose payload bytes [5..32] are all zero.
            bool hasPayload = false;
            int checkEnd = Math.Min(report.Length, 33);
            for (int i = 5; i < checkEnd; i++)
            {
                if (report[i] != 0) { hasPayload = true; break; }
            }
            if (!hasPayload) return null;

            int percent = report[PercentIndex];
            byte chargeState = report[ChargeStateIndex];
            if (percent > 100 || chargeState > 2) return null;

            bool isM057 = report[8] == 0x4D && report[9] == 0x30 && report[10] == 0x35 && report[11] == 0x37;
            bool awake = report[AwakeIndex] != 0;
            if ((isM057 && !awake && chargeState == 0) || (percent == 0 && chargeState == 0))
                return Result(null, false, false, true, "2.4G Feature HID", "鼠标休眠或未唤醒");

            bool charging = chargeState == 1;
            bool full = chargeState == 2 || (!charging && percent >= 100);
            int? finalPercent = chargeState == 2 ? 100 : (percent > 0 ? (int?)percent : null);
            if (!finalPercent.HasValue && !charging && !full) return null;

            string note = (group != null && group.Known != null && !group.Known.Wireless) ? "USB 有线" : "2.4G 鼠标";
            ProbeResult result = Result(finalPercent, charging, full, false, "2.4G Feature HID", note);
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
        }
    }

    /// <summary>
    /// Read-only 33-byte 0x20 0x01 battery query over 0xFF60:0x0061 for SONiX-based
    /// 2.4G tri-mode keyboards (AULA / AJAZZ / EWEADN on 0C45:FEFE and AULA F108 Pro on
    /// 05AC:024F with F108 product match).
    /// Returns null silently if the firmware does not answer with a valid 20 01 00 <1..100> frame.
    /// </summary>
    public sealed class Sonix2001KeyboardProtocol : HidProtocol
    {
        public override string Name { get { return "SONiX 2.4G 键盘"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null) return false;
            bool knownTarget = (group.Vid == 0x0C45 && group.Pid == 0xFEFE)
                || (group.Vid == 0x05AC && group.Pid == 0x024F && IsF108Product(group));
            if (!knownTarget) return false;
            return group.Interfaces.Any(i =>
                i.UsagePage == 0xFF60 && i.Usage == 0x0061 && i.OutputLength >= 33 && i.InputLength >= 33);
        }

        private static bool IsF108Product(DeviceGroup group)
        {
            string prod = group.Product ?? "";
            string name = group.Name ?? "";
            return prod.IndexOf("F108", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("F108", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF60 && i.Usage == 0x0061 && i.OutputLength >= 33 && i.InputLength >= 33);
            if (iface == null) return null;

            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return null;
                int readLength = Math.Max(33, iface.InputLength);
                for (int i = 0; i < 2; i++)
                {
                    byte[] stale = handle.Read(readLength, 25);
                    if (stale == null || stale.Length == 0) break;
                }
                byte[] request = BuildBatteryRequest(iface.OutputLength);
                bool sent = handle.Write(request, 700) || handle.SetOutputReport(request);
                if (!sent) return null;
                Thread.Sleep(30);
                for (int i = 0; i < 5; i++)
                {
                    byte[] reply = handle.Read(readLength, 200);
                    ProbeResult parsed = ParseBatteryReply(reply, group);
                    if (parsed != null) return parsed;
                }
            }
            return null;
        }

        internal static byte[] BuildBatteryRequest(int outputLength)
        {
            int length = outputLength >= 33 ? outputLength : 33;
            var packet = new byte[length];
            packet[0] = 0x00;
            packet[1] = 0x20;
            packet[2] = 0x01;
            int sum = 0;
            for (int i = 1; i < 32; i++) sum += packet[i];
            packet[32] = (byte)(sum & 0xFF);
            return packet;
        }

        internal static ProbeResult ParseBatteryReply(byte[] buffer, DeviceGroup group)
        {
            if (buffer == null || buffer.Length < 4) return null;
            int offset = -1;
            if (buffer.Length >= 5 && buffer[0] == 0x00 && buffer[1] == 0x20 && buffer[2] == 0x01 && buffer[3] == 0x00)
                offset = 1;
            else if (buffer[0] == 0x20 && buffer[1] == 0x01 && buffer[2] == 0x00)
                offset = 0;
            if (offset < 0) return null;

            int percent = buffer[offset + 3];
            if (percent < 1 || percent > 100) return null;
            ProbeResult result = Result(percent, false, percent >= 100, false, "2.4G HID (20 01)", "2.4G 键盘");
            if (group != null && !string.IsNullOrEmpty(group.Name)) result.ModelName = group.Name;
            return result;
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

    /// <summary>
    /// Read-only 33-byte 0xAA 0x10 battery query over 0xFF80:0x0001 for AULA F87 Pro V2C
    /// on its 2.4G receiver (0C45:FEFC). Reply starts 55 10 with percentage at byte 25/26.
    /// </summary>
    public sealed class AulaF87V2cProtocol : HidProtocol
    {
        public override string Name { get { return "AULA 2.4G 键盘"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null || group.Vid != 0x0C45 || group.Pid != 0xFEFC) return false;
            return group.Interfaces.Any(i =>
                i.UsagePage == 0xFF80 && i.Usage == 0x0001 && i.OutputLength >= 33 && i.InputLength >= 33);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF80 && i.Usage == 0x0001 && i.OutputLength >= 33 && i.InputLength >= 33);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] req = BuildRequest(iface.OutputLength);
                int readLen = Math.Max(33, iface.InputLength);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
                    for (int i = 0; i < 6; i++)
                    {
                        byte[] reply = handle.Read(readLen, 120);
                        if (reply == null) continue;
                        int? pct = ParseLevel(reply);
                        if (pct.HasValue)
                        {
                            ProbeResult res = Result(pct.Value, false, pct.Value >= 100, false, Name, "AULA 2.4G 键盘");
                            if (group != null && !string.IsNullOrEmpty(group.Name)) res.ModelName = group.Name;
                            return res;
                        }
                    }
                }
            }
            return Result(null, false, false, true, Name, "接收器在线，键盘休眠或未唤醒");
        }

        internal static byte[] BuildRequest(int outputLength)
        {
            int len = Math.Max(33, outputLength);
            var req = new byte[len];
            req[0] = 0x00; req[1] = 0xAA; req[2] = 0x10;
            return req;
        }

        internal static int? ParseLevel(byte[] r)
        {
            if (r == null || r.Length < 26) return null;
            if (r[0] == 0x55 && r[1] == 0x10)
            {
                int lvl = r[25];
                return (lvl >= 1 && lvl <= 100) ? (int?)lvl : null;
            }
            if (r.Length >= 27 && r[0] == 0x00 && r[1] == 0x55 && r[2] == 0x10)
            {
                int lvl = r[26];
                return (lvl >= 1 && lvl <= 100) ? (int?)lvl : null;
            }
            return null;
        }
    }
}
