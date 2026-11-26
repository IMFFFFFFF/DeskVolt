using System;
using System.Linq;

namespace DeskVolt
{
    /// <summary>
    /// Corsair 2.4G wireless headsets (HS80, Virtuoso) and Slipstream mice.
    /// </summary>
    public sealed class CorsairProtocol : HidProtocol
    {
        private static readonly ushort[] HeadsetPids = new ushort[] { 0x0A69, 0x0A6B, 0x0A3D, 0x0A3E, 0x0A40, 0x0A62, 0x0A64 };
        private static readonly ushort[] Route8Pids = new ushort[] { 0x0A69, 0x0A3D, 0x0A62 };
        private static readonly ushort[] MousePids = new ushort[] { 0x1B7F, 0x1BDC };

        public override string Name { get { return "Corsair Slipstream"; } }

        public override bool Matches(DeviceGroup group)
        {
            if (group.Vid != 0x1B1C) return false;
            return (HeadsetPids.Contains(group.Pid) || MousePids.Contains(group.Pid)) &&
                group.Interfaces.Any(i => i.UsagePage == 0xFF42 && i.OutputLength >= 64);
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            bool isMouse = MousePids.Contains(group.Pid);
            int expectedOut = isMouse ? 65 : 64;
            var candidates = group.Interfaces.Where(i => i.UsagePage == 0xFF42 && i.OutputLength >= expectedOut).ToList();
            byte route = Route8Pids.Contains(group.Pid) ? (byte)8 : (byte)9;

            foreach (HidInterfaceInfo iface in candidates)
            {
                string error;
                using (HidHandle handle = HidHandle.Open(iface.Path, true, out error))
                {
                    if (handle == null) continue;
                    ushort? level = QueryProperty(handle, iface, isMouse, route, 0x0F);
                    if (!level.HasValue || level.Value > 1000) continue;
                    if (isMouse)
                    {
                        ushort? confirm = QueryProperty(handle, iface, true, route, 0x0F);
                        if (!confirm.HasValue || confirm.Value != level.Value) continue;
                    }
                    bool charging = false;
                    if (!isMouse && group.Pid != 0x0A69 && group.Pid != 0x0A6B)
                    {
                        ushort? status = QueryProperty(handle, iface, false, route, 0x10);
                        charging = status.HasValue && status.Value == 1;
                    }
                    int percent = ClampPercent((int)Math.Round(level.Value / 10.0));
                    return Result(percent, charging && percent < 100, percent >= 100, false, Name, isMouse ? "Corsair Slipstream 鼠标" : "Corsair 2.4G 耳机");
                }
            }
            if (candidates.Count > 0) return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
            return null;
        }

        private static ushort? QueryProperty(HidHandle handle, HidInterfaceInfo iface, bool isMouse, byte route, byte property)
        {
            byte[] req = BuildRequest(Math.Max(64, iface.OutputLength), isMouse, route, property);
            if (!handle.Write(req, 400) && !handle.SetOutputReport(req)) return null;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                byte[] reply = handle.Read(Math.Max(64, iface.InputLength), 200);
                ushort? val = ParseReply(reply, isMouse, route);
                if (val.HasValue) return val;
            }
            return null;
        }

        internal static byte[] BuildRequest(int size, bool isMouse, byte route, byte property)
        {
            var data = new byte[Math.Max(6, size)];
            if (isMouse) { data[0] = 0x00; data[1] = 0x02; data[2] = route; data[3] = 0x02; data[4] = property; }
            else { data[0] = 0x02; data[1] = route; data[2] = 0x02; data[3] = property; }
            return data;
        }

        internal static ushort? ParseReply(byte[] b, bool isMouse, byte route)
        {
            if (b == null || b.Length < 6) return null;
            int offset = b[0] == 0 ? 1 : 0;
            byte[] header = isMouse ? new byte[] { 0x01, 0x02, 0x00 } : new byte[] { 0x01, (byte)(route - 8), 0x02, 0x00 };
            if (b.Length - offset < header.Length + 2) return null;
            for (int i = 0; i < header.Length; i++)
                if (b[offset + i] != header[i]) return null;
            return (ushort)(b[offset + header.Length] | (b[offset + header.Length + 1] << 8));
        }
    }
}
