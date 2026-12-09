using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace DeskVolt
{
    internal enum SteelSeriesFamily
    {
        Nova7Fine = 1,
        Nova7Coarse = 2,
        Nova5 = 3,
        Arctis7Plus = 4,
        GameBuds = 5,
        NovaPro = 6,
        NovaElite = 7,
        Arctis1 = 8,
        Arctis7 = 9,
        Arctis7_2019 = 10,
        Arctis9 = 11,
        ArctisProWireless = 12,
        MouseAerox = 13,
        MouseRival = 14
    }

    internal sealed class SteelSeriesDeviceInfo
    {
        public readonly KnownModel Model;
        public readonly SteelSeriesFamily Family;

        public SteelSeriesDeviceInfo(string name, DeviceKind kind, bool wireless, SteelSeriesFamily family)
        {
            Model = new KnownModel(name, kind, wireless);
            Family = family;
        }
    }

    /// <summary>
    /// Single-source model & protocol catalog for SteelSeries wireless headsets, earbuds,
    /// and mice (VID 0x1038).
    /// </summary>
    public static class SteelSeriesCatalog
    {
        private static readonly Dictionary<ushort, SteelSeriesDeviceInfo> Map = Build();

        private static Dictionary<ushort, SteelSeriesDeviceInfo> Build()
        {
            var m = new Dictionary<ushort, SteelSeriesDeviceInfo>();

            // Nova 7 fine (0..100%)
            Add(m, 0x22A1, "SteelSeries Arctis Nova 7", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x227E, "SteelSeries Arctis Nova 7 Gen 2", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x2258, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x229E, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x22AD, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x22A5, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x22A9, "SteelSeries Arctis Nova 7 Diablo IV", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x22A7, "SteelSeries Arctis Nova 7P", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);
            Add(m, 0x2298, "SteelSeries Arctis Nova 7P", DeviceKind.Headset, SteelSeriesFamily.Nova7Fine);

            // Nova 7 coarse (0..4)
            Add(m, 0x2202, "SteelSeries Arctis Nova 7", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);
            Add(m, 0x2206, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);
            Add(m, 0x220A, "SteelSeries Arctis Nova 7P", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);
            Add(m, 0x223A, "SteelSeries Arctis Nova 7 Diablo IV", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);
            Add(m, 0x227A, "SteelSeries Arctis Nova 7 WoW Edition", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);
            Add(m, 0x22A4, "SteelSeries Arctis Nova 7X", DeviceKind.Headset, SteelSeriesFamily.Nova7Coarse);

            // Nova 5 & Nova 3
            Add(m, 0x2232, "SteelSeries Arctis Nova 5", DeviceKind.Headset, SteelSeriesFamily.Nova5);
            Add(m, 0x2253, "SteelSeries Arctis Nova 5X", DeviceKind.Headset, SteelSeriesFamily.Nova5);
            Add(m, 0x2269, "SteelSeries Arctis Nova 3P Wireless", DeviceKind.Headset, SteelSeriesFamily.Nova5);
            Add(m, 0x226D, "SteelSeries Arctis Nova 3X Wireless", DeviceKind.Headset, SteelSeriesFamily.Nova5);

            // Arctis 7+
            Add(m, 0x220E, "SteelSeries Arctis 7+", DeviceKind.Headset, SteelSeriesFamily.Arctis7Plus);
            Add(m, 0x2212, "SteelSeries Arctis 7P+", DeviceKind.Headset, SteelSeriesFamily.Arctis7Plus);
            Add(m, 0x2216, "SteelSeries Arctis 7X+", DeviceKind.Headset, SteelSeriesFamily.Arctis7Plus);
            Add(m, 0x2236, "SteelSeries Arctis 7+ Destiny", DeviceKind.Headset, SteelSeriesFamily.Arctis7Plus);

            // Arctis GameBuds
            Add(m, 0x230A, "SteelSeries Arctis GameBuds", DeviceKind.Headset, SteelSeriesFamily.GameBuds);
            Add(m, 0x2317, "SteelSeries Arctis GameBuds X", DeviceKind.Headset, SteelSeriesFamily.GameBuds);

            // Arctis Nova Pro Wireless & Nova Elite base stations
            Add(m, 0x12E0, "SteelSeries Arctis Nova Pro Wireless", DeviceKind.Headset, SteelSeriesFamily.NovaPro);
            Add(m, 0x12E5, "SteelSeries Arctis Nova Pro Wireless X", DeviceKind.Headset, SteelSeriesFamily.NovaPro);
            Add(m, 0x2244, "SteelSeries Arctis Nova Elite", DeviceKind.Headset, SteelSeriesFamily.NovaElite);

            // Classic Arctis headsets
            Add(m, 0x12B3, "SteelSeries Arctis 1 Wireless", DeviceKind.Headset, SteelSeriesFamily.Arctis1);
            Add(m, 0x12B6, "SteelSeries Arctis 1 Wireless Xbox", DeviceKind.Headset, SteelSeriesFamily.Arctis1);
            Add(m, 0x12D7, "SteelSeries Arctis 7X", DeviceKind.Headset, SteelSeriesFamily.Arctis1);
            Add(m, 0x12D5, "SteelSeries Arctis 7P", DeviceKind.Headset, SteelSeriesFamily.Arctis1);
            Add(m, 0x1260, "SteelSeries Arctis 7", DeviceKind.Headset, SteelSeriesFamily.Arctis7);
            Add(m, 0x1252, "SteelSeries Arctis Pro Wireless (2019)", DeviceKind.Headset, SteelSeriesFamily.Arctis7);
            Add(m, 0x12AD, "SteelSeries Arctis 7 (2019)", DeviceKind.Headset, SteelSeriesFamily.Arctis7_2019);
            Add(m, 0x12C2, "SteelSeries Arctis 9", DeviceKind.Headset, SteelSeriesFamily.Arctis9);
            Add(m, 0x1290, "SteelSeries Arctis Pro Wireless", DeviceKind.Headset, SteelSeriesFamily.ArctisProWireless);

            // Wireless mice (Aerox & Rival)
            Add(m, 0x1838, "SteelSeries Aerox 3 Wireless", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1878, "SteelSeries Aerox 3 Wireless CS2 Dragon Lore", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1852, "SteelSeries Aerox 5 Wireless", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x185C, "SteelSeries Aerox 5 Wireless Destiny 2", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1860, "SteelSeries Aerox 5 Wireless Diablo IV", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1858, "SteelSeries Aerox 9 Wireless", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1874, "SteelSeries Aerox 9 Wireless WoW Edition", DeviceKind.Mouse, SteelSeriesFamily.MouseAerox);
            Add(m, 0x1830, "SteelSeries Rival 3 Wireless", DeviceKind.Mouse, SteelSeriesFamily.MouseRival);
            Add(m, 0x1872, "SteelSeries Rival 3 Wireless Gen 2", DeviceKind.Mouse, SteelSeriesFamily.MouseRival);

            return m;
        }

        private static void Add(Dictionary<ushort, SteelSeriesDeviceInfo> map, ushort pid, string name, DeviceKind kind, SteelSeriesFamily family)
        {
            map[pid] = new SteelSeriesDeviceInfo(name, kind, true, family);
        }

        internal static SteelSeriesDeviceInfo Find(ushort pid)
        {
            SteelSeriesDeviceInfo info;
            return Map.TryGetValue(pid, out info) ? info : null;
        }

        public static KnownModel FindModel(ushort pid)
        {
            SteelSeriesDeviceInfo info = Find(pid);
            return info != null ? info.Model : null;
        }

        public static int Count { get { return Map.Count; } }
    }

    /// <summary>
    /// SteelSeries 2.4G wireless headsets (Arctis 1/7/7+/9/Pro, Nova 3/5/7/Pro/Elite, GameBuds)
    /// and wireless mice (Aerox 3/5/9, Rival 3 / Gen 2).
    /// </summary>
    public sealed class SteelSeriesProtocol : HidProtocol
    {
        public const ushort VendorId = 0x1038;

        public override string Name { get { return "SteelSeries HID"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return false;
            return SteelSeriesCatalog.Find(group.Pid) != null && group.Interfaces.Any(i => i.UsagePage >= 0xFF00);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return null;
            SteelSeriesDeviceInfo info = SteelSeriesCatalog.Find(group.Pid);
            if (info == null) return null;

            switch (info.Family)
            {
                case SteelSeriesFamily.MouseAerox:
                    return ProbeMouse(group, false);
                case SteelSeriesFamily.MouseRival:
                    return ProbeMouse(group, true);
                case SteelSeriesFamily.NovaElite:
                    return ProbeNovaElite(group);
                case SteelSeriesFamily.Arctis7_2019:
                    return ProbeArctis7_2019(group);
                case SteelSeriesFamily.ArctisProWireless:
                    return ProbeArctisProWireless(group);
                default:
                    return ProbeStandardHeadset(group, info);
            }
        }

        private ProbeResult ProbeMouse(DeviceGroup group, bool isRival)
        {
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFFC0 && i.OutputLength >= 2 && i.InputLength >= 3)
                .OrderByDescending(i => i.InterfaceNumber == 3)
                .ThenByDescending(i => i.Usage == 0x0001)
                .ToList();

            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = BuildMouseRequest(isRival, Math.Max(65, iface.OutputLength));
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    for (int round = 0; round < 2; round++)
                    {
                        if (!handle.Write(request, 400) && !handle.SetOutputReport(request)) break;
                        for (int attempt = 0; attempt < 5; attempt++)
                        {
                            byte[] reply = handle.Read(Math.Max(64, iface.InputLength), 180);
                            ProbeResult parsed = ParseMouse(reply, isRival);
                            if (parsed != null) return parsed;
                        }
                    }
                }
            }

            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，鼠标未唤醒");
            return null;
        }

        private ProbeResult ProbeStandardHeadset(DeviceGroup group, SteelSeriesDeviceInfo info)
        {
            var candidates = SelectHeadsetInterfaces(group, info.Family);
            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = BuildHeadsetRequest(group.Pid, Math.Max(32, iface.OutputLength));
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    if (!handle.Write(request, 400) && !handle.SetOutputReport(request)) continue;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        byte[] reply = handle.Read(Math.Max(64, iface.InputLength), 220);
                        ProbeResult parsed = ParseHeadset(reply, group.Pid);
                        if (parsed != null) return parsed;
                    }
                }
            }

            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private ProbeResult ProbeArctis7_2019(DeviceGroup group)
        {
            var candidates = SelectHeadsetInterfaces(group, SteelSeriesFamily.Arctis7_2019);
            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    int outLen = Math.Max(32, iface.OutputLength);
                    int inLen = Math.Max(64, iface.InputLength);

                    // 1) Connection check: 06 14 -> 06 14 <link> (0x03 = connected)
                    var linkReq = new byte[outLen];
                    linkReq[0] = 0x06; linkReq[1] = 0x14;
                    if (handle.Write(linkReq, 400) || handle.SetOutputReport(linkReq))
                    {
                        for (int attempt = 0; attempt < 4; attempt++)
                        {
                            byte[] lr = handle.Read(inLen, 180);
                            if (lr == null) break;
                            int off = lr.Length >= 4 && lr[0] == 0x00 && lr[1] == 0x06 ? 1 : 0;
                            if (lr.Length - off >= 3 && lr[off] == 0x06 && lr[off + 1] == 0x14)
                            {
                                if (lr[off + 2] != 0x03)
                                    return Result(null, false, false, true, Name, "耳机未开机或休眠");
                                break;
                            }
                        }
                    }

                    // 2) Battery query: 06 18 -> 06 18 <level>
                    byte[] batReq = BuildHeadsetRequest(group.Pid, outLen);
                    if (!handle.Write(batReq, 400) && !handle.SetOutputReport(batReq)) continue;
                    for (int attempt = 0; attempt < 5; attempt++)
                    {
                        byte[] reply = handle.Read(inLen, 220);
                        ProbeResult parsed = ParseHeadset(reply, group.Pid);
                        if (parsed != null) return parsed;
                    }
                }
            }

            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private ProbeResult ProbeArctisProWireless(DeviceGroup group)
        {
            var candidates = SelectHeadsetInterfaces(group, SteelSeriesFamily.ArctisProWireless);
            foreach (HidInterfaceInfo iface in candidates)
            {
                foreach (bool prefixZero in new bool[] { false, true })
                {
                    string error;
                    using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                    {
                        if (handle == null) break;
                        int outLen = Math.Max(31, iface.OutputLength);
                        int inLen = Math.Max(64, iface.InputLength);

                        byte[] stateReq = BuildProWirelessRequest(0x41, outLen, prefixZero);
                        if (!handle.Write(stateReq, 400) && !handle.SetOutputReport(stateReq)) continue;

                        byte? state = null;
                        for (int i = 0; i < 4; i++)
                        {
                            byte[] r = handle.Read(inLen, 200);
                            if (r == null || r.Length < 1) break;
                            byte val = (r[0] == 0x00 && r.Length > 1 && (r[1] == 0x02 || r[1] == 0x04)) ? r[1] : r[0];
                            if (val == 0x02 || val == 0x04) { state = val; break; }
                        }
                        if (!state.HasValue) continue;
                        if (state.Value == 0x02) return Result(null, false, false, true, Name, "耳机未开机或休眠");

                        byte[] batReq = BuildProWirelessRequest(0x40, outLen, prefixZero);
                        if (!handle.Write(batReq, 400) && !handle.SetOutputReport(batReq)) continue;
                        for (int i = 0; i < 4; i++)
                        {
                            byte[] r = handle.Read(inLen, 200);
                            ProbeResult parsed = ParseProWirelessBattery(r);
                            if (parsed != null) return parsed;
                        }
                    }
                }
            }

            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private ProbeResult ProbeNovaElite(DeviceGroup group)
        {
            var if3 = group.Interfaces
                .Where(i => i.UsagePage >= 0xFF00 && (i.InterfaceNumber == 3 || i.InterfaceNumber < 0))
                .OrderBy(i => i.UsagePage == 0xFFC0 ? 0 : 1)
                .ThenBy(i => i.Usage)
                .ToList();
            if (if3.Count == 0) return null;

            var handles = new List<HidHandle>();
            var ifaces = new List<HidInterfaceInfo>();
            try
            {
                foreach (HidInterfaceInfo iface in if3)
                {
                    string err;
                    HidHandle h = HidHandle.Open(iface.Path, true, out err);
                    if (h != null) { handles.Add(h); ifaces.Add(iface); }
                }
                if (handles.Count == 0) return null;

                // Send 01 B0 (64 bytes) to first vendor collection that accepts it.
                for (int i = 0; i < handles.Count; i++)
                {
                    byte[] req = BuildNovaEliteRequest(ifaces[i].OutputLength);
                    if (handles[i].Write(req, 400) || handles[i].SetOutputReport(req)) break;
                }

                int? level = null;
                bool charging = false;
                byte? powerState = null;
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 1000 && (!level.HasValue || !powerState.HasValue))
                {
                    for (int i = 0; i < handles.Count; i++)
                    {
                        byte[] reply = handles[i].Read(Math.Max(64, ifaces[i].InputLength), 80);
                        if (reply == null) continue;

                        int? directLevel;
                        bool directChg;
                        byte directPower;
                        if (ParseNovaEliteDirectReply(reply, out directLevel, out directChg, out directPower))
                        {
                            if (directLevel.HasValue) { level = directLevel; charging = directChg; }
                            powerState = directPower;
                            if (powerState.Value == 0x01) break;
                            continue;
                        }

                        int? frameLevel;
                        bool frameChg;
                        byte? framePower;
                        if (ParseNovaEliteFrame(reply, out frameLevel, out frameChg, out framePower))
                        {
                            if (frameLevel.HasValue) { level = frameLevel; charging = frameChg; }
                            if (framePower.HasValue)
                            {
                                powerState = framePower.Value;
                                if (powerState.Value == 0x01) break;
                            }
                        }
                    }
                    if (powerState.HasValue && powerState.Value == 0x01) break;
                }

                if (powerState.HasValue && powerState.Value == 0x01)
                    return Result(null, false, false, true, Name, "耳机未开机或休眠");
                if (level.HasValue)
                {
                    bool isCharging = charging || (powerState.HasValue && powerState.Value == 0x02);
                    return Result(level.Value, isCharging && level.Value < 100, level.Value >= 100, false, Name, "Arctis Nova Elite 2.4G");
                }
            }
            finally
            {
                foreach (HidHandle h in handles)
                {
                    try { h.Dispose(); } catch { }
                }
            }

            return Result(null, false, false, true, Name, "底座在线，耳机未开机");
        }

        private static List<HidInterfaceInfo> SelectHeadsetInterfaces(DeviceGroup group, SteelSeriesFamily family)
        {
            switch (family)
            {
                case SteelSeriesFamily.Arctis1:
                    return group.Interfaces
                        .Where(i => i.UsagePage == 0xFF43 && i.OutputLength >= 2 && i.InputLength >= 4)
                        .OrderByDescending(i => i.InterfaceNumber == 3)
                        .ThenByDescending(i => i.Usage == 0x0202)
                        .ToList();

                case SteelSeriesFamily.Arctis7:
                case SteelSeriesFamily.Arctis7_2019:
                    return group.Interfaces
                        .Where(i => i.UsagePage >= 0xFF00 && i.OutputLength >= 2 && i.InputLength >= 4 &&
                                    (i.UsagePage == 0xFF43 || i.InterfaceNumber == 5 || i.InterfaceNumber < 0))
                        .OrderByDescending(i => i.UsagePage == 0xFF43 && i.Usage == 0x0202)
                        .ThenByDescending(i => i.InterfaceNumber == 5)
                        .ToList();

                case SteelSeriesFamily.Arctis9:
                case SteelSeriesFamily.ArctisProWireless:
                    return group.Interfaces
                        .Where(i => i.UsagePage >= 0xFF00 && i.OutputLength >= 2 && i.InputLength >= 4 &&
                                    (i.InterfaceNumber == 0 || i.InterfaceNumber < 0))
                        .OrderBy(i => i.UsagePage)
                        .ToList();

                case SteelSeriesFamily.NovaPro:
                    return group.Interfaces
                        .Where(i => (i.UsagePage == 0xFFC0 || i.UsagePage == 0xFF00) && i.OutputLength >= 2 && i.InputLength >= 16)
                        .OrderByDescending(i => i.InterfaceNumber == 4 || i.InterfaceNumber == 3)
                        .ThenByDescending(i => i.Usage == 0x0001)
                        .ToList();

                default:
                    return group.Interfaces
                        .Where(i => i.UsagePage == 0xFFC0 && i.Usage == 0x0001 && i.OutputLength >= 2 && i.InputLength >= 5)
                        .OrderByDescending(i => i.InterfaceNumber == 3)
                        .ToList();
            }
        }

        internal static byte[] BuildHeadsetRequest(ushort pid, int size)
        {
            var report = new byte[Math.Max(4, size)];
            SteelSeriesDeviceInfo info = SteelSeriesCatalog.Find(pid);
            SteelSeriesFamily family = info != null ? info.Family : SteelSeriesFamily.Nova7Fine;

            switch (family)
            {
                case SteelSeriesFamily.Arctis1:
                    report[0] = 0x06; report[1] = 0x12;
                    break;
                case SteelSeriesFamily.Arctis7:
                case SteelSeriesFamily.Arctis7_2019:
                    report[0] = 0x06; report[1] = 0x18;
                    break;
                case SteelSeriesFamily.Arctis9:
                    report[0] = 0x00; report[1] = 0x20;
                    break;
                case SteelSeriesFamily.NovaPro:
                    report[0] = 0x06; report[1] = 0xB0;
                    break;
                default:
                    report[0] = 0x00; report[1] = 0xB0;
                    break;
            }
            return report;
        }

        internal static byte[] BuildProWirelessRequest(byte cmd, int size, bool prefixZero)
        {
            int len = Math.Max(prefixZero ? 32 : 31, size);
            var report = new byte[len];
            int off = prefixZero ? 1 : 0;
            report[off] = cmd;
            report[off + 1] = 0xAA;
            return report;
        }

        internal static byte[] BuildNovaEliteRequest(int outputLength)
        {
            int len = Math.Max(64, outputLength);
            var report = new byte[len];
            report[0] = 0x01;
            report[1] = 0xB0;
            return report;
        }

        internal static ProbeResult ParseHeadset(byte[] b, ushort pid)
        {
            if (b == null || b.Length < 3) return null;
            SteelSeriesDeviceInfo info = SteelSeriesCatalog.Find(pid);
            SteelSeriesFamily family = info != null ? info.Family : SteelSeriesFamily.Nova7Fine;
            int offset = b[0] == 0 ? 1 : 0;

            switch (family)
            {
                case SteelSeriesFamily.Arctis1:
                {
                    if (b.Length - offset < 4 || b[offset] != 0x06 || b[offset + 1] != 0x12) return null;
                    if (b[offset + 2] == 0x01) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    int pct = b[offset + 3];
                    if (pct > 100) return null;
                    return Result(pct, false, pct >= 100, false, "SteelSeries HID", "Arctis 2.4G");
                }

                case SteelSeriesFamily.Arctis7:
                case SteelSeriesFamily.Arctis7_2019:
                {
                    int o = (b[0] == 0x00 && b.Length >= 4 && b[1] == 0x06) ? 1 : 0;
                    if (b.Length - o < 3 || b[o] != 0x06 || b[o + 1] != 0x18) return null;
                    bool hasStatus = b.Length - o >= 4 && b[o + 3] <= 2;
                    bool chg = hasStatus && b[o + 3] == 2;
                    if (b[o + 2] == 0)
                    {
                        if (chg) return Result(0, true, false, false, "SteelSeries HID", "Arctis 2.4G");
                        return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    }
                    int pct = ClampPercent(b[o + 2]);
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis 2.4G");
                }

                case SteelSeriesFamily.Arctis9:
                {
                    int o = (b[0] == 0x00 && b.Length >= 6 && (b[1] == 0xAA || b[1] == 0x55)) ? 1 : 0;
                    if (b.Length - o < 5) return null;
                    if (b[o] == 0x55) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    if (b[o] != 0xAA || b[o + 1] != 0x01) return null;
                    int raw = Math.Max(0x64, Math.Min(0x9A, (int)b[o + 3]));
                    int pct = (raw - 0x64) * 100 / (0x9A - 0x64);
                    bool chg = b[o + 4] == 0x01;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis 9 2.4G");
                }

                case SteelSeriesFamily.Arctis7Plus:
                {
                    if (b.Length - offset < 4 || b[offset] != 0xB0 || b[offset + 3] > 1) return null;
                    if (b[offset + 1] == 1) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    int raw = b[offset + 2];
                    if (raw > 4) return null;
                    int pct = ClampPercent((int)Math.Round(raw * 100.0 / 4.0));
                    bool chg = b[offset + 3] == 1;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis 7+ 4 格估算");
                }

                case SteelSeriesFamily.Nova5:
                {
                    if (b.Length - offset < 5 || b[offset] != 0xB0) return null;
                    if (b[offset + 1] == 0x02) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    int pct = b[offset + 3];
                    if (pct > 100) return null;
                    bool chg = b[offset + 4] == 0x01;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis Nova 2.4G");
                }

                case SteelSeriesFamily.GameBuds:
                {
                    if (b.Length - offset < 7 || b[offset] != 0xB0) return null;
                    int minLevel = -1;
                    for (int side = 0; side < 2; side++)
                    {
                        if (b[offset + 3 + side] == 0x03)
                        {
                            int lvl = b[offset + 5 + side];
                            if (lvl > 100) return null;
                            if (minLevel < 0 || lvl < minLevel) minLevel = lvl;
                        }
                    }
                    if (minLevel < 0) return Result(null, false, false, true, "SteelSeries HID", "耳机在充电仓内或休眠");
                    return Result(minLevel, false, minLevel >= 100, false, "SteelSeries HID", "Arctis GameBuds 2.4G");
                }

                case SteelSeriesFamily.NovaPro:
                {
                    if (b.Length < 16) return null;
                    if (b[15] == 1) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    if (b[15] != 2 && b[15] != 8) return null;
                    int raw = b[6];
                    if (raw > 8) return null;
                    int pct = ClampPercent((int)Math.Round(raw * 100.0 / 8.0));
                    bool chg = b[15] == 2;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis Nova Pro 8 格估算");
                }

                default:
                {
                    // Nova 7 fine & coarse
                    if (b.Length - offset < 4 || b[offset] != 0xB0 || b[offset + 1] != 0x03) return null;
                    int status = b[offset + 3];
                    if (status != 0 && status != 1 && status != 2 && status != 3 && status != 8) return null;
                    if (status == 0) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                    bool charging = status == 1 || status == 2;
                    if (family == SteelSeriesFamily.Nova7Coarse)
                    {
                        int raw = b[offset + 2];
                        if (raw > 4) return null;
                        int pct = ClampPercent((int)Math.Round(raw * 100.0 / 4.0));
                        return Result(pct, charging && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis Nova 4 格估算");
                    }
                    int fine = b[offset + 2];
                    if (fine > 100) return null;
                    return Result(fine, charging && fine < 100, fine >= 100, false, "SteelSeries HID", "Arctis Nova 2.4G");
                }
            }
        }

        internal static ProbeResult ParseProWirelessBattery(byte[] b)
        {
            if (b == null || b.Length < 1) return null;
            int raw = (b[0] == 0x00 && b.Length > 1 && b[1] <= 4) ? b[1] : b[0];
            if (raw > 4) return null;
            int pct = raw * 25;
            return Result(pct, false, pct >= 100, false, "SteelSeries HID", "Arctis Pro Wireless 5 档估算");
        }

        internal static bool ParseNovaEliteDirectReply(byte[] b, out int? level, out bool charging, out byte powerState)
        {
            level = null; charging = false; powerState = 0;
            if (b == null || b.Length <= 15 || b[0] != 0x01 || b[1] != 0xB0) return false;
            if (b[6] <= 100) level = b[6];
            charging = b[15] == 0x02;
            powerState = b[14];
            return true;
        }

        internal static bool ParseNovaEliteFrame(byte[] b, out int? level, out bool charging, out byte? powerState)
        {
            level = null; charging = false; powerState = null;
            if (b == null || b.Length < 5 || b[0] != 0x07) return false;
            if (b[1] == 0xB7 && b[2] <= 100)
            {
                level = b[2];
                charging = b[4] == 0x02;
                return true;
            }
            if (b[1] == 0xB5)
            {
                powerState = b[4];
                return true;
            }
            return false;
        }

        internal static byte[] BuildMouseRequest(bool isRival, int size)
        {
            var report = new byte[Math.Max(4, size)];
            if (isRival) { report[0] = 0x00; report[1] = 0xAA; report[2] = 0x01; }
            else { report[0] = 0x00; report[1] = 0xD2; }
            return report;
        }

        internal static ProbeResult ParseMouse(byte[] b, bool isRival)
        {
            if (b == null || b.Length < 2) return null;
            int i = (b[0] == 0x00 && b.Length > 1) ? 1 : 0;

            if (isRival)
            {
                // Shape 1: AA echo -> AA <level> <?> <charging>
                if (b.Length - i >= 4 && b[i] == 0xAA)
                {
                    if (b[i + 1] > 100 || b[i + 3] > 1) return null;
                    int pct = b[i + 1];
                    bool chg = b[i + 3] == 1;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Rival 无线鼠标");
                }
                // Shape 2: un-echoed rivalcfg layout -> <level 1..100> <0x00> <0|1>
                if (b.Length - i >= 3 && b[i] >= 1 && b[i] <= 100 && b[i + 1] == 0x00 && (b[i + 2] == 0 || b[i + 2] == 1))
                {
                    int pct = b[i];
                    bool chg = b[i + 2] == 1;
                    return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Rival 无线鼠标");
                }
                return null;
            }

            if (b.Length - i < 2 || b[i] != 0xD2) return null;
            int flags = b[i + 1];
            int level = flags & 0x7F;
            if (level == 0) return Result(null, false, false, true, "SteelSeries HID", "鼠标休眠");
            int percent = level <= 21 ? (level - 1) * 5 : level;
            if (percent > 100) return null;
            bool charging = (flags & 0x80) != 0;
            return Result(percent, charging && percent < 100, percent >= 100, false, "SteelSeries HID", "Aerox 无线鼠标");
        }
    }
}
