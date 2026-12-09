using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    /// <summary>
    /// CID/MID model lookup for ATK / VXE / VGN / MADLIONS mice behind shared
    /// 1K/4K/8K receivers (both v1 0xFF02 17-byte and v2 0xFF05 64-byte protocols).
    /// </summary>
    public static class NordicModelCatalog
    {
        private static readonly Dictionary<int, string> V1Map = BuildV1();
        private static readonly Dictionary<int, string> V2Map = BuildV2();

        private static int Key(int cid, int mid) { return ((cid & 0xFF) << 8) | (mid & 0xFF); }

        private static Dictionary<int, string> BuildV1()
        {
            var m = new Dictionary<int, string>();
            m[Key(1, 3)] = "ATK A9 Ultimate";
            m[Key(1, 10)] = "ATK X1 V2";

            // VXE R1 / V3 / X3 family
            m[Key(2, 7)] = "VXE R1 Pro";
            m[Key(2, 8)] = "VXE R1 Pro";
            m[Key(2, 11)] = "VXE R1";
            m[Key(2, 12)] = "VXE R1";
            m[Key(2, 27)] = "VXE R1 Pro Max";
            m[Key(2, 28)] = "VXE R1 Pro Max";
            m[Key(2, 29)] = "VXE R1 SE";
            m[Key(2, 31)] = "VXE R1 SE+";
            m[Key(2, 63)] = "VXE R1S+";
            m[Key(2, 72)] = "VXE V3";
            m[Key(2, 73)] = "VXE V3 Pro";
            m[Key(2, 114)] = "VXE R1 Ultra";
            m[Key(2, 121)] = "VXE X3";
            m[Key(2, 122)] = "VXE X3 Pro";
            m[Key(2, 123)] = "VXE X3 Turbo";
            m[Key(2, 125)] = "VXE R1 Pro";
            m[Key(2, 126)] = "VXE R1 Pro Max";
            m[Key(2, 127)] = "VXE R1";

            // ATK F1 / X1 / Z1 / U2 / A9 / MAD R family
            m[Key(2, 36)] = "ATK F1 Pro";
            m[Key(2, 37)] = "ATK F1 Pro Max";
            m[Key(2, 38)] = "ATK X1 Pro";
            m[Key(2, 39)] = "ATK X1 Pro Max";
            m[Key(2, 40)] = "ATK Z1 Pro";
            m[Key(2, 41)] = "ATK Z1 Pro Max";
            m[Key(2, 42)] = "ATK F1 Ultimate";
            m[Key(2, 43)] = "ATK X1 Ultra";
            m[Key(2, 45)] = "ATK F1 Ultra";
            m[Key(2, 46)] = "ATK X1 Ultimate";
            m[Key(2, 47)] = "ATK MAD R MAJOR";
            m[Key(2, 49)] = "ATK MAD R";
            m[Key(2, 50)] = "ATK F1 Extreme";
            m[Key(2, 53)] = "ATK Z1 Ultra";
            m[Key(2, 54)] = "ATK MAD R +";
            m[Key(2, 55)] = "ATK MAD R MAJOR+";
            m[Key(2, 64)] = "ATK U2 Mini";
            m[Key(2, 65)] = "ATK U2 Ultimate";
            m[Key(2, 66)] = "ATK U2 Ultra";
            m[Key(2, 83)] = "ATK A9 Plus NearLink";
            m[Key(2, 85)] = "ATK A9 Pro Max";
            m[Key(2, 87)] = "ATK A9 Ultra";
            m[Key(2, 99)] = "ATK A9";
            m[Key(2, 100)] = "ATK U2 Pro Max";
            m[Key(2, 133)] = "ATK MAD R";
            return m;
        }

        private static Dictionary<int, string> BuildV2()
        {
            var m = new Dictionary<int, string>();
            m[Key(2, 1)] = "ATK Dragonfly A9 Pro Max 2.0";
            m[Key(2, 8)] = "VXE R1 NK";
            m[Key(2, 9)] = "VXE R1 S NK";
            m[Key(2, 14)] = "ATK Dragonfly A9 Pro Max 2.0";
            m[Key(2, 27)] = "ATK Dragonfly A9 Pro Max 2.0";
            return m;
        }

        public static string ResolveV1(int cid, int mid)
        {
            string name;
            return V1Map.TryGetValue(Key(cid, mid), out name) ? name : null;
        }

        public static string ResolveV2(int cid, int mid)
        {
            string name;
            return V2Map.TryGetValue(Key(cid, mid), out name) ? name : null;
        }
    }

    public sealed class Nordic52Protocol : HidProtocol
    {
        private static readonly ushort[] VendorIds = new ushort[] { 0x373B, 0x3554, 0x260D, 0x33E4, 0x3710 };
        private static readonly object IdentityCacheGate = new object();
        private static readonly Dictionary<string, string> ModelCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> CidMidNoteCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public override string Name { get { return "ATK / VXE 私有协议"; } }
        public override bool Matches(DeviceGroup group) { return VendorIds.Contains(group.Vid) && group.Interfaces.Any(i => i.OutputLength >= 17); }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = FindByUsage(group, 0xFF02, 0x0002) ?? group.Interfaces.Where(i => i.OutputLength >= 17).OrderByDescending(i => i.UsagePage >= 0xFF00).FirstOrDefault();
            if (iface == null) return null;
            byte[] request = Pad(BuildRequest(), Math.Max(17, iface.OutputLength));
            string error;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
            {
                if (handle == null) return null;
                ProbeResult result = QueryBattery(
                    alternate => alternate ? (handle.SetOutputReport(request) || handle.Write(request, 500)) : (handle.Write(request, 500) || handle.SetOutputReport(request)),
                    timeout => handle.Read(Math.Max(17, iface.InputLength), timeout),
                    () => Thread.Sleep(60));
                if (result != null)
                {
                    ApplyIdentity(group, iface, handle, result);
                    return result;
                }

                var buffer = new byte[Math.Max(17, iface.InputLength)];
                buffer[0] = 0x08;
                if (handle.GetInputReport(buffer))
                {
                    bool wired;
                    int? voltageMv;
                    int? percent = ParseBattery(buffer, out wired, out voltageMv);
                    if (percent.HasValue)
                    {
                        ProbeResult fallback = BatteryResult(percent.Value, wired, voltageMv);
                        ApplyIdentity(group, iface, handle, fallback);
                        return fallback;
                    }
                }
                return null;
            }
        }

        internal static string GetCachedModel(DeviceGroup group)
        {
            if (group == null) return null;
            string cacheKey = group.Key ?? (group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4"));
            lock (IdentityCacheGate)
            {
                string cached;
                return (ModelCache.TryGetValue(cacheKey, out cached) && !string.IsNullOrEmpty(cached)) ? cached : null;
            }
        }

        private static void ApplyIdentity(DeviceGroup group, HidInterfaceInfo iface, HidHandle handle, ProbeResult result)
        {
            if (group == null || result == null) return;
            string cacheKey = group.Key ?? (group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4"));

            string cachedModel;
            string cachedNote;
            lock (IdentityCacheGate)
            {
                if (ModelCache.TryGetValue(cacheKey, out cachedModel))
                {
                    if (!string.IsNullOrEmpty(cachedModel)) result.ModelName = cachedModel;
                    if (CidMidNoteCache.TryGetValue(cacheKey, out cachedNote) && !string.IsNullOrEmpty(cachedNote))
                        result.Note = string.IsNullOrEmpty(result.Note) ? cachedNote : result.Note + " · " + cachedNote;
                    return;
                }
            }

            // Only query CID/MID once while the mouse is already awake; zero extra polling load afterwards.
            int cid, mid;
            if (!TryQueryIdentity(handle, iface, out cid, out mid)) return;

            string resolved = NordicModelCatalog.ResolveV1(cid, mid);
            string idNote = string.Format(CultureInfo.InvariantCulture, "CID/MID {0},{1}", cid, mid);
            if (!string.IsNullOrEmpty(resolved))
            {
                result.ModelName = resolved;
                Log.Info(string.Format(CultureInfo.InvariantCulture,
                    "ATK/VXE v1 identity {0:X4}:{1:X4} -> {2} ({3})", group.Vid, group.Pid, resolved, idNote));
            }
            else
            {
                Log.Info(string.Format(CultureInfo.InvariantCulture,
                    "ATK/VXE v1 unmapped identity {0:X4}:{1:X4} -> {2}", group.Vid, group.Pid, idNote));
            }
            result.Note = string.IsNullOrEmpty(result.Note) ? idNote : result.Note + " · " + idNote;

            lock (IdentityCacheGate)
            {
                ModelCache[cacheKey] = resolved ?? "";
                CidMidNoteCache[cacheKey] = idNote;
            }
        }

        private static bool TryQueryIdentity(HidHandle handle, HidInterfaceInfo iface, out int cid, out int mid)
        {
            cid = 0; mid = 0;
            byte[] req = Pad(BuildIdentityRequest(), Math.Max(17, iface.OutputLength));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool sent = attempt == 0
                    ? (handle.Write(req, 400) || handle.SetOutputReport(req))
                    : (handle.SetOutputReport(req) || handle.Write(req, 400));
                if (!sent) continue;
                var watch = Stopwatch.StartNew();
                int invalid = 0;
                while (watch.ElapsedMilliseconds < 220 && invalid < 16)
                {
                    byte[] response = handle.Read(Math.Max(17, iface.InputLength), Math.Max(1, 220 - (int)watch.ElapsedMilliseconds));
                    if (response == null) break;
                    if (ParseIdentity(response, out cid, out mid)) return true;
                    invalid++;
                }
            }
            return false;
        }

        internal static ProbeResult QueryBattery(Func<bool, bool> send, Func<int, byte[]> read, Action retryPause)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt != 0) retryPause();
                if (!send(attempt != 0)) continue;
                var watch = Stopwatch.StartNew();
                int invalid = 0;
                while (watch.ElapsedMilliseconds < 250 && invalid < 32)
                {
                    byte[] response = read(Math.Max(1, 250 - (int)watch.ElapsedMilliseconds));
                    if (response == null) break;
                    bool wired;
                    int? voltageMv;
                    int? percent = ParseBattery(response, out wired, out voltageMv);
                    if (percent.HasValue) return BatteryResult(percent.Value, wired, voltageMv);
                    invalid++;
                }
            }
            return null;
        }

        private static ProbeResult BatteryResult(int percent, bool wired, int? voltageMv)
        {
            ProbeResult r = Result(percent, wired && percent < 100, wired && percent >= 100, false, "ATK / VXE 私有协议", wired ? "有线连接" : "2.4G 接收器");
            r.VoltageMv = voltageMv;
            return r;
        }

        public static byte[] BuildRequest()
        {
            var report = new byte[17];
            report[0] = 0x08; report[1] = 0x04; report[16] = 0x49;
            return report;
        }

        public static byte[] BuildIdentityRequest()
        {
            var report = new byte[17];
            report[0] = 0x08; report[1] = 0x10; report[16] = 0x3D;
            return report;
        }

        public static int? ParseBattery(byte[] response, out bool wired)
        {
            int? voltageMv;
            return ParseBattery(response, out wired, out voltageMv);
        }

        public static int? ParseBattery(byte[] response, out bool wired, out int? voltageMv)
        {
            wired = false;
            voltageMv = null;
            if (response == null || response.Length < 8 || response[0] != 0x08 || response[1] != 0x04) return null;
            int percent = response[6];
            if (percent < 0 || percent > 100) return null;
            wired = response[7] != 0;
            if (response.Length >= 10)
            {
                int mv = (response[8] << 8) | response[9];
                if (mv >= 2500 && mv <= 4600) voltageMv = mv;
            }
            return percent;
        }

        public static bool ParseIdentity(byte[] response, out int cid, out int mid)
        {
            cid = 0; mid = 0;
            if (response == null || response.Length < 8) return false;
            if (response[0] != 0x08 || response[1] != 0x10 || response[2] != 0x00) return false;
            if (response[5] < 2) return false;
            if (response.Length >= 17)
            {
                int sum = 0;
                for (int i = 0; i < 17; i++) sum += response[i];
                if ((sum & 0xFF) != 0x55) return false;
            }
            int c = response[6];
            int m = response[7];
            if (c == 0 && m == 0) return false;
            cid = c; mid = m;
            return true;
        }
    }

    public sealed class Nordic54Protocol : HidProtocol
    {
        private static readonly object IdentityCacheGate = new object();
        private static readonly Dictionary<string, string> ModelCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> CidMidNoteCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public override string Name { get { return "ATK Nordic 54"; } }
        public override bool Matches(DeviceGroup group)
        {
            return (group.Vid == 0x373B || group.Vid == 0x3554 || group.Vid == 0x260D || group.Vid == 0x33E4) && group.Interfaces.Any(i => i.OutputLength >= 64);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo iface = FindByUsage(group, 0xFF05, 0x0001) ?? group.Interfaces.Where(i => i.OutputLength >= 64).OrderByDescending(i => i.UsagePage >= 0xFF00).FirstOrDefault();
            if (iface == null) return null;
            foreach (byte link in new byte[] { 0x01, 0x00 })
            {
                byte[] request = BuildRequest(link);
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null || (!handle.Write(request, 500) && !handle.SetOutputReport(request))) continue;
                    byte[] response = ReadMatchingV2(handle, 0x07, 600);
                    bool answered;
                    int? voltageMv;
                    int? percent = ParseBattery(response, out answered, out voltageMv);
                    if (!percent.HasValue) continue;
                    if (!answered)
                    {
                        ProbeResult asleep = Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
                        asleep.ModelName = GetCachedModel(group);
                        return asleep;
                    }
                    bool wired = link == 0x00;
                    ProbeResult res = Result(percent, wired && percent.Value < 100, wired && percent.Value >= 100, false, Name, wired ? "有线连接" : "2.4G 接收器");
                    res.VoltageMv = voltageMv;
                    ApplyV2Identity(group, handle, link, res);
                    return res;
                }
            }
            return null;
        }

        private static byte[] ReadMatchingV2(HidHandle handle, byte expectedCmd, int timeoutMs)
        {
            var watch = Stopwatch.StartNew();
            int skipped = 0;
            while (watch.ElapsedMilliseconds < timeoutMs && skipped < 16)
            {
                byte[] resp = handle.Read(64, Math.Max(1, timeoutMs - (int)watch.ElapsedMilliseconds));
                if (resp == null) break;
                if (resp.Length >= 7 && resp[1] == 0x72 && resp[2] != 0x73 && resp[5] == expectedCmd)
                    return resp;
                skipped++;
            }
            return null;
        }

        internal static string GetCachedModel(DeviceGroup group)
        {
            if (group == null) return null;
            string cacheKey = "v2:" + (group.Key ?? (group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4")));
            lock (IdentityCacheGate)
            {
                string cached;
                return (ModelCache.TryGetValue(cacheKey, out cached) && !string.IsNullOrEmpty(cached)) ? cached : null;
            }
        }

        private static void ApplyV2Identity(DeviceGroup group, HidHandle handle, byte link, ProbeResult result)
        {
            if (group == null || result == null) return;
            string cacheKey = "v2:" + (group.Key ?? (group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4")));

            string cachedModel;
            string cachedNote;
            lock (IdentityCacheGate)
            {
                if (ModelCache.TryGetValue(cacheKey, out cachedModel))
                {
                    if (!string.IsNullOrEmpty(cachedModel)) result.ModelName = cachedModel;
                    if (CidMidNoteCache.TryGetValue(cacheKey, out cachedNote) && !string.IsNullOrEmpty(cachedNote))
                        result.Note = string.IsNullOrEmpty(result.Note) ? cachedNote : result.Note + " · " + cachedNote;
                    return;
                }
            }

            byte[] req = BuildIdentityRequest(link);
            if (!handle.Write(req, 400) && !handle.SetOutputReport(req)) return;
            byte[] resp = ReadMatchingV2(handle, 0x4A, 400);
            int cid, mid;
            if (!ParseIdentity(resp, out cid, out mid)) return;

            string resolved = NordicModelCatalog.ResolveV2(cid, mid);
            string idNote = string.Format(CultureInfo.InvariantCulture, "CID/MID {0},{1}", cid, mid);
            if (!string.IsNullOrEmpty(resolved))
            {
                result.ModelName = resolved;
                Log.Info(string.Format(CultureInfo.InvariantCulture,
                    "ATK/VXE v2 identity {0:X4}:{1:X4} -> {2} ({3})", group.Vid, group.Pid, resolved, idNote));
            }
            else
            {
                Log.Info(string.Format(CultureInfo.InvariantCulture,
                    "ATK/VXE v2 unmapped identity {0:X4}:{1:X4} -> {2}", group.Vid, group.Pid, idNote));
            }
            result.Note = string.IsNullOrEmpty(result.Note) ? idNote : result.Note + " · " + idNote;

            lock (IdentityCacheGate)
            {
                ModelCache[cacheKey] = resolved ?? "";
                CidMidNoteCache[cacheKey] = idNote;
            }
        }

        public static byte[] BuildRequest(byte link)
        {
            var report = new byte[64];
            report[0] = 0x08; report[2] = 0x72; report[3] = 0x02; report[5] = link; report[6] = 0x07; report[7] = 0x01;
            report[1] = ComputeV2Checksum(report);
            return report;
        }

        public static byte[] BuildIdentityRequest(byte link)
        {
            var report = new byte[64];
            report[0] = 0x08; report[2] = 0x72; report[3] = 0x08; report[5] = link; report[6] = 0x4A; report[7] = 0x06;
            report[1] = ComputeV2Checksum(report);
            return report;
        }

        private static byte ComputeV2Checksum(byte[] report)
        {
            int sum = 0;
            for (int i = 2; i < report.Length; i++) sum += report[i];
            return (byte)(sum & 0xFF);
        }

        public static int? ParseBattery(byte[] response, out bool answered)
        {
            int? voltageMv;
            return ParseBattery(response, out answered, out voltageMv);
        }

        public static int? ParseBattery(byte[] response, out bool answered, out int? voltageMv)
        {
            answered = false;
            voltageMv = null;
            if (response == null || response.Length < 10 || response[1] != 0x72 || response[5] != 0x07) return null;
            answered = response[2] == 0x00;
            if (!answered) return 0;
            int percent = response[7];
            if (percent < 0 || percent > 100) return null;
            if (response[6] >= 3)
            {
                int mv = response[8] | (response[9] << 8);
                if (mv >= 2500 && mv <= 4600) voltageMv = mv;
            }
            return percent;
        }

        public static bool ParseIdentity(byte[] response, out int cid, out int mid)
        {
            cid = 0; mid = 0;
            if (response == null || response.Length < 10) return false;
            if (response[1] != 0x72 || response[2] != 0x00 || response[5] != 0x4A) return false;
            if (response[6] < 3) return false;
            int c = response[8];
            int m = response[9];
            if (c == 0 && m == 0) return false;
            cid = c; mid = m;
            return true;
        }
    }

    public sealed class AtkProtocol : HidProtocol
    {
        private static readonly ushort[] VendorIds = new ushort[] { 0x373B, 0x3554, 0x260D, 0x33E4, 0x3710 };
        private static readonly Nordic52Protocol Nordic52 = new Nordic52Protocol();
        private static readonly Nordic54Protocol Nordic54 = new Nordic54Protocol();
        private static int nearlinkSeq;

        public override string Name { get { return "ATK / VXE 2.4G"; } }
        public override bool Matches(DeviceGroup group)
        {
            if (group.Known != null && group.Known.Kind == DeviceKind.Headset && !group.Known.Wireless) return false;
            return VendorIds.Contains(group.Vid) && group.Interfaces.Any(i => i.OutputLength >= 17);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            if (IsNearlinkTarget(group))
            {
                return ProbeNearlink(group);
            }
            if (group.FirstWithUsage(0xFF02, 0x0002) != null)
            {
                ProbeResult seventeenFirst = Nordic52.Probe(group);
                if (seventeenFirst != null) return seventeenFirst;
                return UnavailableResult(group);
            }
            if (group.Interfaces.Any(i => i.OutputLength >= 64))
            {
                ProbeResult sixtyFour = Nordic54.Probe(group);
                if (sixtyFour != null && !sixtyFour.Asleep) return sixtyFour;
            }
            ProbeResult seventeen = Nordic52.Probe(group);
            if (seventeen != null) return seventeen;

            if ((group.Known != null && group.Known.Wireless) || group.FirstWithUsage(0xFF02, 0x0002) != null)
                return UnavailableResult(group);
            return null;
        }

        internal static bool IsNearlinkTarget(DeviceGroup group)
        {
            if (group == null || group.Vid != 0x373B) return false;
            if (group.Pid == 0x108C)
                return group.Interfaces.Any(i => i.UsagePage == 0xFFB3 && i.Usage == 0x0001 && i.OutputLength == 64);
            if (group.Pid == 0x108B)
                return group.Interfaces.Any(i => i.UsagePage == 0xFFB2 && i.Usage == 0x0001 && i.OutputLength == 64);
            return false;
        }

        private ProbeResult ProbeNearlink(DeviceGroup group)
        {
            bool wireless = group.Pid == 0x108C;
            ushort page = wireless ? (ushort)0xFFB3 : (ushort)0xFFB2;
            byte reportId = wireless ? (byte)0x05 : (byte)0x04;
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == page && i.Usage == 0x0001 && i.OutputLength == 64);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                int readLen = Math.Max(64, iface.InputLength);
                for (int d = 0; d < 4; d++)
                {
                    if (handle.Read(readLen, 25) == null) break;
                }
                ushort seq = NextNearlinkSeq();
                byte[] req = BuildNearlinkRequest(reportId, seq);
                if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    byte[] reply = handle.Read(readLen, 220);
                    if (reply == null) break;
                    bool charging;
                    int? pct = ParseNearlinkPower(reply, reportId, out charging);
                    if (pct.HasValue)
                    {
                        ProbeResult res = Result(pct.Value, charging && pct.Value < 100, pct.Value >= 100, false,
                            "ATK NearLink", wireless ? "2.4G 星闪接收器" : "USB 有线");
                        res.ModelName = "ATK X1 Ultimate";
                        return res;
                    }
                    Thread.Sleep(20);
                }
            }

            if (wireless)
                return Result(null, false, false, true, "ATK NearLink", "接收器在线，鼠标休眠或未唤醒");
            return null;
        }

        private static ushort NextNearlinkSeq()
        {
            int next = Interlocked.Increment(ref nearlinkSeq);
            return (ushort)(((next & 0x7FFFFFFF) % 65535) + 1);
        }

        internal static byte[] BuildNearlinkRequest(byte reportId, ushort seq)
        {
            var frame = new byte[64];
            frame[0] = reportId;
            frame[1] = (byte)(seq & 0xFF);
            frame[2] = (byte)(seq >> 8);
            frame[3] = 0x1A;
            return frame;
        }

        internal static int? ParseNearlinkPower(byte[] r, byte reportId, out bool charging)
        {
            charging = false;
            if (r == null || r.Length < 10 || r[0] != reportId || r[3] != 0x1A) return null;
            int level = r[8];
            if (level > 100) return null;
            charging = r[9] != 0;
            return level;
        }

        internal static ProbeResult UnavailableResult() { return UnavailableResult(null); }

        internal static ProbeResult UnavailableResult(DeviceGroup group)
        {
            ProbeResult result = Result(null, false, false, false, "ATK / VXE 2.4G", "接收器在线，电量查询暂未收到有效回复；无法据此判断设备休眠");
            result.BatteryUnavailable = true;
            if (group != null)
                result.ModelName = Nordic52Protocol.GetCachedModel(group) ?? Nordic54Protocol.GetCachedModel(group);
            return result;
        }
    }

    /// <summary>
    /// ATK / VGN Evision wireless keyboards (ATK V75X, VGN N75 PRO) over 0xFF1C:0x0092
    /// report 0x04 command 0x1A. Strictly gated by VID:PID + exact product string so shared
    /// 320F:5088 keyboards from other brands are never queried.
    /// </summary>
    public sealed class AtkEvisionKeyboardProtocol : HidProtocol
    {
        private static int sequence;

        public override string Name { get { return "ATK / VGN 键盘 2.4G"; } }

        internal static string ResolveProductLabel(DeviceGroup group)
        {
            if (group == null || group.Vid != 0x320F) return null;
            string product = (group.Product ?? "").Trim();
            if (group.Pid == 0x5055)
            {
                if (string.Equals(product, "ATK V75X", StringComparison.OrdinalIgnoreCase))
                    return "ATK V75X";
                return null;
            }
            if (group.Pid == 0x5088)
            {
                if (string.Equals(product, "ATK V75X 2.4G Dongle", StringComparison.OrdinalIgnoreCase))
                    return "ATK V75X";
                if (string.Equals(product, "VGN N75 PRO 2.4G Dongle", StringComparison.OrdinalIgnoreCase))
                    return "VGN N75 PRO";
            }
            return null;
        }

        public override bool Matches(DeviceGroup group)
        {
            if (ResolveProductLabel(group) == null) return false;
            return group.Interfaces.Any(i => i.UsagePage == 0xFF1C && i.Usage == 0x0092 && i.OutputLength >= 32);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            string label = ResolveProductLabel(group);
            if (label == null) return null;
            HidInterfaceInfo iface = group.Interfaces.FirstOrDefault(i =>
                i.UsagePage == 0xFF1C && i.Usage == 0x0092 && i.OutputLength >= 32);
            if (iface == null) return null;

            string err;
            using (HidHandle handle = HidHandle.Open(iface.Path, true, out err))
            {
                if (handle == null) return null;
                ushort seq = NextSeq();
                byte[] req = BuildRequest(iface.OutputLength, seq);
                if (!handle.Write(req, 500) && !handle.SetOutputReport(req)) return null;
                int readLen = Math.Max(64, iface.InputLength);
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 900)
                {
                    byte[] reply = handle.Read(readLen, 120);
                    if (reply == null) continue;
                    bool charging;
                    int? pct = ParseReply(reply, seq, out charging);
                    if (pct.HasValue)
                    {
                        ProbeResult res = Result(pct.Value, charging && pct.Value < 100, pct.Value >= 100, false,
                            Name, group.Pid == 0x5055 ? "USB 有线键盘" : "2.4G 键盘");
                        res.ModelName = label;
                        return res;
                    }
                }
            }
            if (group.Pid != 0x5055)
                return Result(null, false, false, true, Name, "接收器在线，键盘休眠或未唤醒");
            return null;
        }

        private static ushort NextSeq()
        {
            int next = Interlocked.Increment(ref sequence);
            return (ushort)(((next & 0x7FFFFFFF) % 65535) + 1);
        }

        internal static byte[] BuildRequest(int outputLength, ushort seq)
        {
            int len = Math.Max(32, outputLength);
            var req = new byte[len];
            req[0] = 0x04;
            req[1] = (byte)(seq & 0xFF);
            req[2] = (byte)(seq >> 8);
            req[3] = 0x1A;
            return req;
        }

        internal static int? ParseReply(byte[] r, ushort seq, out bool charging)
        {
            charging = false;
            if (r == null || r.Length < 10) return null;
            if (r[0] != 0x04 || r[1] != (byte)(seq & 0xFF) || r[2] != (byte)(seq >> 8) || r[3] != 0x1A)
                return null;
            if (r[5] != 0 || r[6] != 0) return null;
            int level = r[8];
            byte state = r[9];
            if (level > 100 || state > 2) return null;
            charging = state == 1 || state == 2;
            return level;
        }
    }
}
