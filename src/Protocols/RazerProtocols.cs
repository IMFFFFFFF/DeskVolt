using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    public sealed class RazerProtocol : HidProtocol
    {
        public override string Name { get { return "Razer HID"; } }
        public override bool Matches(DeviceGroup group) { return group.Vid == 0x1532; }

        public override ProbeResult Probe(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => i.FeatureLength >= 91).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                foreach (byte tx in new byte[] { 0x1F, 0x3F, 0x9F, 0xFF })
                {
                    byte[] request = BuildRequest(iface.FeatureLength, tx, 0x80);
                    string error;
                    using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                    {
                        if (handle == null || !handle.SetFeature(request)) continue;
                        Thread.Sleep(320);
                        var response = new byte[request.Length];
                        response[0] = 0;
                        if (!handle.GetFeature(response)) continue;
                        int? percent = ParseBattery(response);
                        if (!percent.HasValue) continue;
                        bool asleep = percent.Value == 0;
                        bool charging = false;
                        if (!asleep)
                        {
                            byte[] chargeReq = BuildRequest(iface.FeatureLength, tx, 0x84);
                            if (handle.SetFeature(chargeReq))
                            {
                                Thread.Sleep(70);
                                var chargeResp = new byte[chargeReq.Length];
                                if (handle.GetFeature(chargeResp) && chargeResp.Length >= 11 && chargeResp[1] == 0x02)
                                    charging = chargeResp[10] == 1;
                            }
                        }
                        return Result(asleep ? (int?)null : percent, charging && percent.Value < 100, percent.Value >= 100, asleep,
                            Name, "Razer 90 字节特性报告 · TX " + tx.ToString("X2"));
                    }
                }
            }
            return null;
        }

        public static byte[] BuildRequest(int featureLength, byte transactionId)
        {
            return BuildRequest(featureLength, transactionId, 0x80);
        }

        public static byte[] BuildRequest(int featureLength, byte transactionId, byte command)
        {
            int length = Math.Max(91, featureLength);
            var data = new byte[length];
            data[0] = 0x00; data[1] = 0x00; data[2] = transactionId; data[3] = 0x00; data[4] = 0x00; data[5] = 0x00;
            data[6] = 0x02; data[7] = 0x07; data[8] = command;
            byte crc = 0;
            for (int i = 3; i <= 8; i++) crc ^= data[i];
            data[89] = crc; data[90] = 0x00;
            return data;
        }

        public static int? ParseBattery(byte[] response)
        {
            if (response == null || response.Length < 11 || response[1] != 0x02) return null;
            return ClampPercent((int)Math.Round(response[10] / 255.0 * 100.0));
        }
    }

    public sealed class RazerHeadsetProtocol : HidProtocol
    {
        private const ushort BlackSharkV2ProReceiver = 0x0555;
        private const ushort BlackSharkV2Pro2020Receiver = 0x0528;
        private const byte BatteryCommand = 0x21;
        private const int BlackSharkWriteTimeoutMs = 200;
        private const int BlackSharkReplyTimeoutMs = 175;
        private const int BlackSharkWakeDelayMs = 35;

        public override string Name { get { return "Razer 耳机 2.4G"; } }
        public override bool Matches(DeviceGroup group)
        {
            if (group.Vid != 0x1532) return false;
            return group.Interfaces.Any(i => i.UsagePage == 0xFF00 && ((i.OutputLength >= 64 && i.InputLength >= 64) || (group.Pid == BlackSharkV2Pro2020Receiver && i.FeatureLength >= 64)));
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group.Pid == BlackSharkV2Pro2020Receiver)
            {
                var featCandidates = group.Interfaces.Where(i => i.UsagePage == 0xFF00 && i.FeatureLength >= 64).ToList();
                foreach (HidInterfaceInfo iface in featCandidates)
                {
                    string err;
                    using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
                    {
                        if (handle == null) continue;
                        byte[] req = BuildBlackShark2020Request(iface.FeatureLength);
                        if (!handle.SetFeature(req)) continue;
                        Thread.Sleep(100);
                        var resp = new byte[req.Length];
                        resp[0] = req[0];
                        if (!handle.GetFeature(resp)) continue;
                        bool charging, full;
                        int? percent = ParseBlackShark2020(resp, out charging, out full);
                        if (percent.HasValue)
                            return Result(percent, charging && percent.Value < 100, full || percent.Value >= 100, false, Name, "黑鲨 V2 Pro (2020) · 2.4G");
                    }
                }
            }

            var candidates = group.Interfaces.Where(i => i.UsagePage == 0xFF00 && i.OutputLength >= 64 && i.InputLength >= 64)
                .OrderByDescending(i => i.ValueCaps.Any(c => c.ReportId == 0x02))
                .ThenByDescending(i => i.Usage == 0x0001).ToList();

            if (group.Pid == BlackSharkV2ProReceiver)
            {
                foreach (HidInterfaceInfo iface in candidates)
                {
                    int? percent = ReadBlackSharkBattery(iface);
                    if (percent.HasValue)
                        return Result(percent, false, percent.Value >= 100, false, Name, "黑鲨 V2 Pro · 2.4G 电量报告");
                }
                var unavailable = Result(null, false, false, false, Name, "接收器在线，暂未收到耳机电量回复");
                unavailable.BatteryUnavailable = true;
                return unavailable;
            }

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    byte[] request = BuildRequest(iface.OutputLength);
                    int readLength = Math.Max(64, iface.InputLength);
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        bool sent = handle.Write(request, 700) || handle.SetOutputReport(request);
                        if (!sent) continue;
                        Thread.Sleep(60);
                        for (int read = 0; read < 3; read++)
                        {
                            byte[] response = handle.Read(readLength, 650);
                            if (response == null)
                            {
                                var buf = new byte[readLength];
                                buf[0] = 0x02;
                                if (handle.GetInputReport(buf)) response = buf;
                            }
                            int? percent = ParseBattery(response);
                            if (percent.HasValue) return Result(percent, false, percent.Value >= 100, false, Name, "Razer 2.4G 耳机 · 64 字节中断报告");
                        }
                    }
                }
            }
            if (group.Known != null && group.Known.Wireless && group.Known.Kind == DeviceKind.Headset)
                return Result(null, false, false, true, Name, "接收器在线，耳机未唤醒或被雷云占用");
            return null;
        }

        private static int? ReadBlackSharkBattery(HidInterfaceInfo iface)
        {
            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null)
                {
                    Log.Debug("BlackShark V2 Pro HID open failed: " + error);
                    return null;
                }

                byte[] remoteOn = BuildBlackSharkRemoteRequest(iface.OutputLength, true);
                byte[] remoteOff = BuildBlackSharkRemoteRequest(iface.OutputLength, false);
                byte[] battery = BuildRequest(iface.OutputLength);
                bool remoteRequested = false;
                try
                {
                    remoteRequested = handle.Write(remoteOn, BlackSharkWriteTimeoutMs);
                    Thread.Sleep(BlackSharkWakeDelayMs);
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        if (!handle.Write(remoteOn, BlackSharkWriteTimeoutMs)) continue;
                        remoteRequested = true;
                        Thread.Sleep(BlackSharkWakeDelayMs);
                        if (!handle.Write(battery, BlackSharkWriteTimeoutMs)) continue;

                        var wait = Stopwatch.StartNew();
                        int remainingMs = BlackSharkReplyTimeoutMs;
                        while (remainingMs > 0)
                        {
                            byte[] reply = handle.Read(iface.InputLength, remainingMs);
                            if (reply == null) break;
                            int? value = ParseBlackSharkBattery(reply);
                            if (value.HasValue) return value;
                            remainingMs = BlackSharkReplyTimeoutMs - (int)wait.ElapsedMilliseconds;
                        }
                    }
                    return null;
                }
                finally
                {
                    if (remoteRequested && !handle.Write(remoteOff, BlackSharkWriteTimeoutMs))
                        Log.Debug("BlackShark V2 Pro remote mode release failed");
                }
            }
        }

        private static byte[] BuildBlackSharkRemoteRequest(int outputLength, bool enabled)
        {
            byte[] data = BuildRequest(outputLength);
            data[2] = 0x07; data[7] = 0x0E; data[9] = 0x02; data[10] = 0xE1; data[11] = enabled ? (byte)1 : (byte)0;
            return data;
        }

        internal static byte[] BuildBlackShark2020Request(int length)
        {
            var data = new byte[Math.Max(64, length)];
            data[0] = 0xFF; data[1] = 0x0A; data[3] = 0xFD; data[4] = 0x04; data[5] = 0x12; data[6] = 0xF1; data[7] = 0x02; data[8] = 0x05;
            return data;
        }

        internal static int? ParseBlackShark2020(byte[] b, out bool charging, out bool full)
        {
            charging = false; full = false;
            if (b == null || b.Length < 12 || b[0] != 0xFF || b[1] != 0x0A || b[6] != 0xF1 || b[7] != 0x02 || b[8] != 0x05) return null;
            int status = b[10];
            int val = b[11];
            if (val > 100) return null;
            charging = status == 9;
            full = status == 6;
            return val;
        }

        internal static int? ParseBlackSharkBattery(byte[] response)
        {
            if (response == null || response.Length < 16 ||
                response[0] != 0x02 || response[2] != 0x50 || response[3] != 0x49 ||
                response[12] != BatteryCommand || response[13] != 0x01 || response[14] != 0x01)
                return null;
            return ParseBattery(response);
        }

        public static byte[] BuildRequest(int outputLength)
        {
            int length = outputLength >= 64 ? outputLength : 64;
            var data = new byte[length];
            data[0] = 0x02; data[1] = 0x80; data[2] = 0x08; data[5] = 0x50; data[6] = 0x41; data[7] = 0x08; data[9] = 0x03; data[10] = BatteryCommand;
            return data;
        }

        public static int? ParseBattery(byte[] response)
        {
            if (response == null || response.Length < 15) return null;
            int index = response[0] == 0x02 && response.Length > 15 ? 15 : 14;
            if (index >= response.Length) return null;
            int value = response[index];
            if (value < 1 || value > 100) return null;
            return value;
        }
    }
}
