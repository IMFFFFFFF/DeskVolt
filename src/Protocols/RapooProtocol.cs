using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    internal enum RapooFamily
    {
        Unknown = 0,
        VtReport07 = 1,
        VtReport08 = 2,
        TelinkBB = 3,
        TelinkBBStrict = 4,
        TelinkBC = 5,
        TelinkKeyboardBD = 6
    }

    internal sealed class RapooDeviceInfo
    {
        public readonly KnownModel Model;
        public readonly RapooFamily Family;

        public RapooDeviceInfo(string name, DeviceKind kind, bool wireless, RapooFamily family)
        {
            Model = new KnownModel(name, kind, wireless);
            Family = family;
        }
    }

    /// <summary>
    /// Single-source model & protocol catalog for Rapoo wireless peripherals (VID 0x24AE),
    /// compiled from official Rapoo WebHID device manifests and public MIT protocol notes.
    /// </summary>
    public static class RapooCatalog
    {
        private static readonly Dictionary<ushort, RapooDeviceInfo> Map = Build();

        private static Dictionary<ushort, RapooDeviceInfo> Build()
        {
            var m = new Dictionary<ushort, RapooDeviceInfo>();

            // 1) VT_nrf54L & LM20RT (Report 0x07 over 0xFF00/0x0002, IN 19)
            AddPair(m, 0x4610, 0x1410, "Rapoo VT0", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4620, 0x1420, "Rapoo VT0 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x464A, 0x144A, "Rapoo VT0 MAX MASTER", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A1, 0x14A1, "Rapoo VT0 Air MAX", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x4615, 0x1415, "Rapoo VT1", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4644, 0x1444, "Rapoo VT1 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x466A, 0x146A, "Rapoo VT1S V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0A, 0x1B0A, "Rapoo VT1S MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x4622, 0x1422, "Rapoo VT2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4623, 0x1423, "Rapoo VT2 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4668, 0x1468, "Rapoo VT2 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B09, 0x1B09, "Rapoo VT2 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4675, 0x1475, "Rapoo VT2 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B12, 0x1B12, "Rapoo VT2 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A4, 0x14A4, "Rapoo VT2K MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x465D, 0x145D, "Rapoo VT2S V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B04, 0x1B04, "Rapoo VT2S MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4676, 0x1476, "Rapoo VT2S MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B13, 0x1B13, "Rapoo VT2S Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B20, 0x1B20, "Rapoo VT2 RT V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B21, 0x1B21, "Rapoo VT2 RT MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddSingle(m, 0x1B24, "Rapoo VT2 RT NANO", DeviceKind.Mouse, true, RapooFamily.VtReport07);

            AddPair(m, 0x4612, 0x1412, "Rapoo VT3", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4617, 0x1417, "Rapoo VT3 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4662, 0x1462, "Rapoo VT3 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A5, 0x14A5, "Rapoo VT3 PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B06, 0x1B06, "Rapoo VT3 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x466D, 0x146D, "Rapoo VT3 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0C, 0x1B0C, "Rapoo VT3 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4611, 0x1411, "Rapoo VT3S", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4621, 0x1421, "Rapoo VT3S MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x464B, 0x144B, "Rapoo VT3S MAX MASTER", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A2, 0x14A2, "Rapoo VT3S Air Max", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4664, 0x1464, "Rapoo VT3S V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A6, 0x14A6, "Rapoo VT3S PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B07, 0x1B07, "Rapoo VT3S MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x466E, 0x146E, "Rapoo VT3S MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0D, 0x1B0D, "Rapoo VT3S Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x465B, 0x145B, "Rapoo VT4 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B03, 0x1B03, "Rapoo VT4 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4677, 0x1477, "Rapoo VT4 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B14, 0x1B14, "Rapoo VT4 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x4651, 0x1451, "Rapoo VT6", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4652, 0x1452, "Rapoo VT6 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x4613, 0x1413, "Rapoo VT7", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4616, 0x1416, "Rapoo VT7 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4660, 0x1460, "Rapoo VT7 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A7, 0x14A7, "Rapoo VT7 PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B05, 0x1B05, "Rapoo VT7 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4670, 0x1470, "Rapoo VT7 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0E, 0x1B0E, "Rapoo VT7 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4659, 0x1459, "Rapoo VT7S V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A8, 0x14A8, "Rapoo VT7S PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B02, 0x1B02, "Rapoo VT7S MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4671, 0x1471, "Rapoo VT7S MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0F, 0x1B0F, "Rapoo VT7S Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x466C, 0x146C, "Rapoo VT8 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B0B, 0x1B0B, "Rapoo VT8 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4678, 0x1478, "Rapoo VT8 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B15, 0x1B15, "Rapoo VT8 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddPair(m, 0x4614, 0x1414, "Rapoo VT9", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4618, 0x1418, "Rapoo VT9 MAX", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4666, 0x1466, "Rapoo VT9 V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46A9, 0x14A9, "Rapoo VT9 PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B08, 0x1B08, "Rapoo VT9 MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4673, 0x1473, "Rapoo VT9 MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B10, 0x1B10, "Rapoo VT9 Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4653, 0x1453, "Rapoo VT9S V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x46AA, 0x14AA, "Rapoo VT9S PRO V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B01, 0x1B01, "Rapoo VT9S MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4674, 0x1474, "Rapoo VT9S MAX MASTER V2", DeviceKind.Mouse, RapooFamily.VtReport07);
            AddPair(m, 0x4B11, 0x1B11, "Rapoo VT9S Air MAX V2", DeviceKind.Mouse, RapooFamily.VtReport07);

            AddSingle(m, 0x4631, "Rapoo ESM612PRO", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x464D, "Rapoo ESM612ACE", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4681, "Rapoo ESM612MAX", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4632, "Rapoo ESM622PRO", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4637, "Rapoo ESM622MAX", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4633, "Rapoo ESM652PRO", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4635, "Rapoo ESM672PRO", DeviceKind.Mouse, false, RapooFamily.VtReport07);
            AddSingle(m, 0x4640, "Rapoo ESM672MAX", DeviceKind.Mouse, false, RapooFamily.VtReport07);

            // 2) VT_CH584 (Report 0x08, read-only)
            AddPair(m, 0x4A11, 0x1A11, "Rapoo VT1 SE", DeviceKind.Mouse, RapooFamily.VtReport08);
            AddPair(m, 0x4A00, 0x1A00, "Rapoo VT7 SE", DeviceKind.Mouse, RapooFamily.VtReport08);

            // 3) Telink8273_Mouse & classic VT9 Pro (Report 0xBB 0xB0, read-only)
            AddPair(m, 0x4506, 0x1874, "Rapoo MT550", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddPair(m, 0x4504, 0x1872, "Rapoo MT560", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddPair(m, 0x4507, 0x1876, "Rapoo MT750", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddPair(m, 0x4500, 0x1870, "Rapoo MT760", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddPair(m, 0x4503, 0x1871, "Rapoo MT760 Mini", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddPair(m, 0x4520, 0x186C, "Rapoo MT760 Infinity", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddSingle(m, 0x186A, "Rapoo MT760PRO", DeviceKind.Mouse, true, RapooFamily.TelinkBB);
            AddPair(m, 0x4C00, 0x1C00, "Rapoo MT770L", DeviceKind.Mouse, RapooFamily.TelinkBB);
            AddSingle(m, 0x185A, "Rapoo VT9 Pro", DeviceKind.Mouse, true, RapooFamily.TelinkBBStrict);

            // 4) Telink8373_Mouse (Report 0xBC, read-only)
            AddSingle(m, 0x18DF, "Rapoo M510", DeviceKind.Mouse, true, RapooFamily.TelinkBC);

            // 5) TelinkKeyboard (Report 0xBD 0x01, read-only)
            AddPair(m, 0x4807, 0x1907, "Rapoo V700diy-75", DeviceKind.Keyboard, RapooFamily.TelinkKeyboardBD);
            AddPair(m, 0x4806, 0x1906, "Rapoo V700diy-87", DeviceKind.Keyboard, RapooFamily.TelinkKeyboardBD);
            AddPair(m, 0x4824, 0x1924, "Rapoo V700diy-98", DeviceKind.Keyboard, RapooFamily.TelinkKeyboardBD);
            AddPair(m, 0x4805, 0x1905, "Rapoo V700diy-98", DeviceKind.Keyboard, RapooFamily.TelinkKeyboardBD);
            AddPair(m, 0x4814, 0x1914, "Rapoo A83 Air", DeviceKind.Keyboard, RapooFamily.TelinkKeyboardBD);

            return m;
        }

        private static void AddPair(Dictionary<ushort, RapooDeviceInfo> map, ushort wiredPid, ushort wirelessPid, string name, DeviceKind kind, RapooFamily family)
        {
            map[wiredPid] = new RapooDeviceInfo(name, kind, false, family);
            map[wirelessPid] = new RapooDeviceInfo(name, kind, true, family);
        }

        private static void AddSingle(Dictionary<ushort, RapooDeviceInfo> map, ushort pid, string name, DeviceKind kind, bool wireless, RapooFamily family)
        {
            map[pid] = new RapooDeviceInfo(name, kind, wireless, family);
        }

        internal static RapooDeviceInfo Find(ushort pid)
        {
            RapooDeviceInfo info;
            return Map.TryGetValue(pid, out info) ? info : null;
        }

        public static KnownModel FindModel(ushort pid)
        {
            RapooDeviceInfo info = Find(pid);
            return info != null ? info.Model : null;
        }

        public static int Count { get { return Map.Count; } }
    }

    /// <summary>
    /// Rapoo wireless mouse & keyboard status listener (VID 0x24AE).
    /// Supports 5 verified Rapoo protocol families plus a strict read-only Report 0x07
    /// fallback for future VT Gen-2 PIDs exposing 0xFF00/0x0002 IN 19. Never touches
    /// Feature Report 0x2B (known to drop Rapoo receivers until replug).
    /// </summary>
    public sealed class RapooProtocol : HidProtocol
    {
        public const ushort VendorId = 0x24AE;

        private const ushort VendorUsagePage = 0xFF00;
        private const ushort PrimaryStatusUsage = 0x0002;
        private const ushort SecondaryCommandUsage = 0x000E;
        private const ushort FeatureResponseUsage = 0x000F;
        private const ushort ExcludedFirmwareUsage = 0x0010;
        private const int VtGen2InputLength = 19;
        private const int VtControlReportLength = 33;
        private const byte CommandReportId = 0x06;
        private const byte FeatureResponseReportId = 0x08;
        private const byte ConnWireless = 0xA5;
        private const byte ConnWired = 0xFF;
        private const byte CmdFirmwareVersion = 0xA3;
        private const byte CmdReadEeprom = 0xA4;
        private const byte BankSystem = 0x08;
        private const byte AddrPollingRate = 0x80;

        private static readonly object PathCacheGate = new object();
        private static readonly Dictionary<string, string> ChosenPathCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public override string Name { get { return "Rapoo 雷柏 2.4G"; } }

        public static bool IsVtGen2MousePid(ushort pid)
        {
            RapooDeviceInfo info = RapooCatalog.Find(pid);
            return info != null && info.Family == RapooFamily.VtReport07;
        }

        public static bool IsV700DiyKeyboardPid(ushort pid)
        {
            RapooDeviceInfo info = RapooCatalog.Find(pid);
            return info != null && info.Family == RapooFamily.TelinkKeyboardBD;
        }

        public static bool IsClassicBbPid(ushort pid)
        {
            RapooDeviceInfo info = RapooCatalog.Find(pid);
            return info != null && (info.Family == RapooFamily.TelinkBB || info.Family == RapooFamily.TelinkBBStrict);
        }

        public static bool IsSupportedPid(ushort pid)
        {
            return RapooCatalog.Find(pid) != null;
        }

        internal static bool IsUnknownVtGen2Fallback(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return false;
            if (RapooCatalog.Find(group.Pid) != null) return false;
            return group.Interfaces.Any(i =>
                i.UsagePage == VendorUsagePage &&
                i.Usage == PrimaryStatusUsage &&
                i.InputLength == VtGen2InputLength);
        }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return false;
            RapooDeviceInfo info = RapooCatalog.Find(group.Pid);
            if (info != null)
            {
                return SelectStatusCandidates(group, info.Family).Count > 0;
            }
            return IsUnknownVtGen2Fallback(group);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return null;

            RapooDeviceInfo info = RapooCatalog.Find(group.Pid);
            bool isFallback = info == null;
            if (isFallback && !IsUnknownVtGen2Fallback(group)) return null;

            RapooFamily family = isFallback ? RapooFamily.VtReport07 : info.Family;
            bool isWired = !isFallback && !info.Model.Wireless;
            bool isKeyboard = !isFallback && info.Model.Kind == DeviceKind.Keyboard;

            List<HidInterfaceInfo> candidates = isFallback
                ? group.Interfaces.Where(i =>
                    i.UsagePage == VendorUsagePage &&
                    i.Usage == PrimaryStatusUsage &&
                    i.InputLength == VtGen2InputLength).ToList()
                : SelectStatusCandidates(group, family);
            if (candidates.Count == 0) return null;

            string cacheKey = group.Key ?? (group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4"));
            string chosenPath = GetChosenPath(cacheKey);
            if (!string.IsNullOrEmpty(chosenPath))
            {
                candidates = candidates
                    .OrderByDescending(i => string.Equals(i.Path, chosenPath, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            Func<byte[], ProbeResult> parser = data => ParseForFamily(data, family, isWired);

            // Wake & read-only query handshake is strictly limited to catalogued VT_nrf54L / LM20RT devices.
            HidInterfaceInfo commandIface = (!isFallback && family == RapooFamily.VtReport07)
                ? FindVtCommandInterface(group)
                : null;
            HidInterfaceInfo featureIface = (!isFallback && family == RapooFamily.VtReport07)
                ? FindVtFeatureInterface(group)
                : null;

            int maxCandidates = isFallback ? 1 : Math.Min(2, candidates.Count);
            for (int i = 0; i < maxCandidates; i++)
            {
                HidInterfaceInfo statusIface = candidates[i];
                int readLength = statusIface.InputLength;
                if (readLength < 7) continue;

                string err;
                using (HidHandle handle = HidHandle.OpenReadOnly(statusIface.Path, out err))
                {
                    if (handle == null)
                    {
                        Log.Debug("Rapoo read-only open failed for " + statusIface.VidPid + " " + statusIface.UsageText + ": " + err);
                        continue;
                    }

                    int passiveMs = isFallback
                        ? 1200
                        : ((i == 0) ? (family == RapooFamily.VtReport07 ? 900 : 2400) : 700);
                    ProbeResult hit = ListenWindow(handle, readLength, passiveMs, parser);
                    if (hit != null)
                    {
                        RememberChosenPath(cacheKey, statusIface.Path);
                        return hit;
                    }

                    if (!isFallback && i == 0 && family == RapooFamily.VtReport07)
                    {
                        if (commandIface == null)
                        {
                            Log.Debug("Rapoo VT Gen-2 control endpoint (FF00 OUT>=33) not found for " +
                                group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4"));
                        }
                        else
                        {
                            hit = TryTriggerVtGen2Status(handle, readLength, commandIface, featureIface, isWired, parser);
                            if (hit != null)
                            {
                                RememberChosenPath(cacheKey, statusIface.Path);
                                return hit;
                            }
                        }
                    }
                }
            }

            // Never fabricate an offline wireless device for uncatalogued PIDs.
            if (isFallback) return null;

            ProbeResult unavailable = Result(
                null, false, false, false,
                Name,
                isKeyboard
                    ? "接收器在线，暂未收到状态上报；按键唤醒后刷新"
                    : "接收器在线，暂未收到状态上报；移动鼠标后刷新");
            unavailable.BatteryUnavailable = true;
            return unavailable;
        }

        private ProbeResult ParseForFamily(byte[] data, RapooFamily family, bool isWiredPid)
        {
            bool charging;
            int? percent;
            string note;

            switch (family)
            {
                case RapooFamily.VtReport07:
                    percent = ParseReport07(data, out charging);
                    note = isWiredPid ? "Rapoo VT 二代 · 有线状态上报" : "Rapoo VT 二代 · 2.4G 状态上报";
                    break;
                case RapooFamily.VtReport08:
                    percent = ParseReport08(data, out charging);
                    note = isWiredPid ? "Rapoo VT SE · 有线状态上报" : "Rapoo VT SE · 2.4G 状态上报";
                    break;
                case RapooFamily.TelinkKeyboardBD:
                    percent = ParseReportBD(data, out charging);
                    note = isWiredPid ? "Rapoo 无线键盘 · 有线状态上报" : "Rapoo 无线键盘 · 2.4G 状态上报";
                    break;
                case RapooFamily.TelinkBC:
                    percent = ParseReportBC(data, out charging);
                    note = "Rapoo 2.4G 鼠标状态上报";
                    break;
                case RapooFamily.TelinkBBStrict:
                    percent = ParseReportBB(data, true, out charging);
                    note = "Rapoo 2.4G 被动状态上报";
                    break;
                case RapooFamily.TelinkBB:
                    percent = ParseReportBB(data, false, out charging);
                    note = isWiredPid ? "Rapoo MT 系列 · 有线状态上报" : "Rapoo MT 系列 · 2.4G 状态上报";
                    break;
                default:
                    return null;
            }

            if (!percent.HasValue) return null;
            int pct = percent.Value;
            return Result(pct, charging && pct < 100, charging && pct >= 100, false, Name, note);
        }

        private static List<HidInterfaceInfo> SelectStatusCandidates(DeviceGroup group, RapooFamily family)
        {
            bool strictTwoUsages = family == RapooFamily.TelinkBBStrict;
            return group.Interfaces
                .Where(i => i.UsagePage == VendorUsagePage && i.InputLength >= 7 &&
                            (!strictTwoUsages || i.Usage == PrimaryStatusUsage || i.Usage == SecondaryCommandUsage))
                .OrderBy(i => i.Usage == PrimaryStatusUsage ? 0 : (i.Usage == SecondaryCommandUsage ? 1 : 2))
                .ThenBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .ToList();
        }

        private static ProbeResult ListenWindow(HidHandle handle, int readLength, int windowMs, Func<byte[], ProbeResult> parser)
        {
            var watch = Stopwatch.StartNew();
            int skipped = 0;
            while (watch.ElapsedMilliseconds < windowMs && skipped < 48)
            {
                int remaining = windowMs - (int)watch.ElapsedMilliseconds;
                if (remaining <= 0) break;
                byte[] frame = handle.Read(readLength, Math.Min(250, remaining));
                if (frame == null) continue;
                ProbeResult parsed = parser(frame);
                if (parsed != null) return parsed;
                skipped++;
            }
            return null;
        }

        internal static HidInterfaceInfo FindVtCommandInterface(DeviceGroup group)
        {
            if (group == null) return null;
            return group.Interfaces
                .Where(i => i.UsagePage == VendorUsagePage &&
                            i.OutputLength >= VtControlReportLength &&
                            i.Usage != ExcludedFirmwareUsage)
                .OrderBy(i => i.Usage == SecondaryCommandUsage ? 0 : (i.OutputLength == VtControlReportLength ? 1 : 2))
                .ThenBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .FirstOrDefault();
        }

        internal static HidInterfaceInfo FindVtFeatureInterface(DeviceGroup group)
        {
            if (group == null) return null;
            return group.Interfaces
                .Where(i => i.UsagePage == VendorUsagePage &&
                            i.FeatureLength >= VtControlReportLength &&
                            i.Usage != ExcludedFirmwareUsage)
                .OrderBy(i => i.Usage == FeatureResponseUsage ? 0 : (i.FeatureLength == VtControlReportLength ? 1 : 2))
                .ThenBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .FirstOrDefault();
        }

        private static ProbeResult TryTriggerVtGen2Status(
            HidHandle statusHandle,
            int statusReadLength,
            HidInterfaceInfo commandIface,
            HidInterfaceInfo featureIface,
            bool isWired,
            Func<byte[], ProbeResult> parser)
        {
            string err;
            HidHandle cmdHandle = HidHandle.Open(commandIface.Path, true, out err);
            if (cmdHandle == null)
            {
                cmdHandle = HidHandle.OpenWriteOnly(commandIface.Path, out err);
            }
            if (cmdHandle == null)
            {
                Log.Debug("Rapoo wake channel open failed for " + commandIface.VidPid + " " + commandIface.UsageText + ": " + err);
                return null;
            }

            HidHandle featHandle = OpenFeatureHandle(featureIface);
            try
            {
                // Stage 1: firmware version read (06 <conn> A3 00) + Feature 0x08 drain
                byte[] wake = BuildVtGen2WakeRequest(commandIface.OutputLength, isWired);
                if (cmdHandle.Write(wake, 300) || cmdHandle.SetOutputReport(wake))
                {
                    DrainFeature08(featHandle, featureIface);
                    ProbeResult hit = ListenWindow(statusHandle, statusReadLength, 900, parser);
                    if (hit != null) return hit;
                }

                // Stage 2: read-only polling-rate EEPROM query (06 <conn> A4 01 80 08 00) + Feature 0x08 drain.
                // On VT Gen-2 (incl. V2 / N54H20), completing a read transaction prompts an immediate Report 0x07 push.
                byte[] pollRead = BuildVtGen2ReadPollingRequest(commandIface.OutputLength, isWired);
                if (cmdHandle.Write(pollRead, 300) || cmdHandle.SetOutputReport(pollRead))
                {
                    DrainFeature08(featHandle, featureIface);
                    ProbeResult hit = ListenWindow(statusHandle, statusReadLength, 1200, parser);
                    if (hit != null) return hit;
                }
            }
            finally
            {
                if (featHandle != null) featHandle.Dispose();
                cmdHandle.Dispose();
            }
            return null;
        }

        private static HidHandle OpenFeatureHandle(HidInterfaceInfo featureIface)
        {
            if (featureIface == null) return null;
            string err;
            HidHandle h = HidHandle.Open(featureIface.Path, true, out err);
            if (h != null) return h;
            h = HidHandle.OpenReadOnly(featureIface.Path, out err);
            if (h != null) return h;
            h = HidHandle.Open(featureIface.Path, false, out err);
            if (h == null)
                Log.Debug("Rapoo feature channel open failed for " + featureIface.VidPid + " " + featureIface.UsageText + ": " + err);
            return h;
        }

        private static void DrainFeature08(HidHandle featHandle, HidInterfaceInfo featureIface)
        {
            if (featHandle == null || featureIface == null) return;
            int len = Math.Max(VtControlReportLength, featureIface.FeatureLength);
            var buf = new byte[len];
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Thread.Sleep(attempt == 0 ? 25 : 45);
                Array.Clear(buf, 0, buf.Length);
                buf[0] = FeatureResponseReportId;
                if (!featHandle.GetFeature(buf, 220)) return;
                bool busy = buf[0] == 0x02 || (buf.Length > 1 && buf[0] == FeatureResponseReportId && buf[1] == 0x02);
                if (!busy) return;
            }
        }

        private static string GetChosenPath(string cacheKey)
        {
            lock (PathCacheGate)
            {
                string path;
                return ChosenPathCache.TryGetValue(cacheKey, out path) ? path : null;
            }
        }

        private static void RememberChosenPath(string cacheKey, string path)
        {
            if (string.IsNullOrEmpty(cacheKey) || string.IsNullOrEmpty(path)) return;
            lock (PathCacheGate)
            {
                ChosenPathCache[cacheKey] = path;
            }
        }

        /// <summary>
        /// Builds the 33-byte firmware-version read frame (06 A5/FF A3 ...) written to
        /// 0xFF00/0x000E (or OUT 33) on Rapoo VT Gen-2 mice to prompt a Report 0x07 push.
        /// </summary>
        public static byte[] BuildVtGen2WakeRequest(int outputLength)
        {
            return BuildVtGen2WakeRequest(outputLength, false);
        }

        public static byte[] BuildVtGen2WakeRequest(int outputLength, bool isWired)
        {
            int length = Math.Max(VtControlReportLength, outputLength);
            var report = new byte[length];
            report[0] = CommandReportId;
            report[1] = isWired ? ConnWired : ConnWireless;
            report[2] = CmdFirmwareVersion;
            return report;
        }

        /// <summary>
        /// Builds the 33-byte read-only EEPROM query (06 A5/FF A4 01 80 08 00 ...) that reads
        /// 1 byte from profile-0 polling rate (0x0880), triggering VT Gen-2 status broadcasts
        /// without modifying any device setting.
        /// </summary>
        public static byte[] BuildVtGen2ReadPollingRequest(int outputLength, bool isWired)
        {
            int length = Math.Max(VtControlReportLength, outputLength);
            var report = new byte[length];
            report[0] = CommandReportId;
            report[1] = isWired ? ConnWired : ConnWireless;
            report[2] = CmdReadEeprom;
            report[3] = 0x01;
            report[4] = AddrPollingRate;
            report[5] = BankSystem;
            return report;
        }

        /// <summary>
        /// Parses Rapoo VT Generation 2 input Report 0x07 (19-byte status push on 0xFF00/0x0002):
        /// b[0]=0x07, b[7]=state (0 invalid, 1 discharging, 2 charging), b[8]=percent (1..100).
        /// </summary>
        public static int? ParseReport07(byte[] data, out bool charging)
        {
            return ParseVtStatusReport(data, 0x07, out charging);
        }

        /// <summary>
        /// Parses Rapoo VT CH584 (VT1 SE / VT7 SE) input Report 0x08:
        /// b[0]=0x08, b[7]=state (1 discharging, 2 charging), b[8]=percent (1..100).
        /// </summary>
        public static int? ParseReport08(byte[] data, out bool charging)
        {
            return ParseVtStatusReport(data, 0x08, out charging);
        }

        private static int? ParseVtStatusReport(byte[] data, byte reportId, out bool charging)
        {
            charging = false;
            if (data == null || data.Length < 9 || data[0] != reportId) return null;
            byte state = data[7];
            if (state != 0x01 && state != 0x02 && state != 0x03) return null;
            int percent = data[8];
            if (percent < 1 || percent > 100) return null;
            charging = state == 0x02 || state == 0x03;
            return percent;
        }

        /// <summary>
        /// Parses Rapoo Telink keyboard passive 0xBD 0x01 status push:
        /// b[0]=0xBD, b[1]=0x01, b[7]=state (1 discharging, 2 charging), b[8]=percent (1..100).
        /// </summary>
        public static int? ParseReportBD(byte[] data, out bool charging)
        {
            charging = false;
            if (data == null || data.Length < 9 || data[0] != 0xBD || data[1] != 0x01) return null;
            byte state = data[7];
            if (state != 0x01 && state != 0x02) return null;
            int percent = data[8];
            if (percent < 1 || percent > 100) return null;
            charging = state == 0x02;
            return percent;
        }

        /// <summary>
        /// Parses Rapoo Telink8373 (M510) passive 0xBC status push:
        /// b[0]=0xBC, skip b[1]==0xFF EEPROM ACK, b[5]=state (1 discharging, 2 charging), b[6]=percent (1..100).
        /// </summary>
        public static int? ParseReportBC(byte[] data, out bool charging)
        {
            charging = false;
            if (data == null || data.Length < 9 || data[0] != 0xBC) return null;
            if (data[1] == 0xFF) return null; // EEPROM ACK frame
            byte state = data[5];
            if (state != 0x01 && state != 0x02) return null;
            int percent = data[6];
            if (percent < 1 || percent > 100) return null;
            charging = state == 0x02;
            return percent;
        }

        /// <summary>
        /// Parses Rapoo passive 0xBB 0xB0 status push:
        /// - VT9 Pro (185A, strictVt9Pro=true): b[4]==0x03, zero-only tail padding, b[5] in {1,2}, b[6] in 1..100.
        /// - Telink8273 MT series & MT760PRO (strictVt9Pro=false): b[5]==0x01 (valid flag), b[6] in 1..100.
        /// </summary>
        public static int? ParseReportBB(byte[] data, bool strictVt9Pro, out bool charging)
        {
            charging = false;
            if (data == null || data.Length < 7 || data.Length > 64) return null;
            if (data[0] != 0xBB || data[1] != 0xB0) return null;

            if (strictVt9Pro)
            {
                if (data[4] != 0x03) return null;
                for (int i = 7; i < data.Length; i++)
                {
                    if (data[i] != 0) return null;
                }
                byte state = data[5];
                if (state != 0x01 && state != 0x02) return null;
                int percent = data[6];
                if (percent < 1 || percent > 100) return null;
                charging = state == 0x02;
                return percent;
            }
            else
            {
                if (data[5] != 0x01) return null;
                int percent = data[6];
                if (percent < 1 || percent > 100) return null;
                return percent;
            }
        }
    }
}
