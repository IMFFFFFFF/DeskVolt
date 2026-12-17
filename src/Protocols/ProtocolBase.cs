using System;
using System.Collections.Generic;
using System.Linq;

namespace DeskVolt
{
    public sealed class DeviceGroup
    {
        public string Key;
        public string Name;
        public string Vendor;
        public string Product;
        public List<HidInterfaceInfo> Interfaces = new List<HidInterfaceInfo>();
        public KnownModel Known;
        public DeviceKind Kind;
        public bool Bluetooth;

        public ushort Vid { get { return Interfaces.Count > 0 ? Interfaces[0].Vid : (ushort)0; } }
        public ushort Pid { get { return Interfaces.Count > 0 ? Interfaces[0].Pid : (ushort)0; } }

        public HidInterfaceInfo FirstWithUsage(ushort usagePage, ushort usage)
        {
            return Interfaces.FirstOrDefault(i => i.UsagePage == usagePage && i.Usage == usage);
        }
    }

    public abstract class HidProtocol
    {
        public abstract string Name { get; }
        public abstract bool Matches(DeviceGroup group);
        public abstract ProbeResult Probe(DeviceGroup group);

        protected static HidInterfaceInfo FindByUsage(DeviceGroup group, ushort page, ushort usage)
        {
            return group.Interfaces.FirstOrDefault(i => i.UsagePage == page && i.Usage == usage);
        }

        protected static ProbeResult Result(int? percent, bool charging, bool full, bool asleep, string protocol, string note)
        {
            var r = new ProbeResult();
            r.Percent = percent;
            r.Charging = charging;
            r.Full = full;
            r.Asleep = asleep;
            r.Protocol = protocol;
            r.Note = note;
            return r;
        }

        protected static int ClampPercent(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        protected static byte[] Pad(byte[] data, int length)
        {
            if (data.Length == length) return data;
            var result = new byte[length];
            Buffer.BlockCopy(data, 0, result, 0, Math.Min(data.Length, length));
            return result;
        }
    }

    public static class ProtocolRegistry
    {
        private static readonly HidProtocol[] Protocols = new HidProtocol[]
        {
            new AsusProtocol(),
            new RazerProtocol(),
            new RazerHeadsetProtocol(),
            new AtkProtocol(),
            new AtkEvisionKeyboardProtocol(),
            new MchoseKeyboardProtocol(),
            new MchoseHeadsetProtocol(),
            new MchoseProtocol(),
            new Sonix2001KeyboardProtocol(),
            new AulaF87V2cProtocol(),
            new Feature0C20MouseProtocol(),
            new RapooProtocol(),
            new InphicOm6239Protocol(),
            new InphicIn10Protocol(),
            new Hs6209MouseProtocol(),
            new LamzuProtocol(),
            new HyperXProtocol(),
            new LogitechProtocol(),
            new SteelSeriesProtocol(),
            new CorsairProtocol(),
            new GenericHidBatteryProtocol()
        };

        public static ProbeResult Probe(DeviceGroup group)
        {
            foreach (HidProtocol protocol in Protocols)
            {
                try
                {
                    if (!protocol.Matches(group)) continue;
                    ProbeResult result = protocol.Probe(group);
                    if (result != null)
                    {
                        if (string.IsNullOrEmpty(result.ModelName)) result.ModelName = group.Name;
                        return result;
                    }
                }
                catch (Exception ex)
                {
                    Log.Debug(protocol.Name + " probe failed for " + group.Name + ": " + ex.Message);
                }
            }
            return null;
        }
    }
}
