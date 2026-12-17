using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace DeskVolt
{
    public enum DeviceKind
    {
        Mouse,
        Keyboard,
        Headset,
        Controller,
        Speaker,
        Other
    }

    public enum ChargeState
    {
        Unknown,
        Discharging,
        Charging,
        Full
    }

    public sealed class DeviceReading
    {
        public string Id;
        public string Name;
        public string Vendor;
        public DeviceKind Kind;
        public string Transport;
        public string Protocol;
        public int? Percent;
        public bool Charging;
        public bool Full;
        public bool Asleep;
        public bool BatteryUnavailable;
        public int? VoltageMv;
        public string Note;
        public DateTime Updated;
        public ushort Vid;
        public ushort Pid;
        public string Path;
        public bool IsBluetooth;
        public bool IsDemo;
        public bool FromCache;
        public bool Disconnected;

        public bool HasLevel { get { return Percent.HasValue; } }

        public ChargeState State
        {
            get
            {
                if (Disconnected || Asleep || BatteryUnavailable) return ChargeState.Unknown;
                if (Charging) return ChargeState.Charging;
                if (Full) return ChargeState.Full;
                if (Percent.HasValue) return ChargeState.Discharging;
                return ChargeState.Unknown;
            }
        }

        public string KindText { get { return KindNames.Label(Kind); } }
    }

    public sealed class ProbeResult
    {
        public int? Percent;
        public bool Charging;
        public bool Full;
        public bool Asleep;
        public bool BatteryUnavailable;
        public int? VoltageMv;
        public string Protocol;
        public string Note;
        public string ModelName;
        public DeviceKind? Kind;
    }

    public sealed class KnownModel
    {
        public string Name;
        public DeviceKind Kind;
        public bool Wireless;

        public KnownModel(string name, DeviceKind kind, bool wireless)
        {
            Name = name;
            Kind = kind;
            Wireless = wireless;
        }
    }

    public static class KindNames
    {
        public static string Label(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Mouse: return "鼠标";
                case DeviceKind.Keyboard: return "键盘";
                case DeviceKind.Headset: return "耳机";
                case DeviceKind.Controller: return "手柄";
                case DeviceKind.Speaker: return "音箱";
                default: return "设备";
            }
        }

        public static string Glyph(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Mouse: return "\uE962";
                case DeviceKind.Keyboard: return "\uE765";
                case DeviceKind.Headset: return "\uE7F6";
                case DeviceKind.Controller: return "\uE7FC";
                case DeviceKind.Speaker: return "\uE7F6";
                default: return "\uE83F";
            }
        }
    }

    public static class KnownDevices
    {
        private static readonly Dictionary<string, KnownModel> Map = Build();

        private static Dictionary<string, KnownModel> Build()
        {
            var m = new Dictionary<string, KnownModel>(StringComparer.OrdinalIgnoreCase);

            // ATK / VXE / VGN / Dareu / G-Wolves / Pulsar (Nordic & NearLink)
            Add(m, 0x373B, 0x1031, "ATK F1 Ultimate", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x102E, "ATK F1 Ultimate", DeviceKind.Mouse, false);
            Add(m, 0x373B, 0x108C, "ATK X1 Ultimate", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x108B, "ATK X1 Ultimate", DeviceKind.Mouse, false);
            Add(m, 0x373B, 0x11D9, "ATK 无线鼠标", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x1216, "ATK / VXE 无线鼠标", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x11B6, "ATK A9 Ultimate", DeviceKind.Mouse, false);
            Add(m, 0x373B, 0x1155, "ATK Zero", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x124F, "ATK Zero", DeviceKind.Mouse, true);
            Add(m, 0x373B, 0x1154, "ATK Zero", DeviceKind.Mouse, false);
            Add(m, 0x373B, 0x120C, "ATK Horizon", DeviceKind.Headset, false);

            Add(m, 0x3554, 0xF58A, "VXE R1 Pro Max", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xF58C, "VXE R1 Pro Max", DeviceKind.Mouse, false);
            Add(m, 0x3554, 0xF58E, "VXE R1 SE+", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xF58F, "VXE R1 SE+", DeviceKind.Mouse, false);
            Add(m, 0x3554, 0xF503, "VGN F1 Pro", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xF502, "VGN F1 Pro", DeviceKind.Mouse, false);
            Add(m, 0x3554, 0xFB3E, "VGN F2 Pro Max", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xFB3D, "VGN F2 Pro Max", DeviceKind.Mouse, false);
            Add(m, 0x3554, 0xF524, "Zaopin Z2 Mini", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xF526, "Zaopin Z2 Mini", DeviceKind.Mouse, false);
            Add(m, 0x3554, 0xF5F7, "Scyrox V8", DeviceKind.Mouse, true);
            Add(m, 0x3554, 0xF5F6, "Scyrox V8", DeviceKind.Mouse, false);

            Add(m, 0x260D, 0x1175, "Dareu A950 Air", DeviceKind.Mouse, true);
            Add(m, 0x260D, 0x1193, "Dareu A950 Air", DeviceKind.Mouse, false);
            Add(m, 0x260D, 0x1154, "Dareu A950 Wing", DeviceKind.Mouse, true);
            Add(m, 0x260D, 0x1196, "Dareu A950 Wing", DeviceKind.Mouse, false);
            Add(m, 0x33E4, 0x3854, "G-Wolves Lycan", DeviceKind.Mouse, true);
            Add(m, 0x33E4, 0x4719, "G-Wolves Lycan", DeviceKind.Mouse, false);
            Add(m, 0x3710, 0x5406, "Pulsar X2V2 Wireless", DeviceKind.Mouse, true);
            Add(m, 0x3710, 0x3414, "Pulsar Xlite V3 Wireless", DeviceKind.Mouse, true);

            // Lamzu / Attack Shark / MCHOSE / Bloody
            Add(m, 0x373E, 0x001E, "Lamzu Maya X", DeviceKind.Mouse, true);
            Add(m, 0x373E, 0x001C, "Lamzu Maya X", DeviceKind.Mouse, false);
            Add(m, 0x37B0, 0x0010, "Lamzu Inca", DeviceKind.Mouse, true);
            Add(m, 0x37B0, 0x0009, "Lamzu Inca", DeviceKind.Mouse, false);

            Add(m, 0x1D57, 0xFA60, "Attack Shark X3", DeviceKind.Mouse, true);
            Add(m, 0x1D57, 0xFA61, "Attack Shark X3", DeviceKind.Mouse, false);
            Add(m, 0x1D57, 0xFA65, "Inphic IN10", DeviceKind.Mouse, true);
            Add(m, 0x32C2, 0x0027, "Inphic 2.4G 无线鼠标", DeviceKind.Mouse, true);
            Add(m, 0x32C2, 0x0018, "Inphic / HS6209 2.4G 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x32C2, 0x0064, "Inphic / HS6209 2.4G 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x32C2, 0x0066, "Inphic / HS6209 2.4G 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x1EA7, 0x0064, "Inphic M1 / HS6209 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x1EA7, 0x0066, "Inphic / HS6209 2.4G 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x1EA7, 0x0169, "Inphic / HS6209 2.4G 鼠标", DeviceKind.Mouse, true);
            Add(m, 0x145F, 0x0326, "Trust GXT 929 HELOX", DeviceKind.Mouse, true);
            Add(m, 0x2B89, 0x0043, "UGREEN 无线鼠标", DeviceKind.Mouse, true);
            Add(m, 0x5253, 0x1020, "MCHOSE L7 Pro", DeviceKind.Mouse, true);
            Add(m, 0x5253, 0x00B0, "MCHOSE L7 Pro", DeviceKind.Mouse, false);
            Add(m, 0x5253, 0x0031, "MCHOSE M7 Ultra", DeviceKind.Mouse, false);
            Add(m, 0x3837, 0x1001, "MCHOSE K7 Ultra", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x4150, "MCHOSE K7 Ultra", DeviceKind.Mouse, false);
            Add(m, 0x3837, 0x4022, "MCHOSE A7 Ultra", DeviceKind.Mouse, false);
            Add(m, 0x3837, 0x1009, "MCHOSE A7X Ultra", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x100A, "MCHOSE A7 V2 Pro", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x4018, "MCHOSE A7 V2 Pro", DeviceKind.Mouse, false);
            Add(m, 0x3837, 0x100B, "MCHOSE A7 V2 Ultra", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x100C, "MCHOSE A5 Ultra", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x1018, "MCHOSE K7 V2 Ultra+", DeviceKind.Mouse, true);
            Add(m, 0x41E4, 0x1101, "MCHOSE A5 V2 Ultra", DeviceKind.Mouse, true);
            Add(m, 0x41E4, 0x1102, "MCHOSE A5 V2 Ultra", DeviceKind.Mouse, false);
            Add(m, 0x0BDA, 0x4762, "MCHOSE G3 Ultra", DeviceKind.Mouse, true);
            Add(m, 0x2023, 0xF013, "MCHOSE A5 Pro Max", DeviceKind.Mouse, true);
            Add(m, 0x2023, 0xF015, "MCHOSE A5 Pro Max", DeviceKind.Mouse, true);
            Add(m, 0x2023, 0xF019, "MCHOSE A5 Pro Max", DeviceKind.Mouse, false);
            Add(m, 0xA8A5, 0x2255, "MCHOSE G7", DeviceKind.Mouse, true);
            Add(m, 0x3837, 0x6008, "MCHOSE V9 Turbo+", DeviceKind.Headset, true);
            Add(m, 0x3837, 0x600A, "MCHOSE V9 Turbo+", DeviceKind.Headset, true);
            Add(m, 0x3837, 0x6045, "MCHOSE X9", DeviceKind.Headset, true);
            Add(m, 0x291D, 0x385D, "MCHOSE V9 Pro", DeviceKind.Headset, true);
            Add(m, 0x3837, 0x1015, "MCHOSE K87 / G87 V3", DeviceKind.Keyboard, true);
            Add(m, 0x3837, 0x201B, "MCHOSE G87 V2", DeviceKind.Keyboard, true);
            Add(m, 0x3837, 0x3033, "MCHOSE 无线键盘", DeviceKind.Keyboard, true);
            Add(m, 0x41E4, 0x2001, "MCHOSE G87 / K87", DeviceKind.Keyboard, true);
            Add(m, 0x41E4, 0x2004, "MCHOSE G98 Pro", DeviceKind.Keyboard, true);
            Add(m, 0x391D, 0x2A01, "VGN N75 V2", DeviceKind.Keyboard, true);
            Add(m, 0x391D, 0x2A02, "VGN V108", DeviceKind.Keyboard, true);
            Add(m, 0x258A, 0x027B, "VGN V87 V2", DeviceKind.Keyboard, true);
            Add(m, 0x258A, 0x024F, "VGN V98Pro V3", DeviceKind.Keyboard, true);
            Add(m, 0x258A, 0x027F, "VGN V98Pro V3", DeviceKind.Keyboard, true);
            Add(m, 0x0C45, 0xFEFE, "2.4G 无线键盘", DeviceKind.Keyboard, true);
            Add(m, 0x0C45, 0xFEFC, "AULA F87 Pro V2C", DeviceKind.Keyboard, true);
            Add(m, 0x248D, 0x5B5F, "2.4G 无线鼠标", DeviceKind.Mouse, true);
            Add(m, 0x248D, 0x5B5E, "2.4G 无线鼠标", DeviceKind.Mouse, false);
            Add(m, 0x248A, 0x5B2F, "Delux M800 Pro", DeviceKind.Mouse, true);
            Add(m, 0x248A, 0x5B2E, "Delux M800 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1956, 0x3069, "Bloody SG5 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1956, 0x3144, "Bloody SG5 Pro", DeviceKind.Mouse, false);

            // Razer
            Add(m, 0x1532, 0x00A6, "Razer Viper V2 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00A5, "Razer Viper V2 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00C1, "Razer Viper V3 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00C0, "Razer Viper V3 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00B7, "Razer DeathAdder V3 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00B6, "Razer DeathAdder V3 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00BF, "Razer DeathAdder V4 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00BE, "Razer DeathAdder V4 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00AB, "Razer Basilisk V3 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00AA, "Razer Basilisk V3 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00CD, "Razer Basilisk V3 Pro 35K", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00CC, "Razer Basilisk V3 Pro 35K", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x0088, "Razer Basilisk Ultimate", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x0086, "Razer Basilisk Ultimate", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00B0, "Razer Cobra Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00AF, "Razer Cobra Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x0090, "Razer Naga Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x008F, "Razer Naga Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00A8, "Razer Naga V2 Pro", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00A7, "Razer Naga V2 Pro", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x006F, "Razer Lancehead Wireless", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x0070, "Razer Lancehead Wireless", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x00D1, "Razer Pro Click V2", DeviceKind.Mouse, true);
            Add(m, 0x1532, 0x00D0, "Razer Pro Click V2", DeviceKind.Mouse, false);
            Add(m, 0x1532, 0x0555, "Razer BlackShark V2 Pro 2.4", DeviceKind.Headset, true);
            Add(m, 0x1532, 0x0528, "Razer BlackShark V2 Pro (2020)", DeviceKind.Headset, true);

            // ASUS ROG
            Add(m, 0x0B05, 0x193E, "ASUS ROG Falchion", DeviceKind.Keyboard, true);
            Add(m, 0x0B05, 0x1B6A, "ASUS ROG Delta II", DeviceKind.Headset, true);

            return m;
        }

        private static void Add(Dictionary<string, KnownModel> m, int vid, int pid, string name, DeviceKind kind, bool wireless)
        {
            m[Key(vid, pid)] = new KnownModel(name, kind, wireless);
        }

        private static string Key(int vid, int pid)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:X4}:{1:X4}", vid, pid);
        }

        public static KnownModel Find(ushort vid, ushort pid)
        {
            if (vid == RapooProtocol.VendorId) return RapooCatalog.FindModel(pid);
            if (vid == CorsairProtocol.VendorId) return CorsairCatalog.FindModel(pid);
            if (vid == SteelSeriesProtocol.VendorId) return SteelSeriesCatalog.FindModel(pid);
            if (vid == HyperXCatalog.HpVid || vid == HyperXCatalog.KingstonVid) return HyperXCatalog.FindModel(vid, pid);
            KnownModel model;
            if (Map.TryGetValue(Key(vid, pid), out model)) return model;
            return null;
        }
    }

    public static class L10n
    {
        public static string VendorName(ushort vid)
        {
            switch (vid)
            {
                case 0x373B: return "ATK";
                case 0x3554: return "VXE / VGN";
                case 0x260D: return "达尔优";
                case 0x33E4: return "G-Wolves";
                case 0x3710: return "Pulsar";
                case 0x373E: return "兰族 Lamzu";
                case 0x37B0: return "兰族 Lamzu";
                case 0x1532: return "Razer 雷蛇";
                case 0x0B05: return "ASUS ROG";
                case 0x03F0: return "HyperX";
                case 0x0951: return "HyperX";
                case 0x046D: return "Logitech 罗技";
                case 0x1038: return "SteelSeries 赛睿";
                case 0x1B1C: return "Corsair 海盗船";
                case 0x1D57: return "Attack Shark";
                case 0x5253: return "MCHOSE";
                case 0x3837: return "MCHOSE";
                case 0x41E4: return "MCHOSE";
                case 0x1956: return "A4Tech Bloody";
                case 0x045E: return "Microsoft";
                case 0x054C: return "Sony";
                case 0x3434: return "Keychron";
                case 0x362D: return "Wireless Link";
                case 0x0C45: return "SONiX";
                case 0x24AE: return "Rapoo 雷柏";
                case 0x391D: return "VGN";
                case 0x2D99: return "Edifier 漫步者";
                case 0x32C2: return "Inphic 英菲克";
                case 0x1EA7: return "Inphic / HS6209";
                case 0x145F: return "Trust";
                case 0x2B89: return "UGREEN 绿联";
                default: return "外设厂商";
            }
        }

        public static string CleanProduct(string product)
        {
            if (string.IsNullOrEmpty(product)) return "";
            string p = product.Trim();
            if (p.StartsWith("HP, Inc ", StringComparison.OrdinalIgnoreCase)) p = p.Substring(8).Trim();
            if (p.StartsWith("HP ", StringComparison.OrdinalIgnoreCase) && p.IndexOf("HyperX", StringComparison.OrdinalIgnoreCase) > 0)
                p = p.Substring(p.IndexOf("HyperX", StringComparison.OrdinalIgnoreCase)).Trim();
            return p;
        }

        public static bool IsGenericName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string n = name.ToLowerInvariant();
            if (n.StartsWith("wireless mouse") && n.Contains("dongle")) return true;
            string[] generic = new string[]
            {
                "usb receiver", "usb receiver ", "2.4g wireless receiver", "2.4g receiver",
                "wireless receiver", "wireless-receiver", "usb dongle", "receiver", "compx", "usb composite device",
                "hid-compliant mouse", "hid-compliant keyboard", "hid-compliant vendor-defined device",
                "hid-compliant system controller", "hid-compliant consumer control device",
                "usb 输入设备", "usb input device", "usb 复合设备", "无线接收器", "接收器",
                "atk 8k dongle", "atk 4k dongle", "atk 1k dongle", "atk dongle", "atk receiver",
                "8k dongle", "4k dongle", "1k dongle", "dongle",
                "rapoo gaming device", "rapoo 2.4g wireless device"
            };
            foreach (string g in generic)
            {
                if (n == g || n.StartsWith(g + " ") || n.StartsWith(g + "(")) return true;
            }
            return false;
        }

        public static DeviceKind KindFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return DeviceKind.Other;
            string n = name.ToLowerInvariant();
            if (n.Contains("headset") || n.Contains("headphone") || n.Contains("earbud") || n.Contains("earphone")
                || n.Contains("airpods") || n.Contains("buds") || n.Contains("gamebuds")
                || n.Contains("cloud alpha") || n.Contains("cloud iii") || n.Contains("cloud ii") || n.Contains("cloud flight") || n.Contains("cloud core")
                || n.Contains("delta") || n.Contains("cetra") || n.Contains("pelta") || n.Contains("clavis")
                || n.Contains("blackshark") || n.Contains("kraken") || n.Contains("barracuda")
                || n.Contains("arctis") || n.Contains("nova ") || n.Contains("virtuoso") || n.Contains("hs80") || n.Contains("void ")
                || n.Contains("v9 turbo") || n.Contains("v9 pro") || n.Contains("mchose x9"))
                return DeviceKind.Headset;
            if (n.Contains("keyboard") || n.Contains("keychron") || n.Contains("falchion") || n.Contains("azoth") || n.Contains("键盘")
                || n.Contains("k65") || n.Contains("k63") || n.Contains("v700") || n.Contains("a83 air") || n.Contains("v75x") || n.Contains("n75 pro") || n.Contains("f87")
                || n.Contains("g915") || n.Contains("g715") || n.Contains("g515") || n.Contains("g613") || n.Contains("pro x tkl")
                || n.Contains("mx keys") || n.Contains("mx mechanical") || n.Contains("wave keys") || n.Contains("pop keys")
                || n.Contains("ergo k860") || n.Contains("pebble keys"))
                return DeviceKind.Keyboard;
            if (n.Contains("mouse") || n.Contains("鼠标") || n.Contains("mice")
                || n.Contains("aerox") || n.Contains("rival") || n.Contains("viper") || n.Contains("deathadder") || n.Contains("basilisk")
                || n.Contains("pulsefire") || n.Contains("sabre") || n.Contains("m65 ") || n.Contains("dark core"))
                return DeviceKind.Mouse;
            if (n.Contains("gamepad") || n.Contains("controller") || n.Contains("xbox") || n.Contains("dualsense") || n.Contains("手柄"))
                return DeviceKind.Controller;
            if (n.Contains("speaker") || n.Contains("soundbar") || n.Contains("音箱"))
                return DeviceKind.Speaker;
            return DeviceKind.Other;
        }

        private static readonly object CustomNameGate = new object();
        private static Dictionary<string, string> customNameCache;
        internal static bool SuppressCustomNamesForTest;

        private static void EnsureCustomNameCacheLoaded()
        {
            if (customNameCache != null) return;
            var cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RegistryRoot + @"\CustomNames"))
                {
                    if (key != null)
                    {
                        foreach (string valueName in key.GetValueNames())
                        {
                            string value = key.GetValue(valueName) as string;
                            if (!string.IsNullOrEmpty(value))
                            {
                                string trimmed = value.Trim();
                                if (trimmed.Length > 0) cache[valueName] = trimmed;
                            }
                        }
                    }
                }
            }
            catch { }
            customNameCache = cache;
        }

        public static string GetCustomName(ushort vid, ushort pid, string id)
        {
            if (SuppressCustomNamesForTest) return null;
            lock (CustomNameGate)
            {
                EnsureCustomNameCacheLoaded();
                string value;
                if (!string.IsNullOrEmpty(id) && customNameCache.TryGetValue(id, out value) && !string.IsNullOrEmpty(value))
                    return value;
                if (vid != 0)
                {
                    string vidPid = string.Format(CultureInfo.InvariantCulture, "{0:X4}:{1:X4}", vid, pid);
                    if (customNameCache.TryGetValue(vidPid, out value) && !string.IsNullOrEmpty(value))
                        return value;
                }
                return null;
            }
        }

        public static void SetCustomName(ushort vid, ushort pid, string id, string customName)
        {
            string trimmed = (customName ?? "").Trim();
            string vidPid = vid != 0 ? string.Format(CultureInfo.InvariantCulture, "{0:X4}:{1:X4}", vid, pid) : null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.RegistryRoot + @"\CustomNames"))
                {
                    if (key != null)
                    {
                        if (trimmed.Length == 0)
                        {
                            if (!string.IsNullOrEmpty(id)) key.DeleteValue(id, false);
                            if (!string.IsNullOrEmpty(vidPid)) key.DeleteValue(vidPid, false);
                        }
                        else
                        {
                            if (!string.IsNullOrEmpty(id)) key.SetValue(id, trimmed);
                            if (!string.IsNullOrEmpty(vidPid)) key.SetValue(vidPid, trimmed);
                        }
                    }
                }
            }
            catch { }
            lock (CustomNameGate)
            {
                EnsureCustomNameCacheLoaded();
                if (trimmed.Length == 0)
                {
                    if (!string.IsNullOrEmpty(id)) customNameCache.Remove(id);
                    if (!string.IsNullOrEmpty(vidPid)) customNameCache.Remove(vidPid);
                }
                else
                {
                    if (!string.IsNullOrEmpty(id)) customNameCache[id] = trimmed;
                    if (!string.IsNullOrEmpty(vidPid)) customNameCache[vidPid] = trimmed;
                }
            }
        }

        private static string StripReceiverSuffix(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text.Trim();
            string[] suffixes = new string[]
            {
                " 8K Dongle", " 4K Dongle", " 1K Dongle", " Dongle",
                " 2.4G Receiver", " Wireless Receiver", " Receiver"
            };
            foreach (string suffix in suffixes)
            {
                if (s.Length > suffix.Length && s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(0, s.Length - suffix.Length).Trim();
                    break;
                }
            }
            return s;
        }

        public static string DisplayName(ushort vid, ushort pid, string product)
        {
            string custom = GetCustomName(vid, pid, null);
            if (!string.IsNullOrEmpty(custom)) return custom;
            string clean = CleanProduct(product);
            if (!string.IsNullOrEmpty(clean) && !IsGenericName(clean))
            {
                string stripped = StripReceiverSuffix(clean);
                if (!string.IsNullOrEmpty(stripped) && !IsGenericName(stripped) && stripped.Length >= 3)
                    return stripped;
            }
            KnownModel known = KnownDevices.Find(vid, pid);
            if (known != null) return known.Name;
            string vendor = VendorName(vid);
            return vendor + " 无线设备";
        }

        public static bool IsWireless(ushort vid, ushort pid, string product)
        {
            KnownModel known = KnownDevices.Find(vid, pid);
            if (known != null) return known.Wireless;
            string n = (product ?? "").ToLowerInvariant();
            return n.Contains("wireless") || n.Contains("receiver") || n.Contains("dongle")
                || n.Contains("2.4g") || n.Contains(" 2.4") || n.EndsWith("2.4")
                || n.Contains("lightspeed") || n.Contains("bolt") || n.Contains("slipstream");
        }

        public static string Transport(ushort vid, ushort pid, string product, bool bluetooth)
        {
            if (bluetooth) return "蓝牙";
            if (IsWireless(vid, pid, product)) return "2.4G 接收器";
            return "USB 有线";
        }
    }

    public static class TaskbarVisibility
    {
        private static readonly object Gate = new object();
        private static HashSet<string> hiddenCache;

        private static void EnsureLoaded()
        {
            if (hiddenCache != null) return;
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RegistryRoot + @"\TaskbarHidden"))
                {
                    if (key != null)
                    {
                        foreach (string valueName in key.GetValueNames())
                        {
                            object raw = key.GetValue(valueName);
                            int flag = raw is int ? (int)raw : 1;
                            if (!string.IsNullOrEmpty(valueName) && flag != 0)
                                set.Add(valueName.Trim());
                        }
                    }
                }
            }
            catch { }
            hiddenCache = set;
        }

        public static bool IsHidden(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (Gate)
            {
                EnsureLoaded();
                return hiddenCache.Contains(id.Trim());
            }
        }

        public static void SetHidden(string id, bool hidden, bool persist)
        {
            if (string.IsNullOrEmpty(id)) return;
            string keyName = id.Trim();
            if (keyName.Length == 0) return;

            if (persist)
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.RegistryRoot + @"\TaskbarHidden"))
                    {
                        if (key != null)
                        {
                            if (hidden) key.SetValue(keyName, 1, RegistryValueKind.DWord);
                            else key.DeleteValue(keyName, false);
                        }
                    }
                }
                catch { }
            }

            lock (Gate)
            {
                EnsureLoaded();
                if (hidden) hiddenCache.Add(keyName);
                else hiddenCache.Remove(keyName);
            }
        }

        public static bool IsTaskbarCandidate(DeviceReading reading)
        {
            return reading != null && !reading.Disconnected &&
                !(reading.Kind == DeviceKind.Headset && (reading.Asleep || reading.BatteryUnavailable));
        }

        public static bool HasOnlineCandidates(IEnumerable<DeviceReading> readings)
        {
            if (readings == null) return false;
            foreach (DeviceReading r in readings)
            {
                if (IsTaskbarCandidate(r)) return true;
            }
            return false;
        }

        public static List<DeviceReading> Filter(IEnumerable<DeviceReading> readings)
        {
            var list = new List<DeviceReading>();
            if (readings == null) return list;
            foreach (DeviceReading r in readings)
            {
                if (IsTaskbarCandidate(r) && !IsHidden(r.Id))
                    list.Add(r);
            }
            return list;
        }
    }
}
