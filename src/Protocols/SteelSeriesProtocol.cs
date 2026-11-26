using System;
using System.Linq;

namespace DeskVolt
{
    /// <summary>
    /// SteelSeries 2.4G wireless headsets (Arctis 7, 7+, Nova 7, Nova Pro) and
    /// wireless mice (Aerox 3/5/9, Rival 3 Wireless).
    /// </summary>
    public sealed class SteelSeriesProtocol : HidProtocol
    {
        private static readonly ushort[] ArctisPids = new ushort[] { 0x1260, 0x12AD };
        private static readonly ushort[] PlusPids = new ushort[] { 0x220E, 0x2212, 0x2216, 0x2236 };
        private static readonly ushort[] ProPids = new ushort[] { 0x12E0, 0x12E5 };
        private static readonly ushort[] NovaCoarsePids = new ushort[] { 0x2202, 0x2206, 0x220A, 0x223A, 0x227A, 0x22A4 };
        private static readonly ushort[] NovaFinePids = new ushort[] { 0x22A1, 0x227E, 0x2258, 0x229E, 0x22AD, 0x22A9, 0x22A5, 0x22A7 };
        private static readonly ushort[] MousePids = new ushort[] { 0x1838, 0x1878, 0x1852, 0x185C, 0x1860, 0x1858, 0x1874, 0x1830 };

        public override string Name { get { return "SteelSeries HID"; } }

        public override bool Matches(DeviceGroup group)
        {
            return group.Vid == 0x1038 && group.Interfaces.Any(i => i.UsagePage >= 0xFF00);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (MousePids.Contains(group.Pid))
            {
                return ProbeMouse(group);
            }
            if (ArctisPids.Contains(group.Pid) || PlusPids.Contains(group.Pid) ||
                ProPids.Contains(group.Pid) || NovaCoarsePids.Contains(group.Pid) || NovaFinePids.Contains(group.Pid))
            {
                return ProbeHeadset(group);
            }
            return null;
        }

        private ProbeResult ProbeMouse(DeviceGroup group)
        {
            bool isRival = group.Pid == 0x1830;
            var candidates = group.Interfaces.Where(i => i.UsagePage == 0xFFC0 && i.OutputLength >= 2 && i.InputLength >= 4).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = BuildMouseRequest(isRival, Math.Max(65, iface.OutputLength));
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    if (!handle.Write(request, 400) && !handle.SetOutputReport(request)) continue;
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        byte[] reply = handle.Read(Math.Max(64, iface.InputLength), 220);
                        ProbeResult parsed = ParseMouse(reply, isRival);
                        if (parsed != null) return parsed;
                    }
                }
            }
            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，鼠标未唤醒");
            return null;
        }

        private ProbeResult ProbeHeadset(DeviceGroup group)
        {
            var candidates = group.Interfaces.Where(i => IsHeadsetInterface(group.Pid, i)).ToList();
            foreach (HidInterfaceInfo iface in candidates)
            {
                byte[] request = BuildHeadsetRequest(group.Pid, Math.Max(32, iface.OutputLength));
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    if (!handle.Write(request, 400) && !handle.SetOutputReport(request)) continue;
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        byte[] reply = handle.Read(Math.Max(32, iface.InputLength), 240);
                        ProbeResult parsed = ParseHeadset(reply, group.Pid);
                        if (parsed != null) return parsed;
                    }
                }
            }
            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private static bool IsHeadsetInterface(ushort pid, HidInterfaceInfo i)
        {
            if (i.OutputLength < 2 || i.OutputLength > 65 || i.InputLength < 5) return false;
            if (ArctisPids.Contains(pid)) return i.UsagePage == 0xFF43 && i.Usage == 0x0202;
            if (ProPids.Contains(pid)) return (i.UsagePage == 0xFFC0 || i.UsagePage == 0xFF00) && i.Usage == 0x0001;
            return i.UsagePage == 0xFFC0 && i.Usage == 0x0001;
        }

        internal static byte[] BuildHeadsetRequest(ushort pid, int size)
        {
            var report = new byte[Math.Max(4, size)];
            if (ArctisPids.Contains(pid)) { report[0] = 0x06; report[1] = 0x18; }
            else if (ProPids.Contains(pid)) { report[0] = 0x06; report[1] = 0xB0; }
            else { report[0] = 0x00; report[1] = 0xB0; }
            return report;
        }

        internal static ProbeResult ParseHeadset(byte[] b, ushort pid)
        {
            if (b == null || b.Length < 4) return null;
            int offset = b[0] == 0 ? 1 : 0;
            if (b.Length - offset < 4) return null;

            if (ArctisPids.Contains(pid))
            {
                if (b[0] != 0x06 || b[1] != 0x18 || b[3] > 2) return null;
                if (b[3] == 0) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                int pct = ClampPercent(b[2]);
                bool chg = b[3] == 2;
                return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis 2.4G");
            }
            if (PlusPids.Contains(pid))
            {
                if (b[offset] != 0xB0 || b[offset + 3] > 1) return null;
                if (b[offset + 1] == 1) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
                int raw = b[offset + 2];
                if (raw > 4) return null;
                int pct = ClampPercent((int)Math.Round(raw * 100.0 / 4.0));
                bool chg = b[offset + 3] == 1;
                return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Arctis 7+ 4 格估算");
            }
            if (ProPids.Contains(pid))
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

            // Nova family
            if (b[offset] != 0xB0 || b[offset + 1] != 0x03) return null;
            int status = b[offset + 3];
            if (status != 0 && status != 1 && status != 2 && status != 3 && status != 8) return null;
            if (status == 0) return Result(null, false, false, true, "SteelSeries HID", "耳机未开机或休眠");
            bool charging = status == 1 || status == 2;
            if (NovaCoarsePids.Contains(pid))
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
            int i = b[0] == 0 ? 1 : 0;
            if (b.Length - i < 2 || b[i] != (isRival ? 0xAA : 0xD2)) return null;
            if (isRival)
            {
                if (b.Length - i < 4 || b[i + 3] > 1) return null;
                int pct = ClampPercent(b[i + 1]);
                bool chg = b[i + 3] == 1;
                return Result(pct, chg && pct < 100, pct >= 100, false, "SteelSeries HID", "Rival 无线鼠标");
            }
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
