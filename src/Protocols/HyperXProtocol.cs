using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    internal enum HyperXFamily
    {
        CloudFlight = 1,
        Cloud2Hp = 2,
        Cloud2Kingston = 3,
        CloudAlpha = 4,
        Cloud3 = 5,
        Cloud3S = 6,
        CloudAlpha2 = 7,
        CloudCore = 8,
        NgenuityMouse = 9
    }

    internal sealed class HyperXDeviceInfo
    {
        public readonly KnownModel Model;
        public readonly HyperXFamily Family;

        public HyperXDeviceInfo(string name, DeviceKind kind, bool wireless, HyperXFamily family)
        {
            Model = new KnownModel(name, kind, wireless);
            Family = family;
        }
    }

    /// <summary>
    /// Single-source model & protocol catalog for HyperX (HP 0x03F0 / Kingston 0x0951)
    /// wireless headsets and mice.
    /// </summary>
    public static class HyperXCatalog
    {
        public const ushort HpVid = 0x03F0;
        public const ushort KingstonVid = 0x0951;

        private static readonly Dictionary<uint, HyperXDeviceInfo> Map = Build();

        private static uint Key(ushort vid, ushort pid) { return ((uint)vid << 16) | pid; }

        private static Dictionary<uint, HyperXDeviceInfo> Build()
        {
            var m = new Dictionary<uint, HyperXDeviceInfo>();

            // Cloud Flight
            Add(m, HpVid, 0x0E90, "HyperX Cloud Flight Wireless", DeviceKind.Headset, true, HyperXFamily.CloudFlight);
            Add(m, HpVid, 0x1749, "HyperX Cloud Flight Wireless", DeviceKind.Headset, true, HyperXFamily.CloudFlight);
            Add(m, HpVid, 0x16C4, "HyperX Cloud Flight Wireless", DeviceKind.Headset, true, HyperXFamily.CloudFlight);
            Add(m, KingstonVid, 0x16C4, "HyperX Cloud Flight Wireless", DeviceKind.Headset, true, HyperXFamily.CloudFlight);
            Add(m, KingstonVid, 0x1723, "HyperX Cloud Flight Wireless", DeviceKind.Headset, true, HyperXFamily.CloudFlight);

            // Cloud II Wireless (HP & Kingston)
            Add(m, HpVid, 0x0696, "HyperX Cloud II Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud2Hp);
            Add(m, HpVid, 0x018B, "HyperX Cloud II Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud2Hp);
            Add(m, KingstonVid, 0x1718, "HyperX Cloud II Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud2Kingston);

            // Cloud Alpha Wireless & Alpha 2
            Add(m, HpVid, 0x098D, "HyperX Cloud Alpha Wireless", DeviceKind.Headset, true, HyperXFamily.CloudAlpha);
            Add(m, HpVid, 0x08BE, "HyperX Cloud Alpha 2", DeviceKind.Headset, true, HyperXFamily.CloudAlpha2);

            // Cloud III Wireless & Cloud II Core Wireless (0x66 protocol)
            Add(m, HpVid, 0x05B7, "HyperX Cloud III Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3);
            Add(m, HpVid, 0x0FCC, "HyperX Cloud III Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3);
            Add(m, HpVid, 0x0C9D, "HyperX Cloud III Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3);
            Add(m, HpVid, 0x0995, "HyperX Cloud II Core Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3);
            Add(m, HpVid, 0x0795, "HyperX Cloud II Core Wireless", DeviceKind.Headset, false, HyperXFamily.Cloud3);

            // Cloud III S Wireless (0x0C / 0x0D protocol)
            Add(m, HpVid, 0x02CC, "HyperX Cloud III S Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3S);
            Add(m, HpVid, 0x06BE, "HyperX Cloud III S Wireless", DeviceKind.Headset, true, HyperXFamily.Cloud3S);

            // Cloud Core Wireless (0xFF Feature voltage protocol)
            Add(m, KingstonVid, 0x173F, "HyperX Cloud Core Wireless", DeviceKind.Headset, true, HyperXFamily.CloudCore);
            Add(m, KingstonVid, 0x1740, "HyperX Cloud Core Wireless", DeviceKind.Headset, false, HyperXFamily.CloudCore);
            Add(m, HpVid, 0x173F, "HyperX Cloud Core Wireless", DeviceKind.Headset, true, HyperXFamily.CloudCore);
            Add(m, HpVid, 0x1740, "HyperX Cloud Core Wireless", DeviceKind.Headset, false, HyperXFamily.CloudCore);

            // Pulsefire Haste 2 Wireless (NGENUITY 0x50 0x02 mouse protocol)
            Add(m, HpVid, 0x0D97, "HyperX Pulsefire Haste 2 Wireless", DeviceKind.Mouse, true, HyperXFamily.NgenuityMouse);
            Add(m, HpVid, 0x0F98, "HyperX Pulsefire Haste 2 Wireless", DeviceKind.Mouse, true, HyperXFamily.NgenuityMouse);

            return m;
        }

        private static void Add(Dictionary<uint, HyperXDeviceInfo> map, ushort vid, ushort pid, string name, DeviceKind kind, bool wireless, HyperXFamily family)
        {
            map[Key(vid, pid)] = new HyperXDeviceInfo(name, kind, wireless, family);
        }

        internal static HyperXDeviceInfo Find(ushort vid, ushort pid)
        {
            HyperXDeviceInfo info;
            return Map.TryGetValue(Key(vid, pid), out info) ? info : null;
        }

        public static KnownModel FindModel(ushort vid, ushort pid)
        {
            HyperXDeviceInfo info = Find(vid, pid);
            return info != null ? info.Model : null;
        }

        public static int Count { get { return Map.Count; } }
    }

    /// <summary>
    /// HyperX wireless headset & mouse battery protocols (HP 0x03F0 / Kingston 0x0951):
    /// Cloud Flight, Cloud II Wireless (HP & Kingston 0951:1718), Cloud Alpha / Alpha 2,
    /// Cloud III / III S / II Core, Cloud Core Wireless, and Pulsefire Haste 2 Wireless.
    /// </summary>
    public sealed class HyperXProtocol : HidProtocol
    {
        private static readonly ushort[] FlightThresholds = new ushort[]
        {
            3328, 3584, 3674, 3704, 3732, 3744, 3754, 3764, 3774, 3784,
            3794, 3804, 3824, 3840, 3860, 3890, 3910, 3940, 3960, 3970
        };
        private static readonly byte[] FlightPercents = new byte[]
        {
            5, 10, 15, 20, 25, 30, 35, 40, 45, 50,
            55, 60, 65, 70, 75, 80, 85, 90, 95, 100
        };

        public override string Name { get { return "HyperX HID"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null) return false;
            if (group.Vid != HyperXCatalog.HpVid && group.Vid != HyperXCatalog.KingstonVid) return false;
            HyperXDeviceInfo info = HyperXCatalog.Find(group.Vid, group.Pid);
            if (info != null) return true;
            if (group.Known != null && group.Known.Kind == DeviceKind.Headset && !group.Known.Wireless) return false;
            string name = (group.Name + " " + group.Product).ToLowerInvariant();
            return (name.Contains("hyperx") || name.Contains("cloud")) &&
                   group.Interfaces.Any(i => i.UsagePage == 0xFF43 && i.Usage == 0x0202);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group == null) return null;
            HyperXDeviceInfo info = HyperXCatalog.Find(group.Vid, group.Pid);
            if (info == null) return ProbeAlpha(group);

            switch (info.Family)
            {
                case HyperXFamily.CloudFlight: return ProbeFlight(group);
                case HyperXFamily.Cloud2Hp: return ProbeCloud2Hp(group);
                case HyperXFamily.Cloud2Kingston: return ProbeCloud2Kingston(group);
                case HyperXFamily.CloudAlpha: return ProbeAlpha(group);
                case HyperXFamily.Cloud3: return ProbeCloudIII(group);
                case HyperXFamily.Cloud3S: return ProbeCloudIIIS(group);
                case HyperXFamily.CloudAlpha2: return ProbeAlpha2(group);
                case HyperXFamily.CloudCore: return ProbeCloudCore(group);
                case HyperXFamily.NgenuityMouse: return ProbeNgenuityMouse(group);
                default: return null;
            }
        }

        // ---- 1. Cloud Flight ----

        private ProbeResult ProbeFlight(DeviceGroup group)
        {
            var small = group.Interfaces
                .Where(i => i.OutputLength >= 5 && i.OutputLength <= 32)
                .OrderBy(i => Math.Abs(i.OutputLength - 20))
                .ThenByDescending(i => i.UsagePage == 0xFF90 || i.UsagePage == 0xFF53)
                .ToList();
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
                    return Result(percent >= 0 ? (int?)percent : null, charging, full, false, Name,
                        charging ? "HyperX Cloud Flight · 充电中" : "HyperX Cloud Flight 20 字节电量包");
                }
            }
            var candidates = group.Interfaces
                .Where(i => i.OutputLength >= 64)
                .OrderByDescending(i => i.UsagePage == 0xFF00)
                .ToList();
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
                        return Result(percent >= 0 ? (int?)percent : null, charging, false, false, Name,
                            charging ? "HyperX Cloud Flight · 充电中" : "HyperX Cloud Flight 电量包");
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
            int millivolts = (upper << 8) | lower;
            percent = VoltageCurveToPercent(millivolts);
            return true;
        }

        internal static int VoltageCurveToPercent(int millivolts)
        {
            int index = 0;
            for (int i = 0; i < FlightThresholds.Length; i++)
            {
                if (millivolts >= FlightThresholds[i]) index = i;
                else break;
            }
            return FlightPercents[index];
        }

        // ---- 2. Cloud II Wireless (HP 03F0:0696 / 018B) ----

        private ProbeResult ProbeCloud2Hp(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF90 && i.Usage == 0x0303);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] levelReply = QueryCloud2Hp(handle, iface, 0x02);
                int? percent = ParseCloud2HpLevel(levelReply);
                if (!percent.HasValue) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");

                byte[] chgReply = QueryCloud2Hp(handle, iface, 0x03);
                bool charging = ParseCloud2HpCharging(chgReply) == true;
                return Result(percent.Value, charging && percent.Value < 100, percent.Value >= 100, false, Name, "HyperX Cloud II 2.4G");
            }
        }

        private static byte[] QueryCloud2Hp(HidHandle handle, HidInterfaceInfo iface, byte cmd)
        {
            byte[] req = BuildCloud2HpRequest(iface.OutputLength, cmd);
            if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
            Thread.Sleep(100);
            int readLen = Math.Max(20, iface.InputLength);
            for (int i = 0; i < 4; i++)
            {
                byte[] r = handle.Read(readLen, 300);
                if (r != null && r.Length >= 8 && r[0] == 0x06 && r[1] == 0xFF && r[2] == 0xBB && r[3] == cmd)
                    return r;
            }
            return null;
        }

        internal static byte[] BuildCloud2HpRequest(int outputLength, byte cmd)
        {
            int len = Math.Max(52, outputLength);
            var req = new byte[len];
            req[0] = 0x06; req[1] = 0xFF; req[2] = 0xBB; req[3] = cmd;
            return req;
        }

        internal static int? ParseCloud2HpLevel(byte[] r)
        {
            if (r == null || r.Length <= 7) return null;
            if (r[0] != 0x06 || r[1] != 0xFF || r[2] != 0xBB || r[3] != 0x02) return null;
            return r[7] <= 100 ? (int?)r[7] : null;
        }

        internal static bool? ParseCloud2HpCharging(byte[] r)
        {
            if (r == null || r.Length <= 4) return null;
            if (r[0] != 0x06 || r[1] != 0xFF || r[2] != 0xBB || r[3] != 0x03) return null;
            return r[4] == 1;
        }

        // ---- 3. Cloud II Wireless (Kingston 0951:1718) ----

        private ProbeResult ProbeCloud2Kingston(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF13 && i.Usage == 0x0001)
                ?? group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF13);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] levelReply = QueryCloud2Kingston(handle, iface, 0x02);
                int? percent = ParseCloud2KingstonLevel(levelReply);
                if (!percent.HasValue) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");

                byte[] chgReply = QueryCloud2Kingston(handle, iface, 0x03);
                int? chgState = ParseCloud2KingstonChargeState(chgReply);
                bool charging = chgState == 1;
                bool full = chgState == 2 || percent.Value >= 100;
                return Result(percent.Value, charging && percent.Value < 100, full, false, Name, "HyperX Cloud II Kingston 2.4G");
            }
        }

        private static byte[] QueryCloud2Kingston(HidHandle handle, HidInterfaceInfo iface, byte cmd)
        {
            // Prepare read (matches HeadsetControl / HyperHeadset prepareDevice)
            var prep = new byte[Math.Max(62, iface.InputLength)];
            prep[0] = 0x06;
            handle.GetInputReport(prep);

            byte[] req = BuildCloud2KingstonRequest(iface.OutputLength, cmd);
            if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
            Thread.Sleep(100);
            int readLen = Math.Max(64, iface.InputLength);
            for (int i = 0; i < 4; i++)
            {
                byte[] r = handle.Read(readLen, 300);
                if (r != null && r.Length >= 8 && r[0] == 0x0B && r[2] == 0xBB && r[3] == cmd)
                    return r;
            }
            return null;
        }

        internal static byte[] BuildCloud2KingstonRequest(int outputLength, byte cmd)
        {
            int len = Math.Max(62, outputLength);
            var req = new byte[len];
            byte[] header = new byte[]
            {
                0x06, 0x00, 0x02, 0x00, 0x9A, 0x00, 0x00, 0x68,
                0x4A, 0x8E, 0x0A, 0x00, 0x00, 0x00, 0xBB, cmd, 0x00
            };
            Buffer.BlockCopy(header, 0, req, 0, header.Length);
            return req;
        }

        internal static int? ParseCloud2KingstonLevel(byte[] r)
        {
            if (r == null || r.Length <= 7) return null;
            if (r[0] != 0x0B || r[2] != 0xBB || r[3] != 0x02) return null;
            return r[7] <= 100 ? (int?)r[7] : null;
        }

        internal static int? ParseCloud2KingstonChargeState(byte[] r)
        {
            if (r == null || r.Length <= 4) return null;
            if (r[0] != 0x0B || r[2] != 0xBB || r[3] != 0x03) return null;
            return r[4] <= 2 ? (int?)r[4] : null;
        }

        // ---- 4. Cloud Alpha Wireless (03F0:098D) ----

        private ProbeResult ProbeAlpha(DeviceGroup group)
        {
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFF43 && i.Usage == 0x0202 && i.OutputLength >= 3)
                .ToList();
            if (candidates.Count == 0)
            {
                candidates = group.Interfaces
                    .Where(i => i.UsagePage >= 0xFF00 && i.OutputLength >= 3)
                    .ToList();
            }

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;

                    // 1) Connection check (selector 0x03): value 1 = disconnected
                    byte[] connReply = QueryAlphaSelector(handle, iface, 0x03);
                    if (connReply != null && connReply.Length >= 4 && connReply[3] == 1)
                        return Result(null, false, false, true, Name, "接收器在线，耳机未开机");

                    // 2) Charging state (selector 0x0C)
                    byte[] chgReply = QueryAlphaSelector(handle, iface, 0x0C);
                    bool charging = chgReply != null && chgReply.Length >= 4 && chgReply[3] == 1;

                    // 3) Battery level (selector 0x0B)
                    byte[] batReply = QueryAlphaSelector(handle, iface, 0x0B);
                    int? percent = ParseAlpha(batReply);
                    if (!percent.HasValue) continue;
                    return Result(percent.Value, charging && percent.Value < 100, percent.Value >= 100, false, Name, "HyperX 0x21BB0B");
                }
            }
            if (candidates.Count > 0 && (group.Known == null || group.Known.Wireless))
                return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private static byte[] QueryAlphaSelector(HidHandle handle, HidInterfaceInfo iface, byte selector)
        {
            int outLen = iface.OutputLength >= 3 ? iface.OutputLength : 31;
            byte[] request = Pad(new byte[] { 0x21, 0xBB, selector }, outLen);
            if (!handle.Write(request, 500) && !handle.SetOutputReport(request)) return null;
            int readLen = Math.Max(64, iface.InputLength);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
            while (DateTime.UtcNow < deadline)
            {
                byte[] r = handle.Read(readLen, 200);
                if (r != null && r.Length >= 4 && r[0] == 0x21 && r[1] == 0xBB && r[2] == selector)
                    return r;
            }
            return null;
        }

        public static int? ParseAlpha(byte[] response)
        {
            if (response == null || response.Length < 4 || response[0] != 0x21 || response[1] != 0xBB || response[2] != 0x0B)
                return null;
            int percent = response[3];
            if (percent < 0 || percent > 100) return null;
            return percent;
        }

        // ---- 5. Cloud III / Cloud II Core (0x66 over FF13:0001) ----

        private ProbeResult ProbeCloudIII(DeviceGroup group)
        {
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFF13 && i.Usage == 0x0001 && (i.OutputLength >= 62 || i.FeatureLength >= 62))
                .ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    byte[] batReply = QueryCloudIII(handle, iface, 0x89, 0x0D);
                    int? percent = ParseCloudIIIBattery(batReply);
                    if (!percent.HasValue) continue;
                    byte[] chgReply = QueryCloudIII(handle, iface, 0x8A, 0x0C);
                    int? chgState = ParseCloudIIIChargeState(chgReply);
                    bool charging = chgState == 1;
                    bool full = chgState == 2 || percent.Value >= 100;
                    return Result(percent.Value, charging && percent.Value < 100, full, false, Name, "HyperX Cloud III 0x66");
                }
            }
            if (candidates.Count > 0 && (group.Known == null || group.Known.Wireless))
                return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private static byte[] QueryCloudIII(HidHandle handle, HidInterfaceInfo iface, byte command, byte altRespId)
        {
            int length = Math.Max(62, iface.OutputLength);
            var request = new byte[length];
            request[0] = 0x66; request[1] = command;
            if (!handle.Write(request, 500) && !handle.SetOutputReport(request))
            {
                if (iface.FeatureLength < 5) return null;
                request = Pad(request, Math.Max(iface.FeatureLength, length));
                if (!handle.SetFeature(request)) return null;
            }
            Thread.Sleep(80);
            int readLen = Math.Max(64, iface.InputLength);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(900);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = handle.Read(readLen, 200);
                if (response != null && response.Length >= 5 && response[0] == 0x66 &&
                    (response[1] == command || response[1] == altRespId))
                {
                    return response;
                }
            }
            return null;
        }

        internal static int? ParseCloudIIIBattery(byte[] r)
        {
            if (r == null || r.Length < 5 || r[0] != 0x66) return null;
            if (r[1] != 0x89 && r[1] != 0x0D) return null;
            if (r[2] == 0 && r[3] == 0) return null; // unready / empty slot
            return r[4] <= 100 ? (int?)r[4] : null;
        }

        internal static int? ParseCloudIIIChargeState(byte[] r)
        {
            if (r == null || r.Length < 3 || r[0] != 0x66) return null;
            if (r[1] != 0x8A && r[1] != 0x0C) return null;
            return r[2] <= 2 ? (int?)r[2] : null;
        }

        // ---- 6. Cloud III S Wireless (0x0C / 0x0D across IF3 collections) ----

        private ProbeResult ProbeCloudIIIS(DeviceGroup group)
        {
            var cols = group.Interfaces
                .OrderBy(i => i.UsagePage >= 0xFF00 ? 0 : 1)
                .ThenBy(i => i.UsagePage)
                .ToList();
            if (cols.Count == 0) return null;

            var handles = new List<HidHandle>();
            var ifaces = new List<HidInterfaceInfo>();
            try
            {
                foreach (HidInterfaceInfo iface in cols)
                {
                    string err;
                    HidHandle h = HidHandle.Open(iface.Path, true, out err);
                    if (h != null) { handles.Add(h); ifaces.Add(iface); }
                }
                if (handles.Count == 0) return null;

                int writerIdx = -1;
                int? level = AskCloudIIIS(handles, ifaces, ref writerIdx, 0x06, true);
                if (!level.HasValue) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");

                int? chgState = AskCloudIIIS(handles, ifaces, ref writerIdx, 0x48, false);
                bool charging = chgState == 1;
                bool full = chgState == 2 || level.Value >= 100;
                return Result(level.Value, charging && level.Value < 100, full, false, Name, "HyperX Cloud III S 2.4G");
            }
            finally
            {
                foreach (HidHandle h in handles)
                {
                    try { h.Dispose(); } catch { }
                }
            }
        }

        private static int? AskCloudIIIS(List<HidHandle> handles, List<HidInterfaceInfo> ifaces, ref int writerIdx, byte cmd, bool wantBattery)
        {
            bool sent = false;
            if (writerIdx >= 0 && writerIdx < handles.Count)
            {
                byte[] req = BuildCloudIIISRequest(ifaces[writerIdx].OutputLength, cmd);
                sent = handles[writerIdx].Write(req, 400) || handles[writerIdx].SetOutputReport(req);
            }
            if (!sent)
            {
                for (int i = 0; i < handles.Count; i++)
                {
                    if (ifaces[i].UsagePage < 0xFF00 || ifaces[i].OutputLength <= 0) continue;
                    byte[] req = BuildCloudIIISRequest(ifaces[i].OutputLength, cmd);
                    if (handles[i].Write(req, 400) || handles[i].SetOutputReport(req))
                    {
                        writerIdx = i;
                        sent = true;
                        break;
                    }
                }
            }
            if (!sent) return null;

            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 900)
            {
                for (int i = 0; i < handles.Count; i++)
                {
                    byte[] r = handles[i].Read(Math.Max(64, ifaces[i].InputLength), 60);
                    if (r == null) continue;
                    bool isBattery;
                    int? val = ParseCloudIIISReply(r, out isBattery);
                    if (val.HasValue && isBattery == wantBattery) return val;
                }
            }
            return null;
        }

        internal static byte[] BuildCloudIIISRequest(int outputLength, byte cmd)
        {
            int len = Math.Max(64, outputLength);
            var req = new byte[len];
            req[0] = 0x0C; req[1] = 0x02; req[2] = 0x03; req[3] = 0x01; req[4] = 0x00; req[5] = cmd;
            return req;
        }

        internal static int? ParseCloudIIISReply(byte[] r, out bool isBattery)
        {
            isBattery = false;
            if (r == null || r.Length < 7) return null;
            if (r[0] == 0x0C)
            {
                if (r[5] == 0x06 && r[6] <= 100) { isBattery = true; return r[6]; }
                if (r[5] == 0x48 && r[6] <= 2) { isBattery = false; return r[6]; }
                return null;
            }
            if (r[0] == 0x0D)
            {
                if (r[4] == 1 && r[5] <= 100) { isBattery = true; return r[5]; }
                if (r[4] == 10 && r[5] <= 2) { isBattery = false; return r[5]; }
            }
            return null;
        }

        // ---- 7. Cloud Alpha 2 (03F0:08BE over FF13:FF00) ----

        private ProbeResult ProbeAlpha2(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF13 && i.Usage == 0xFF00);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                int readLen = Math.Max(64, iface.InputLength);
                for (int d = 0; d < 16; d++)
                {
                    if (handle.Read(readLen, 10) == null) break;
                }

                byte[] req = BuildAlpha2Request(iface.OutputLength);
                if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;

                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 1200)
                {
                    byte[] r = handle.Read(readLen, 150);
                    if (r == null) continue;
                    bool charging;
                    int? pct = ParseAlpha2Reply(r, out charging);
                    if (pct.HasValue)
                        return Result(pct.Value, charging && pct.Value < 100, pct.Value >= 100, false, Name, "HyperX Cloud Alpha 2 2.4G");
                }
            }
            return Result(null, false, false, true, Name, "底座在线，耳机未开机");
        }

        internal static byte[] BuildAlpha2Request(int outputLength)
        {
            int len = Math.Max(64, outputLength);
            var req = new byte[len];
            req[0] = 0x50; req[1] = 0x02;
            return req;
        }

        internal static int? ParseAlpha2Reply(byte[] r, out bool charging)
        {
            charging = false;
            if (r == null || r.Length <= 6 || r[0] != 0x51 || r[1] != 0x02) return null;
            int level = r[2];
            if (level > 100) return null;
            charging = (r[6] & 0x80) != 0;
            return level;
        }

        // ---- 8. Cloud Core Wireless (173F / 1740 Feature 0xFF) ----

        private ProbeResult ProbeCloudCore(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF00 && i.Usage == 0x0001 && i.FeatureLength >= 64);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                byte[] req = BuildCloudCoreRequest(iface.FeatureLength);
                if (!handle.SetFeature(req, 500)) return null;

                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 280)
                {
                    var reply = new byte[Math.Max(64, iface.FeatureLength)];
                    reply[0] = 0xFF;
                    if (handle.GetFeature(reply, 300))
                    {
                        bool? charging;
                        int? voltageMv = ParseCloudCoreReply(reply, out charging);
                        if (voltageMv.HasValue)
                        {
                            int pct = VoltageCurveToPercent(voltageMv.Value);
                            bool isChg = charging == true;
                            ProbeResult res = Result(pct, isChg && pct < 100, pct >= 100, false, Name, "HyperX Cloud Core 电压估算");
                            res.VoltageMv = voltageMv.Value;
                            return res;
                        }
                    }
                    Thread.Sleep(15);
                }
            }
            if (group.Known == null || group.Known.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        internal static byte[] BuildCloudCoreRequest(int featureLength)
        {
            int len = Math.Max(64, featureLength);
            var req = new byte[len];
            byte[] header = new byte[] { 0xFF, 0x07, 0x00, 0xFD, 0x04, 0x0C, 0xF1, 0x02, 0x01, 0x04, 0xF0, 0x0C };
            Buffer.BlockCopy(header, 0, req, 0, header.Length);
            return req;
        }

        internal static int? ParseCloudCoreReply(byte[] r, out bool? charging)
        {
            charging = null;
            if (r == null || r.Length < 13 || r[0] != 0xFF || r[1] != 0x12) return null;
            int mv = r[11] | (r[12] << 8);
            if (mv < 2500 || mv > 4500) return null;
            if (r[9] == 0x05) charging = true;
            else if (r[9] == 0x03) charging = false;
            return mv;
        }

        // ---- 9. Pulsefire Haste 2 Wireless (NGENUITY 0x50 0x02 mouse) ----

        private ProbeResult ProbeNgenuityMouse(DeviceGroup group)
        {
            HidInterfaceInfo iface = group.Interfaces
                .Where(i => i.UsagePage == 0xFF00 && i.OutputLength >= 64)
                .OrderByDescending(i => i.InterfaceNumber == 2)
                .ThenByDescending(i => i.Usage == 0x0001)
                .FirstOrDefault();
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                int readLen = Math.Max(64, iface.InputLength);

                // 1) RF link check: 52 01 -> 53 01 <linked>
                byte[] linkReply = QueryNgenuity(handle, iface.OutputLength, readLen, 0x52, 0x01, 0x53);
                if (linkReply != null && linkReply.Length >= 3 && linkReply[2] == 0)
                    return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");

                // 2) Battery query: 50 02 -> 51 02 <pct> <chg> <temp i16> <mv u16>
                byte[] batReply = QueryNgenuity(handle, iface.OutputLength, readLen, 0x50, 0x02, 0x51);
                bool charging;
                bool full;
                int? mv;
                int? pct = ParseNgenuityBattery(batReply, out charging, out full, out mv);
                if (pct.HasValue)
                {
                    ProbeResult res = Result(pct.Value, charging && pct.Value < 100, full || pct.Value >= 100, false, Name, "HyperX NGENUITY 2.4G");
                    res.VoltageMv = mv;
                    return res;
                }
            }
            return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");
        }

        private static byte[] QueryNgenuity(HidHandle handle, int outputLength, int readLength, byte cmd, byte sub, byte replyId)
        {
            byte[] req = BuildNgenuityRequest(outputLength, cmd, sub);
            if (!handle.Write(req, 400) && !handle.SetOutputReport(req)) return null;
            Thread.Sleep(15);
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 450)
            {
                byte[] r = handle.Read(readLength, 80);
                if (r != null && r.Length >= 3 && r[0] == replyId && r[1] == sub)
                    return r;
            }
            return null;
        }

        internal static byte[] BuildNgenuityRequest(int outputLength, byte cmd, byte sub)
        {
            int len = Math.Max(64, outputLength);
            var req = new byte[len];
            req[0] = cmd; req[1] = sub;
            return req;
        }

        internal static int? ParseNgenuityBattery(byte[] r, out bool charging, out bool full, out int? voltageMv)
        {
            charging = false; full = false; voltageMv = null;
            if (r == null || r.Length < 10 || r[0] != 0x51 || r[1] != 0x02) return null;
            int level = r[2];
            if (level > 100) return null;
            byte state = r[3];
            charging = state == 1;
            full = state == 2;
            int mv = r[6] | (r[7] << 8);
            if (mv >= 2500 && mv <= 4600) voltageMv = mv;
            return level;
        }
    }
}
