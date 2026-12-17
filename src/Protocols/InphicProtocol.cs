using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace DeskVolt
{
    /// <summary>
    /// OnMicro OM6239 2.4G receiver protocol (VID 0x32C2, PID 0x0027 — Inphic A9 Explorer V2,
    /// INX SE, M1 V2, X9 Pro and sibling OM6239 mice). Uses read-only 16-byte Output / 32-byte
    /// Input reports on 0xFF0F/0x0001 (Report ID 0x0E):
    ///   - 0x0E 0x20: battery percentage (b[8] & 0x7F), charging (b[8] & 0x80), online (b[9] & 0x80).
    ///   - 0x0E 0x2D: 32-bit mouse FWID at b[8..11] for verified model identification.
    /// </summary>
    public sealed class InphicOm6239Protocol : HidProtocol
    {
        public const ushort VendorId = 0x32C2;
        public const ushort ProductId = 0x0027;

        private const ushort VendorUsagePage = 0xFF0F;
        private const ushort VendorUsage = 0x0001;
        private const int ExpectedInputLength = 32;
        private const int ExpectedOutputLength = 16;
        private const byte ReportId = 0x0E;
        private const byte CmdDeviceInfo = 0x20;
        private const byte CmdMouseId = 0x2D;

        public override string Name { get { return "Inphic OM6239 2.4G"; } }

        internal static HidInterfaceInfo FindInterface(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId || group.Pid != ProductId) return null;
            return group.Interfaces
                .Where(i => i.UsagePage == VendorUsagePage &&
                            i.Usage == VendorUsage &&
                            i.InputLength == ExpectedInputLength &&
                            i.OutputLength == ExpectedOutputLength)
                .OrderBy(i => i.InterfaceNumber == 2 ? 0 : 1)
                .FirstOrDefault();
        }

        public override bool Matches(DeviceGroup group)
        {
            return FindInterface(group) != null;
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = FindInterface(group);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null)
                {
                    Log.Debug("Inphic OM6239 open failed for " + iface.VidPid + ": " + err);
                    return null;
                }

                byte[] infoReply = Query(handle, CmdDeviceInfo, 600);
                byte[] idReply = Query(handle, CmdMouseId, 450);

                uint? fwid = ParseMouseFwid(idReply);
                string modelName = fwid.HasValue ? ResolveModelName(fwid.Value) : null;
                string fwidSuffix = fwid.HasValue
                    ? (" · FWID 0x" + fwid.Value.ToString("X8", CultureInfo.InvariantCulture))
                    : "";

                if (infoReply == null)
                {
                    ProbeResult noReply = Result(null, false, false, false, Name, "接收器在线，暂未收到电量回复" + fwidSuffix);
                    noReply.BatteryUnavailable = true;
                    noReply.Kind = DeviceKind.Mouse;
                    if (!string.IsNullOrEmpty(modelName)) noReply.ModelName = modelName;
                    return noReply;
                }

                bool online;
                bool charging;
                int? level = ParseDeviceInfo(infoReply, out online, out charging);
                if (!level.HasValue) return null;

                if (!online && !charging)
                {
                    ProbeResult asleep = Result(null, false, false, true, Name, "OM6239 2.4G · 鼠标休眠或离线" + fwidSuffix);
                    asleep.Kind = DeviceKind.Mouse;
                    if (!string.IsNullOrEmpty(modelName)) asleep.ModelName = modelName;
                    return asleep;
                }

                int pct = level.Value;
                ProbeResult res = Result(pct, charging && pct < 100, pct >= 100, false, Name, "OM6239 2.4G" + fwidSuffix);
                res.Kind = DeviceKind.Mouse;
                if (!string.IsNullOrEmpty(modelName)) res.ModelName = modelName;
                return res;
            }
        }

        private static byte[] Query(HidHandle handle, byte cmd, int timeoutMs)
        {
            byte[] req = BuildRequest(cmd);
            if (!handle.Write(req, 250) && !handle.SetOutputReport(req)) return null;

            var watch = Stopwatch.StartNew();
            int skipped = 0;
            while (watch.ElapsedMilliseconds < timeoutMs && skipped < 24)
            {
                int remaining = timeoutMs - (int)watch.ElapsedMilliseconds;
                if (remaining <= 0) break;
                byte[] reply = handle.Read(ExpectedInputLength, Math.Min(150, remaining));
                if (reply == null) continue;
                if (reply.Length >= 2 && reply[0] == ReportId && reply[1] == cmd) return reply;
                skipped++;
            }
            return null;
        }

        public static byte[] BuildRequest(byte cmd)
        {
            var report = new byte[ExpectedOutputLength];
            report[0] = ReportId;
            report[1] = cmd;
            return report;
        }

        public static int? ParseDeviceInfo(byte[] data, out bool online, out bool charging)
        {
            online = false;
            charging = false;
            if (data == null || data.Length < 10 || data[0] != ReportId || data[1] != CmdDeviceInfo) return null;

            online = (data[9] & 0x80) != 0;
            charging = (data[8] & 0x80) != 0;
            int level = data[8] & 0x7F;
            if (level > 100) return null;
            return level;
        }

        public static uint? ParseMouseFwid(byte[] data)
        {
            if (data == null || data.Length < 12 || data[0] != ReportId || data[1] != CmdMouseId) return null;
            uint high = (uint)(data[8] | (data[9] << 8));
            uint low = (uint)(data[10] | (data[11] << 8));
            uint fwid = (high << 16) | low;
            return fwid != 0 ? (uint?)fwid : null;
        }

        public static string ResolveModelName(uint fwid)
        {
            if (fwid == 0x00710100u) return "Inphic INX SE";
            return null;
        }
    }

    /// <summary>
    /// Inphic IN10 8K 2.4G receiver (VID 0x1D57, PID 0xFA65) pure read-only passive listener.
    /// Listens on IF2 0x000A/0x0000 for 5-byte Report 0x03 broadcasts (~2s cadence). Zero writes.
    /// </summary>
    public sealed class InphicIn10Protocol : HidProtocol
    {
        public const ushort VendorId = 0x1D57;
        public const ushort ProductId = 0xFA65;

        private const ushort TargetUsagePage = 0x000A;
        private const ushort TargetUsage = 0x0000;
        private const int ReportLength = 5;
        private const byte ReportId = 0x03;

        public override string Name { get { return "Inphic IN10 2.4G"; } }

        internal static HidInterfaceInfo FindInterface(DeviceGroup group)
        {
            if (group == null || group.Vid != VendorId || group.Pid != ProductId) return null;
            return group.Interfaces
                .Where(i => (i.InterfaceNumber == 2 || i.InterfaceNumber < 0) &&
                            i.UsagePage == TargetUsagePage &&
                            i.Usage == TargetUsage &&
                            i.InputLength == ReportLength)
                .OrderBy(i => i.InterfaceNumber == 2 ? 0 : 1)
                .FirstOrDefault();
        }

        public override bool Matches(DeviceGroup group)
        {
            return FindInterface(group) != null;
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = FindInterface(group);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.OpenReadOnly(iface.Path, out err))
            {
                if (handle == null)
                {
                    Log.Debug("Inphic IN10 read-only open failed for " + iface.VidPid + ": " + err);
                    return null;
                }

                var watch = Stopwatch.StartNew();
                int skipped = 0;
                const int windowMs = 2800;
                while (watch.ElapsedMilliseconds < windowMs && skipped < 48)
                {
                    int remaining = windowMs - (int)watch.ElapsedMilliseconds;
                    if (remaining <= 0) break;
                    byte[] frame = handle.Read(ReportLength, Math.Min(250, remaining));
                    if (frame == null) continue;

                    bool charging;
                    int? percent = ParseReport(frame, out charging);
                    if (percent.HasValue)
                    {
                        int pct = percent.Value;
                        ProbeResult res = Result(pct, charging && pct < 100, pct >= 100, false, Name, "IN10 2.4G 被动广播");
                        res.Kind = DeviceKind.Mouse;
                        return res;
                    }
                    skipped++;
                }
            }

            ProbeResult unavailable = Result(null, false, false, false, Name, "接收器在线，暂未收到状态广播；移动鼠标后刷新");
            unavailable.BatteryUnavailable = true;
            unavailable.Kind = DeviceKind.Mouse;
            return unavailable;
        }

        public static int? ParseReport(byte[] data, out bool charging)
        {
            charging = false;
            if (data == null || data.Length != ReportLength || data[0] != ReportId) return null;

            byte deviceCode = data[1];
            if (deviceCode != 0x73 && deviceCode != 0x90 && deviceCode != 0x93 &&
                deviceCode != 0x95 && deviceCode != 0x98 && deviceCode != 0x99)
            {
                return null;
            }

            byte subtype = data[2];
            if (subtype != 0x40 && subtype != 0x41) return null;

            byte status = data[3];
            int level = data[4];
            if (level > 100) return null;
            if (status == 0x00 && level == 0) return null; // unready placeholder
            if (status > 0x03) return null;

            charging = status == 0x02 || status == 0x03;
            return level;
        }
    }

    /// <summary>
    /// OnMicro HS6209 2.4G wireless mouse receivers (0xFFB5/0x0001, 8-byte Report 0xB5).
    /// Strictly whitelisted to verified VID:PIDs:
    ///   - 1EA7:0064 / 0066 / 0169 (Inphic M1 & sibling HS6209 mice)
    ///   - 32C2:0018 / 0064 / 0066 (Inphic F1S / Acer PopGo & sibling HS6209 mice)
    ///   - 145F:0326 (Trust GXT 929 HELOX)
    ///   - 2B89:0043 (UGREEN Wireless Mouse)
    /// Sends B5 01 via interrupt Write (falling back to native HidD/IOCTL SetOutputReport),
    /// and checks B5 67 heartbeat / B5 05 register 0x94 link flag for sleep detection.
    /// </summary>
    public sealed class Hs6209MouseProtocol : HidProtocol
    {
        private const ushort VendorUsagePage = 0xFFB5;
        private const ushort VendorUsage = 0x0001;
        private const byte ReportId = 0xB5;
        private const byte CmdStatus = 0x01;
        private const byte CmdRegisters = 0x05;
        private const byte CmdHeartbeat = 0x67;
        private const byte RegLink = 0x94;

        public override string Name { get { return "HS6209 2.4G"; } }

        public static bool IsSupportedVidPid(ushort vid, ushort pid)
        {
            if (vid == 0x1EA7) return pid == 0x0064 || pid == 0x0066 || pid == 0x0169;
            if (vid == 0x32C2) return pid == 0x0018 || pid == 0x0064 || pid == 0x0066;
            if (vid == 0x145F) return pid == 0x0326;
            if (vid == 0x2B89) return pid == 0x0043;
            return false;
        }

        internal static HidInterfaceInfo FindInterface(DeviceGroup group)
        {
            if (group == null || !IsSupportedVidPid(group.Vid, group.Pid)) return null;
            return group.Interfaces
                .Where(i => i.UsagePage == VendorUsagePage && (i.Usage == VendorUsage || i.Usage == 0x0000))
                .OrderBy(i => i.Usage == VendorUsage ? 0 : 1)
                .FirstOrDefault();
        }

        public override bool Matches(DeviceGroup group)
        {
            return FindInterface(group) != null;
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = FindInterface(group);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null)
                {
                    Log.Debug("HS6209 open failed for " + iface.VidPid + ": " + err);
                    return null;
                }

                int readLen = Math.Max(8, iface.InputLength);
                int outLen = Math.Max(8, iface.OutputLength);

                // Drain queued stale frames briefly before issuing fresh status query.
                for (int d = 0; d < 4; d++)
                {
                    if (handle.Read(readLen, 15) == null) break;
                }

                int? link = null;
                byte[] statusReq = BuildRequest(CmdStatus, outLen);

                // Stage 1: interrupt Write (e.g. 32C2:0066 Acer PopGo)
                int? level = ListenWithPoke(handle, readLen, 1100, statusReq, false, ref link);

                // Stage 2: control transfer SetOutputReport (e.g. 1EA7:0064 Inphic M1)
                if (!level.HasValue)
                {
                    level = ListenWithPoke(handle, readLen, 1100, statusReq, true, ref link);
                }

                if (level.HasValue)
                {
                    int pct = level.Value;
                    ProbeResult res = Result(pct, false, pct >= 100, false, Name, "HS6209 2.4G 状态查询");
                    res.Kind = DeviceKind.Mouse;
                    return res;
                }

                // Stage 3: check link register 0x94 via B5 05 if no heartbeat already reported link state.
                if (!link.HasValue)
                {
                    byte[] regReq = BuildRequest(CmdRegisters, outLen);
                    ListenWithPoke(handle, readLen, 650, regReq, false, ref link);
                    if (!link.HasValue) ListenWithPoke(handle, readLen, 650, regReq, true, ref link);
                }

                if (link.HasValue && link.Value == 0)
                {
                    ProbeResult asleep = Result(null, false, false, true, Name, "HS6209 2.4G · 鼠标休眠或已关闭");
                    asleep.Kind = DeviceKind.Mouse;
                    return asleep;
                }
            }

            ProbeResult unavailable = Result(null, false, false, false, Name, "接收器在线，暂未收到电量回复；移动鼠标后刷新");
            unavailable.BatteryUnavailable = true;
            unavailable.Kind = DeviceKind.Mouse;
            return unavailable;
        }

        private static int? ListenWithPoke(HidHandle handle, int readLen, int windowMs, byte[] request, bool useControlTransfer, ref int? link)
        {
            var watch = Stopwatch.StartNew();
            long nextPokeMs = 0;
            int skipped = 0;
            while (watch.ElapsedMilliseconds < windowMs && skipped < 32)
            {
                if (request != null && watch.ElapsedMilliseconds >= nextPokeMs)
                {
                    if (useControlTransfer) handle.SetOutputReport(request);
                    else handle.Write(request, 220);
                    nextPokeMs = watch.ElapsedMilliseconds + 450;
                }

                int remaining = windowMs - (int)watch.ElapsedMilliseconds;
                if (remaining <= 0) break;
                byte[] frame = handle.Read(readLen, Math.Min(110, remaining));
                if (frame == null) continue;

                int? frameLink;
                int? level = ParseFrame(frame, out frameLink);
                if (level.HasValue) return level;
                if (frameLink.HasValue)
                {
                    link = frameLink.Value;
                    if (request != null && request.Length > 1 && request[1] == CmdRegisters) return null;
                }
                skipped++;
            }
            return null;
        }

        public static byte[] BuildRequest(byte cmd, int outputLength)
        {
            var report = new byte[Math.Max(8, outputLength)];
            report[0] = ReportId;
            report[1] = cmd;
            return report;
        }

        public static int? ParseFrame(byte[] data, out int? link)
        {
            link = null;
            if (data == null || data.Length < 4 || data[0] != ReportId) return null;
            if (data[1] == CmdStatus)
            {
                int level = data[3] & 0x7F;
                return (level >= 1 && level <= 100) ? (int?)level : null;
            }
            if (data.Length >= 8 && data[1] == CmdHeartbeat)
            {
                link = data[7];
                return null;
            }
            if (data.Length >= 7 && data[1] == CmdRegisters && data[2] == RegLink)
            {
                link = data[6];
                return null;
            }
            return null;
        }
    }
}
