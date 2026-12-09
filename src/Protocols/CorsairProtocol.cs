using System;
using System.Collections.Generic;
using System.Linq;

namespace DeskVolt
{
    internal enum CorsairFamily
    {
        BragiHeadset = 1,
        BragiHeadsetHeartbeat = 2,
        BragiRouted = 3,
        VoidLegacy = 4,
        SabreV3 = 5,
        NxpKeyboard = 6
    }

    internal sealed class CorsairDeviceInfo
    {
        public readonly KnownModel Model;
        public readonly CorsairFamily Family;
        public readonly byte[] Routes;
        public readonly bool SupportsCharge;
        public readonly bool NeedsSession;

        public CorsairDeviceInfo(string name, DeviceKind kind, bool wireless, CorsairFamily family, byte[] routes, bool supportsCharge, bool needsSession)
        {
            Model = new KnownModel(name, kind, wireless);
            Family = family;
            Routes = routes;
            SupportsCharge = supportsCharge;
            NeedsSession = needsSession;
        }
    }

    /// <summary>
    /// Single-source model & protocol catalog for Corsair wireless peripherals (VID 0x1B1C).
    /// </summary>
    public static class CorsairCatalog
    {
        private static readonly byte[] Route08 = new byte[] { 0x08 };
        private static readonly byte[] Route09 = new byte[] { 0x09 };
        private static readonly byte[] Route08Then09 = new byte[] { 0x08, 0x09 };
        private static readonly byte[] Route09Then08 = new byte[] { 0x09, 0x08 };
        private static readonly byte[] RouteEndpoint0 = new byte[] { 0x00 };
        private static readonly byte[] RouteEndpoint1 = new byte[] { 0x01 };
        private static readonly byte[] NoRoutes = new byte[0];

        private static readonly Dictionary<ushort, CorsairDeviceInfo> Map = Build();

        private static Dictionary<ushort, CorsairDeviceInfo> Build()
        {
            var m = new Dictionary<ushort, CorsairDeviceInfo>();

            // Bragi headsets (bare 64-byte 02 <route> 02 <prop> over FF42:0001)
            Add(m, 0x0A69, "Corsair HS80 RGB Wireless", DeviceKind.Headset, false, CorsairFamily.BragiHeadset, Route08, false, false);
            Add(m, 0x0A6B, "Corsair HS80 RGB Wireless", DeviceKind.Headset, true, CorsairFamily.BragiHeadset, Route09, false, false);
            Add(m, 0x0A40, "Corsair Virtuoso RGB Wireless SE", DeviceKind.Headset, true, CorsairFamily.BragiHeadset, Route09, true, true);
            Add(m, 0x0A3E, "Corsair Virtuoso RGB Wireless SE", DeviceKind.Headset, true, CorsairFamily.BragiHeadset, Route09Then08, true, false);
            Add(m, 0x0A3D, "Corsair Virtuoso RGB Wireless SE", DeviceKind.Headset, false, CorsairFamily.BragiHeadset, Route08Then09, true, false);
            Add(m, 0x0A64, "Corsair Virtuoso RGB Wireless XT", DeviceKind.Headset, true, CorsairFamily.BragiHeadset, Route09Then08, true, false);
            Add(m, 0x0A62, "Corsair Virtuoso RGB Wireless XT", DeviceKind.Headset, false, CorsairFamily.BragiHeadset, Route08Then09, true, false);

            // Slipstream headsets needing minimal non-popping heartbeat before battery read
            Add(m, 0x0A97, "Corsair HS80 Max Wireless", DeviceKind.Headset, true, CorsairFamily.BragiHeadsetHeartbeat, Route09, false, true);
            Add(m, 0x2A08, "Corsair Void v2 Wireless", DeviceKind.Headset, true, CorsairFamily.BragiHeadsetHeartbeat, Route09, false, true);
            Add(m, 0x2A02, "Corsair Virtuoso Max Wireless", DeviceKind.Headset, true, CorsairFamily.BragiHeadsetHeartbeat, Route09, false, true);

            // Bragi / Slipstream routed mice & keyboard (00 <route> 02 <prop> over FF42:0001)
            Add(m, 0x1B7F, "Corsair Dark Core RGB Pro SE", DeviceKind.Mouse, true, CorsairFamily.BragiRouted, Route09, false, false);
            Add(m, 0x1BDC, "Corsair M75 Wireless", DeviceKind.Mouse, true, CorsairFamily.BragiRouted, Route09, false, false);
            Add(m, 0x1BA6, "Corsair M65 RGB Ultra Wireless", DeviceKind.Mouse, true, CorsairFamily.BragiRouted, Route09, true, false);
            Add(m, 0x1BB5, "Corsair M65 RGB Ultra Wireless", DeviceKind.Mouse, false, CorsairFamily.BragiRouted, Route08, true, false);
            Add(m, 0x2B07, "Corsair K65 PLUS Wireless", DeviceKind.Keyboard, true, CorsairFamily.BragiRouted, Route09, false, false);

            // Older Void headset (FFC5:0001 C9 64 -> 64 00 <level|mic> B1 <status>)
            Add(m, 0x0A55, "Corsair Void Elite Wireless", DeviceKind.Headset, true, CorsairFamily.VoidLegacy, NoRoutes, true, false);

            // Slipstream V2 mouse (FF42:0001 512B/64B endpoint 1/0)
            Add(m, 0x2B42, "Corsair SABRE v3 PRO Ultralight", DeviceKind.Mouse, true, CorsairFamily.SabreV3, RouteEndpoint1, true, false);
            Add(m, 0x2B43, "Corsair SABRE v3 PRO Ultralight", DeviceKind.Mouse, false, CorsairFamily.SabreV3, RouteEndpoint0, true, false);

            // Older NXP wireless keyboard (FFC2:0003/0004 0E 50)
            Add(m, 0x1B50, "Corsair K63 Wireless", DeviceKind.Keyboard, true, CorsairFamily.NxpKeyboard, NoRoutes, true, false);

            return m;
        }

        private static void Add(Dictionary<ushort, CorsairDeviceInfo> map, ushort pid, string name, DeviceKind kind, bool wireless,
            CorsairFamily family, byte[] routes, bool supportsCharge, bool needsSession)
        {
            map[pid] = new CorsairDeviceInfo(name, kind, wireless, family, routes, supportsCharge, needsSession);
        }

        internal static CorsairDeviceInfo Find(ushort pid)
        {
            CorsairDeviceInfo info;
            return Map.TryGetValue(pid, out info) ? info : null;
        }

        public static KnownModel FindModel(ushort pid)
        {
            CorsairDeviceInfo info = Find(pid);
            return info != null ? info.Model : null;
        }

        public static int Count { get { return Map.Count; } }
    }

    /// <summary>
    /// Corsair wireless headsets (HS80 / Virtuoso / Void), Slipstream mice (Dark Core / M65 / M75 / SABRE v3),
    /// and wireless keyboards (K65 PLUS / K63).
    /// Strictly targets command collections (FF42:0001, FFC5:0001, FFC2:0003/0004) and never switches headsets
    /// into software mode.
    /// </summary>
    public sealed class CorsairProtocol : HidProtocol
    {
        public const ushort VendorId = 0x1B1C;
        private const byte PropBattery = 0x0F;
        private const byte PropCharge = 0x10;
        private const byte PropHeartbeat = 0x12;
        private const byte PropFirmware = 0x13;
        private static readonly byte[] NxpLevelTable = new byte[] { 0, 15, 30, 50, 100 };

        public override string Name { get { return "Corsair Slipstream"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return false;
            CorsairDeviceInfo info = CorsairCatalog.Find(group.Pid);
            if (info == null) return false;

            switch (info.Family)
            {
                case CorsairFamily.VoidLegacy:
                    return group.Interfaces.Any(i => i.UsagePage == 0xFFC5 && i.Usage == 0x0001);
                case CorsairFamily.NxpKeyboard:
                    return group.Interfaces.Any(i => i.UsagePage == 0xFFC2 && i.Usage == 0x0003);
                case CorsairFamily.SabreV3:
                    return group.Interfaces.Any(i => i.UsagePage == 0xFF42 && i.Usage == 0x0001 && i.OutputLength >= 64);
                default:
                    return group.Interfaces.Any(i => i.UsagePage == 0xFF42 && i.Usage == 0x0001 && i.OutputLength >= 64);
            }
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId) return null;
            CorsairDeviceInfo info = CorsairCatalog.Find(group.Pid);
            if (info == null) return null;

            switch (info.Family)
            {
                case CorsairFamily.VoidLegacy:
                    return ProbeVoidLegacy(group);
                case CorsairFamily.SabreV3:
                    return ProbeSabreV3(group, info);
                case CorsairFamily.NxpKeyboard:
                    return ProbeNxpKeyboard(group);
                default:
                    return ProbeBragi(group, info);
            }
        }

        private ProbeResult ProbeBragi(DeviceGroup group, CorsairDeviceInfo info)
        {
            bool isRouted = info.Family == CorsairFamily.BragiRouted;
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFF42 && i.Usage == 0x0001 && i.OutputLength >= 64)
                .OrderBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .ToList();

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    DrainInput(handle, Math.Max(65, iface.InputLength), 4);

                    if (info.NeedsSession)
                    {
                        RunLightweightHeartbeat(handle, iface, isRouted);
                    }

                    foreach (byte route in info.Routes)
                    {
                        ushort? level = QueryBragiProperty(handle, iface, isRouted, route, PropBattery);
                        if (!level.HasValue || level.Value == 0 || level.Value > 1000) continue;

                        // Confirm routed Slipstream reads twice to guard against concurrent iCUE/SignalRGB replies.
                        if (isRouted)
                        {
                            ushort? confirm = QueryBragiProperty(handle, iface, true, route, PropBattery);
                            if (confirm.HasValue && confirm.Value != level.Value) continue;
                        }

                        bool charging = false;
                        bool full = false;
                        if (info.SupportsCharge)
                        {
                            ushort? state = QueryBragiProperty(handle, iface, isRouted, route, PropCharge);
                            if (state.HasValue)
                            {
                                charging = state.Value == 1;
                                full = state.Value == 3;
                            }
                        }

                        int percent = ClampPercent((int)Math.Round(level.Value / 10.0));
                        string note = info.Model.Kind == DeviceKind.Headset
                            ? "Corsair 2.4G 耳机"
                            : (info.Model.Kind == DeviceKind.Keyboard ? "Corsair Slipstream 键盘" : "Corsair Slipstream 鼠标");
                        return Result(percent, charging && percent < 100, full || percent >= 100, false, Name, note);
                    }
                }
            }

            if (candidates.Count > 0 && info.Model.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
            return null;
        }

        private static void RunLightweightHeartbeat(HidHandle handle, HidInterfaceInfo iface, bool isRouted)
        {
            // Minimal non-popping firmware + heartbeat queries to wake sleeping headsets.
            WriteBragi(handle, iface, isRouted, 0x08, PropFirmware);
            WriteBragi(handle, iface, isRouted, 0x08, PropHeartbeat);
            DrainInput(handle, Math.Max(65, iface.InputLength), 4);
            WriteBragi(handle, iface, isRouted, 0x09, PropHeartbeat);
            handle.Read(Math.Max(65, iface.InputLength), 350);
            DrainInput(handle, Math.Max(65, iface.InputLength), 4);
        }

        private static bool WriteBragi(HidHandle handle, HidInterfaceInfo iface, bool isRouted, byte route, byte property)
        {
            byte[] framed65;
            byte[] bare64;
            if (isRouted)
            {
                framed65 = BuildRequest(65, true, route, property);
                bare64 = new byte[64];
                Buffer.BlockCopy(framed65, 1, bare64, 0, 64);
            }
            else
            {
                bare64 = BuildRequest(64, false, route, property);
                framed65 = new byte[65];
                Buffer.BlockCopy(bare64, 0, framed65, 1, 64);
            }

            bool preferFramed = iface.OutputLength == 65 || (isRouted && iface.OutputLength != 64);
            byte[] first = preferFramed ? framed65 : bare64;
            byte[] second = preferFramed ? bare64 : framed65;
            if (handle.Write(first, 400) || handle.SetOutputReport(first)) return true;
            return handle.Write(second, 400) || handle.SetOutputReport(second);
        }

        private static ushort? QueryBragiProperty(HidHandle handle, HidInterfaceInfo iface, bool isRouted, byte route, byte property)
        {
            if (!WriteBragi(handle, iface, isRouted, route, property)) return null;
            int readLen = Math.Max(65, iface.InputLength);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                byte[] reply = handle.Read(readLen, 250);
                if (reply == null) continue;
                ushort? val = ParseReply(reply, isRouted, route);
                if (val.HasValue) return val;
            }
            return null;
        }

        private ProbeResult ProbeVoidLegacy(DeviceGroup group)
        {
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFFC5 && i.Usage == 0x0001)
                .OrderBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .ToList();

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    byte[] req = BuildVoidRequest(iface.OutputLength);
                    if (!handle.Write(req, 400) && !handle.SetOutputReport(req))
                    {
                        byte[] shortReq = new byte[] { 0xC9, 0x64 };
                        if (!handle.Write(shortReq, 400) && !handle.SetOutputReport(shortReq)) continue;
                    }
                    int readLen = Math.Max(64, iface.InputLength);
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        byte[] reply = handle.Read(readLen, 300);
                        ProbeResult parsed = ParseVoidReply(reply);
                        if (parsed != null) return parsed;
                    }
                }
            }

            if (candidates.Count > 0)
                return Result(null, false, false, true, Name, "接收器在线，耳机未开机");
            return null;
        }

        private ProbeResult ProbeSabreV3(DeviceGroup group, CorsairDeviceInfo info)
        {
            byte endpoint = info.Routes.Length > 0 ? info.Routes[0] : (byte)0x01;
            int defaultSize = info.Model.Wireless ? 513 : 65;
            var candidates = group.Interfaces
                .Where(i => i.UsagePage == 0xFF42 && i.Usage == 0x0001 && i.OutputLength >= 64)
                .OrderBy(i => i.InterfaceNumber >= 0 ? i.InterfaceNumber : 99)
                .ToList();

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    int writeLen = iface.OutputLength >= 64 ? iface.OutputLength : defaultSize;
                    int readLen = Math.Max(writeLen, iface.InputLength);
                    DrainInput(handle, readLen, 4);

                    byte[] batReq = BuildSabreV3Request(writeLen, endpoint, PropBattery);
                    if (!handle.Write(batReq, 400) && !handle.SetOutputReport(batReq)) continue;
                    int? percent = null;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        byte[] reply = handle.Read(readLen, 250);
                        if (reply == null) break;
                        percent = ParseSabreV3Battery(reply, endpoint);
                        if (percent.HasValue) break;
                    }
                    if (!percent.HasValue) continue;

                    bool charging = false;
                    bool full = percent.Value >= 100;
                    byte[] chgReq = BuildSabreV3Request(writeLen, endpoint, PropCharge);
                    if (handle.Write(chgReq, 400) || handle.SetOutputReport(chgReq))
                    {
                        for (int attempt = 0; attempt < 4; attempt++)
                        {
                            byte[] reply = handle.Read(readLen, 200);
                            if (reply == null) break;
                            int? state = ParseSabreV3ChargeState(reply, endpoint);
                            if (state.HasValue)
                            {
                                charging = state.Value == 1;
                                full = state.Value == 3 || (!charging && percent.Value >= 100);
                                break;
                            }
                        }
                    }

                    return Result(percent.Value, charging && percent.Value < 100, full, false, Name,
                        info.Model.Wireless ? "Corsair Slipstream V2 鼠标" : "Corsair USB 有线");
                }
            }

            if (candidates.Count > 0 && info.Model.Wireless)
                return Result(null, false, false, true, Name, "接收器在线，鼠标休眠或未唤醒");
            return null;
        }

        private ProbeResult ProbeNxpKeyboard(DeviceGroup group)
        {
            HidInterfaceInfo listenIface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFFC2 && i.Usage == 0x0003);
            if (listenIface == null) return null;

            string error;
            using (HidHandle listenHandle = HidHandle.Open(listenIface.Path, true, out error))
            {
                if (listenHandle == null) return null;
                int readLen = Math.Max(64, listenIface.InputLength);

                // Check queued status frames first (e.g. from iCUE).
                for (int i = 0; i < 3; i++)
                {
                    byte[] queued = listenHandle.Read(readLen, 40);
                    if (queued == null) break;
                    ProbeResult heard = ParseNxpReply(queued);
                    if (heard != null) return heard;
                }

                var askTargets = new List<HidInterfaceInfo>();
                HidInterfaceInfo ask04 = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFFC2 && i.Usage == 0x0004);
                if (ask04 != null) askTargets.Add(ask04);
                askTargets.Add(listenIface);

                bool written = false;
                foreach (HidInterfaceInfo target in askTargets)
                {
                    byte[] req = BuildNxpRequest(target.OutputLength);
                    if (target.Path == listenIface.Path)
                    {
                        if (listenHandle.Write(req, 400) || listenHandle.SetOutputReport(req))
                        {
                            written = true;
                            break;
                        }
                    }
                    else
                    {
                        string wErr;
                        using (HidHandle wHandle = HidHandle.Open(target.Path, true, out wErr))
                        {
                            if (wHandle != null && (wHandle.Write(req, 400) || wHandle.SetOutputReport(req)))
                            {
                                written = true;
                                break;
                            }
                        }
                    }
                }
                if (!written) return null;

                for (int attempt = 0; attempt < 8; attempt++)
                {
                    byte[] reply = listenHandle.Read(readLen, 180);
                    if (reply == null) continue;
                    ProbeResult parsed = ParseNxpReply(reply);
                    if (parsed != null) return parsed;
                }
            }

            return Result(null, false, false, true, Name, "接收器在线，键盘休眠或未唤醒");
        }

        private static void DrainInput(HidHandle handle, int length, int maxFrames)
        {
            for (int i = 0; i < maxFrames; i++)
            {
                byte[] stale = handle.Read(length, 25);
                if (stale == null || stale.Length == 0) break;
            }
        }

        internal static byte[] BuildRequest(int size, bool isRouted, byte route, byte property)
        {
            if (isRouted)
            {
                int len = Math.Max(65, size);
                var data = new byte[len];
                data[0] = 0x00;
                data[1] = route;
                data[2] = 0x02;
                data[3] = property;
                return data;
            }
            else
            {
                int len = Math.Max(64, size);
                var data = new byte[len];
                data[0] = 0x02;
                data[1] = route;
                data[2] = 0x02;
                data[3] = property;
                return data;
            }
        }

        internal static ushort? ParseReply(byte[] b, bool isRouted, byte route)
        {
            if (b == null || b.Length < 5) return null;
            byte source = (byte)(route - 8);

            if (isRouted)
            {
                // Shape 1: leading 0x00 report ID -> 00 <source> 02 00 <lo> <hi>
                if (b.Length >= 6 && b[0] == 0x00 && b[1] == source && b[2] == 0x02 && b[3] == 0x00)
                    return (ushort)(b[4] | (b[5] << 8));
                // Shape 2: unprefixed -> <source> 02 00 <lo> <hi>
                if (b[0] == source && b[1] == 0x02 && b[2] == 0x00)
                    return (ushort)(b[3] | (b[4] << 8));
                return null;
            }

            // Headset bare frame: optional 0x00 report ID + 01 <source> 02 00 <lo> <hi>
            int offset = (b[0] == 0x00 && b.Length >= 7) ? 1 : 0;
            if (b.Length - offset < 6) return null;
            if (b[offset] != 0x01 || b[offset + 1] != source || b[offset + 2] != 0x02 || b[offset + 3] != 0x00)
                return null;
            return (ushort)(b[offset + 4] | (b[offset + 5] << 8));
        }

        internal static byte[] BuildVoidRequest(int outputLength)
        {
            int len = outputLength >= 2 ? outputLength : 65;
            var data = new byte[len];
            data[0] = 0xC9;
            data[1] = 0x64;
            return data;
        }

        internal static ProbeResult ParseVoidReply(byte[] b)
        {
            if (b == null || b.Length < 5) return null;
            if (b[0] != 0x64 || b[3] != 0xB1) return null;
            byte status = b[4];
            if (status == 0) return Result(null, false, false, true, "Corsair Void", "耳机未开机或休眠");
            int percent = b[2] & 0x7F;
            if (percent > 100) return null;
            bool charging = status == 4 || status == 5;
            return Result(percent, charging && percent < 100, percent >= 100, false, "Corsair Void", "Corsair Void 2.4G");
        }

        internal static byte[] BuildSabreV3Request(int size, byte endpoint, byte property)
        {
            int len = size >= 64 ? size : 65;
            var frame = new byte[len];
            int offset = (len == 64 || len == 512) ? 0 : 1;
            frame[offset + 0] = endpoint;
            frame[offset + 1] = 0x01;
            frame[offset + 2] = 0x01;
            frame[offset + 3] = 0x02;
            frame[offset + 4] = property;
            return frame;
        }

        private static bool MatchSabreV3Reply(byte[] b, byte endpoint, out int payloadOffset)
        {
            payloadOffset = -1;
            if (b == null || b.Length < 6) return false;
            for (int start = 0; start <= 1; start++)
            {
                if (start == 1 && b[0] != 0x00) break;
                if (b.Length < start + 6) break;
                if (b[start] == endpoint && b[start + 3] == 0x02 && b[start + 4] == 0x00)
                {
                    payloadOffset = start + 5;
                    return true;
                }
            }
            return false;
        }

        internal static int? ParseSabreV3Battery(byte[] b, byte endpoint)
        {
            int offset;
            if (!MatchSabreV3Reply(b, endpoint, out offset) || b.Length < offset + 2) return null;
            int raw = b[offset] | (b[offset + 1] << 8);
            if (raw < 10 || raw > 1000) return null;
            return ClampPercent((int)Math.Round(raw / 10.0));
        }

        internal static int? ParseSabreV3ChargeState(byte[] b, byte endpoint)
        {
            int offset;
            if (!MatchSabreV3Reply(b, endpoint, out offset) || b.Length < offset + 1) return null;
            byte state = b[offset];
            if (state == 1 || state == 2 || state == 3) return state;
            return null;
        }

        internal static byte[] BuildNxpRequest(int outputLength)
        {
            int len = outputLength >= 2 ? outputLength : 64;
            var data = new byte[len];
            data[0] = 0x0E;
            data[1] = 0x50;
            return data;
        }

        internal static ProbeResult ParseNxpReply(byte[] b)
        {
            if (b == null || b.Length < 6) return null;
            int offset = (b[0] == 0x00 && b.Length >= 7 && b[1] == 0x0E) ? 1 : 0;
            if (b.Length - offset < 6 || b[offset] != 0x0E || b[offset + 1] != 0x50) return null;
            int level = b[offset + 4];
            int status = b[offset + 5];
            if (level < 1 || level > 4 || status < 1 || status > 3) return null;
            int pct = NxpLevelTable[level];
            bool charging = status == 2;
            bool full = status == 3 || (!charging && pct >= 100);
            return Result(pct, charging && pct < 100, full, false, "Corsair NXP", "Corsair K63 5 档估算");
        }
    }
}
