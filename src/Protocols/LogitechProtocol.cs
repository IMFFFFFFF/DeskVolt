using System;
using System.Linq;
using System.Threading;

namespace DeskVolt
{
    public sealed class LogitechProtocol : HidProtocol
    {
        private const byte ShortReport = 0x10, LongReport = 0x11, RootFeature = 0x00;
        private const byte Hidpp20Error = 0xFF, Hidpp10Error = 0x8F, ErrOldProtocol = 0x01;
        private const ushort UnifiedBattery = 0x1004, BatteryStatus = 0x1000, BatteryVoltage = 0x1001, DeviceName = 0x0005, DeviceFriendlyName = 0x0007;
        private const int MinBatteryMv = 2500, MaxBatteryMv = 5000;

        // Rotate across high software IDs outside 0x01 / 0x0D (commonly used by G HUB)
        // so broadcast replies on shared Windows HID collections never collide with stale or third-party packets.
        private static readonly byte[] SoftwareIds = new byte[] { 0x0A, 0x0B, 0x0C, 0x0E, 0x0F };
        private static int swIdCounter;

        public override string Name { get { return "Logitech HID++ 2.0"; } }
        public override bool Matches(DeviceGroup group) { return group.Vid == 0x046D && group.Interfaces.Any(i => i.UsagePage == 0xFF00); }

        private static byte NextSoftwareId()
        {
            int idx = Interlocked.Increment(ref swIdCounter) & 0x7FFFFFFF;
            return SoftwareIds[idx % SoftwareIds.Length];
        }

        public override ProbeResult Probe(DeviceGroup group)
        {
            HidInterfaceInfo shortIface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF00 && i.Usage == 0x0001) ?? group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF00);
            HidInterfaceInfo longIface = group.Interfaces.FirstOrDefault(i => i.UsagePage == 0xFF00 && i.Usage == 0x0002) ?? shortIface;
            if (shortIface == null) return null;

            string error;
            using (HidHandle shortHandle = HidHandle.Open(shortIface.Path, true, out error))
            {
                if (shortHandle == null) return null;
                using (HidHandle longHandle = longIface == shortIface ? null : HidHandle.Open(longIface.Path, true, out error))
                {
                    HidHandle longH = longHandle ?? shortHandle;
                    bool isLegacy10;
                    byte dev = ResolveDeviceIndex(shortHandle, longH, out isLegacy10);
                    if (dev == 0) { Thread.Sleep(180); dev = ResolveDeviceIndex(shortHandle, longH, out isLegacy10); }
                    if (dev == 0)
                    {
                        if (L10n.IsWireless(group.Vid, group.Pid, group.Product)) return Result(null, false, false, true, Name, "接收器在线，设备未唤醒");
                        return null;
                    }

                    if (isLegacy10)
                    {
                        return ReadLegacyBattery(shortHandle, longH, dev);
                    }

                    int featureIndex = BatteryFeature(shortHandle, longH, dev, UnifiedBattery);
                    if (featureIndex > 0)
                    {
                        byte err;
                        byte[] response = CallLong(shortHandle, longH, dev, (byte)featureIndex, 0x01, 0, 0, 0, 320, out err);
                        ProbeResult unified = ParseUnifiedBattery(response, dev);
                        if (unified != null) return NamedResult(unified, shortHandle, longH, dev);
                    }

                    featureIndex = BatteryFeature(shortHandle, longH, dev, BatteryStatus);
                    if (featureIndex > 0)
                    {
                        byte err;
                        byte[] response = CallLong(shortHandle, longH, dev, (byte)featureIndex, 0x00, 0, 0, 0, 320, out err);
                        ProbeResult status = ParseBatteryStatus(response, dev);
                        if (status != null) return NamedResult(status, shortHandle, longH, dev);
                    }

                    featureIndex = BatteryFeature(shortHandle, longH, dev, BatteryVoltage);
                    if (featureIndex > 0)
                    {
                        byte err;
                        byte[] response = CallLong(shortHandle, longH, dev, (byte)featureIndex, 0x00, 0, 0, 0, 320, out err);
                        ProbeResult voltage = ParseBatteryVoltage(response, dev);
                        if (voltage != null) return NamedResult(voltage, shortHandle, longH, dev);
                    }

                    // Fall back to HID++ 1.0 battery register only when no HID++ 2.0 battery feature answered.
                    return ReadLegacyBattery(shortHandle, longH, dev);
                }
            }
        }

        public static DeviceKind? MapDeviceType(byte deviceType)
        {
            switch (deviceType)
            {
                case 0:  // keyboard
                case 2:  // numpad
                    return DeviceKind.Keyboard;
                case 3:  // mouse
                case 4:  // touchpad
                case 5:  // trackball
                    return DeviceKind.Mouse;
                case 8:  // headset
                    return DeviceKind.Headset;
                case 10: // steering wheel
                case 11: // joystick
                case 12: // gamepad
                    return DeviceKind.Controller;
                case 14: // speaker
                    return DeviceKind.Speaker;
                default:
                    return null;
            }
        }

        public static ProbeResult ParseUnifiedBattery(byte[] response, byte dev)
        {
            if (response == null || response.Length < 7) return null;
            int rawPercent = response[4];
            if (rawPercent > 100) return null;
            byte levelMask = response[5];
            int chargingStatus = response[6];
            bool fullStatus = chargingStatus == 3;
            bool charging = chargingStatus == 1 || chargingStatus == 2 || chargingStatus == 4;

            int percent;
            bool approximate = false;
            if (rawPercent > 0)
            {
                percent = rawPercent;
            }
            else if (fullStatus)
            {
                percent = 100;
            }
            else if ((levelMask & 0x08) != 0)
            {
                percent = 90; approximate = true;
            }
            else if ((levelMask & 0x04) != 0)
            {
                percent = 50; approximate = true;
            }
            else if ((levelMask & 0x02) != 0)
            {
                percent = 20; approximate = true;
            }
            else if ((levelMask & 0x01) != 0)
            {
                percent = 5; approximate = true;
            }
            else
            {
                return null;
            }

            bool full = fullStatus || percent >= 100;
            string note = "Logitech UnifiedBattery (0x1004) · 设备索引 " + dev + (approximate ? " · 档位估算" : "");
            return Result(percent, charging && !full, full, false, "Logitech HID++ 2.0", note);
        }

        public static ProbeResult ParseBatteryStatus(byte[] response, byte dev)
        {
            if (response == null || response.Length < 7) return null;
            int percent = response[4];
            int chargingStatus = response[6];
            bool fullStatus = chargingStatus == 3;
            if (fullStatus && percent == 0) percent = 100;
            if (percent < 1 || percent > 100) return null;
            bool charging = chargingStatus == 1 || chargingStatus == 2 || chargingStatus == 4;
            bool full = fullStatus || percent >= 100;
            return Result(percent, charging && !full, full, false, "Logitech HID++ 2.0", "Logitech BatteryStatus (0x1000) · 设备索引 " + dev);
        }

        public static ProbeResult ParseBatteryVoltage(byte[] response, byte dev)
        {
            if (response == null || response.Length < 7) return null;
            int millivolts = (response[4] << 8) | response[5];
            if (millivolts < MinBatteryMv || millivolts > MaxBatteryMv) return null;
            int? percent = VoltageToPercent(millivolts);
            if (!percent.HasValue) return null;
            int flags = response[6];
            bool charging = (flags & 0x80) != 0;
            bool chargeComplete = charging && (flags & 0x03) == 0x01;
            int finalPercent = chargeComplete ? 100 : percent.Value;
            bool full = finalPercent >= 100 || chargeComplete;
            ProbeResult res = Result(finalPercent, charging && !full, full, false, "Logitech HID++ 2.0",
                "Logitech BatteryVoltage (0x1001) · 设备索引 " + dev + " · " + millivolts + " mV");
            res.VoltageMv = millivolts;
            return res;
        }

        private static int? VoltageToPercent(int millivolts)
        {
            int[,] curve = new int[,] { { 4186, 100 }, { 4067, 90 }, { 3989, 80 }, { 3922, 70 }, { 3859, 60 }, { 3811, 50 }, { 3778, 40 }, { 3751, 30 }, { 3717, 20 }, { 3671, 10 }, { 3646, 5 }, { 3579, 2 }, { 3500, 0 } };
            if (millivolts >= curve[0, 0]) return curve[0, 1];
            if (millivolts <= curve[curve.GetLength(0) - 1, 0]) return curve[curve.GetLength(0) - 1, 1];
            for (int i = 0; i < curve.GetLength(0) - 1; i++)
            {
                if (millivolts <= curve[i, 0] && millivolts >= curve[i + 1, 0])
                {
                    double value = curve[i + 1, 1] + (curve[i, 1] - curve[i + 1, 1]) * (millivolts - curve[i + 1, 0]) / (double)(curve[i, 0] - curve[i + 1, 0]);
                    return (int)Math.Round(value);
                }
            }
            return null;
        }

        private static byte ResolveDeviceIndex(HidHandle shortH, HidHandle longH, out bool isLegacy10)
        {
            isLegacy10 = false;
            byte legacySlot = 0;
            for (byte dev = 1; dev <= 6; dev++)
            {
                byte err;
                byte[] response = Call(shortH, longH, dev, RootFeature, 0x01, 0, 0, 0xAA, 140, out err);
                if (response != null && response.Length > 6 && response[6] == 0xAA) return dev;
                if (err == ErrOldProtocol && legacySlot == 0) legacySlot = dev;
            }
            byte directErr;
            byte[] direct = Call(shortH, longH, 0xFF, RootFeature, 0x01, 0, 0, 0xAA, 180, out directErr);
            if (direct != null && direct.Length > 6 && direct[6] == 0xAA) return 0xFF;
            if (directErr == ErrOldProtocol && legacySlot == 0) legacySlot = 0xFF;
            if (legacySlot != 0)
            {
                isLegacy10 = true;
                return legacySlot;
            }
            return 0;
        }

        private static ProbeResult NamedResult(ProbeResult result, HidHandle shortH, HidHandle longH, byte dev)
        {
            if (result == null) return null;
            string name;
            DeviceKind? kind;
            ReadDeviceIdentity(shortH, longH, dev, out name, out kind);
            if (!string.IsNullOrEmpty(name)) result.ModelName = name;
            if (kind.HasValue) result.Kind = kind.Value;
            return result;
        }

        private static void ReadDeviceIdentity(HidHandle shortH, HidHandle longH, byte dev, out string name, out DeviceKind? kind)
        {
            name = null;
            kind = null;

            bool answered;
            int nameIndex = FeatureIndex(shortH, longH, dev, DeviceName, out answered);
            if (nameIndex > 0)
            {
                name = ReadNameString(shortH, longH, dev, (byte)nameIndex);
                byte typeErr;
                byte[] typeReply = CallLong(shortH, longH, dev, (byte)nameIndex, 0x02, 0, 0, 0, 260, out typeErr);
                if (typeReply != null && typeReply.Length >= 5)
                {
                    kind = MapDeviceType(typeReply[4]);
                }
            }

            if (string.IsNullOrEmpty(name))
            {
                int friendlyIndex = FeatureIndex(shortH, longH, dev, DeviceFriendlyName, out answered);
                if (friendlyIndex > 0)
                {
                    name = ReadNameString(shortH, longH, dev, (byte)friendlyIndex);
                }
            }
        }

        private static string ReadNameString(HidHandle shortH, HidHandle longH, byte dev, byte featureIndex)
        {
            byte err;
            byte[] lengthReply = CallLong(shortH, longH, dev, featureIndex, 0x00, 0, 0, 0, 260, out err);
            if (lengthReply == null || lengthReply.Length < 5) return null;
            int length = lengthReply[4];
            if (length < 1 || length > 96) return null;
            var name = new System.Text.StringBuilder();
            for (int offset = 0; offset < length; offset += 16)
            {
                byte[] chunk = CallLong(shortH, longH, dev, featureIndex, 0x01, (byte)offset, 0, 0, 260, out err);
                if (chunk == null || chunk.Length < 5) break;
                for (int i = 4; i < chunk.Length; i++)
                {
                    if (chunk[i] == 0) break;
                    name.Append((char)chunk[i]);
                }
            }
            string value = name.ToString().Trim();
            return value.Length > 0 ? value : null;
        }

        private static ProbeResult ReadLegacyBattery(HidHandle shortH, HidHandle longH, byte dev)
        {
            var request = new byte[] { ShortReport, dev, 0x81, 0x0D, 0, 0, 0 };
            if (!shortH.Write(request, 280)) return null;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(450);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = shortH.Read(20, 90);
                byte errCode;
                if (IsErrorReply(response, dev, 0x81, 0x0D, out errCode)) return null;
                if (response != null && IsLegacyBatteryResponse(response, dev)) return NamedResult(LegacyBatteryResult(response, dev), shortH, longH, dev);
                if (longH != shortH)
                {
                    response = longH.Read(20, 90);
                    if (IsErrorReply(response, dev, 0x81, 0x0D, out errCode)) return null;
                    if (response != null && IsLegacyBatteryResponse(response, dev)) return NamedResult(LegacyBatteryResult(response, dev), shortH, longH, dev);
                }
            }
            return null;
        }

        private static bool IsLegacyBatteryResponse(byte[] response, byte dev)
        {
            return response != null && response.Length >= 7 && response[1] == dev && response[2] == 0x81 && response[3] == 0x0D;
        }

        private static ProbeResult LegacyBatteryResult(byte[] response, byte dev)
        {
            int percent = response[4];
            if (percent < 1 || percent > 100) return null;
            int status = response[6] >> 6;
            bool charging = status == 1;
            bool full = status == 2 || percent >= 100;
            return Result(percent, charging && percent < 100, full, false, "Logitech HID++ 1.0", "BatteryMileage (0x0D) · 设备索引 " + dev);
        }

        private static int FeatureIndex(HidHandle shortH, HidHandle longH, byte dev, ushort featureId, out bool answered)
        {
            answered = false;
            byte err;
            byte[] response = CallLong(shortH, longH, dev, RootFeature, 0x00, (byte)(featureId >> 8), (byte)(featureId & 0xFF), 0, 220, out err);
            if (response != null && response.Length >= 5)
            {
                answered = true;
                return response[4];
            }
            if (err != 0) answered = true;
            return 0;
        }

        private static int BatteryFeature(HidHandle shortH, HidHandle longH, byte dev, ushort featureId)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool answered;
                int index = FeatureIndex(shortH, longH, dev, featureId, out answered);
                if (index > 0) return index;
                // Device explicitly replied "feature not present" or refused; do not waste retries.
                if (answered) return 0;
                byte pingErr;
                Call(shortH, longH, dev, RootFeature, 0x01, 0, 0, 0xAA, 200, out pingErr);
                Thread.Sleep(150);
            }
            return 0;
        }

        private static byte[] Call(HidHandle shortH, HidHandle longH, byte dev, byte featureIndex, byte function, byte p0, byte p1, byte p2, int timeoutMs, out byte errorCode)
        {
            errorCode = 0;
            if (shortH == longH)
            {
                return CallLong(shortH, longH, dev, featureIndex, function, p0, p1, p2, timeoutMs, out errorCode);
            }
            byte address = (byte)(((function & 0x0F) << 4) | (NextSoftwareId() & 0x0F));
            var request = new byte[] { ShortReport, dev, featureIndex, address, p0, p1, p2 };
            if (!shortH.Write(request, 250))
            {
                return CallLong(shortH, longH, dev, featureIndex, function, p0, p1, p2, timeoutMs, out errorCode);
            }
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = shortH.Read(20, 70);
                if (IsErrorReply(response, dev, featureIndex, address, out errorCode)) return null;
                if (response != null && IsMatch(response, dev, featureIndex, address)) return response;
                if (longH != shortH)
                {
                    response = longH.Read(20, 70);
                    if (IsErrorReply(response, dev, featureIndex, address, out errorCode)) return null;
                    if (response != null && IsMatch(response, dev, featureIndex, address)) return response;
                }
            }
            return null;
        }

        private static byte[] CallLong(HidHandle shortH, HidHandle longH, byte dev, byte featureIndex, byte function, byte p0, byte p1, byte p2, int timeoutMs, out byte errorCode)
        {
            errorCode = 0;
            if (longH == null) return null;
            byte address = (byte)(((function & 0x0F) << 4) | (NextSoftwareId() & 0x0F));
            var request = new byte[20];
            request[0] = LongReport; request[1] = dev; request[2] = featureIndex; request[3] = address; request[4] = p0; request[5] = p1; request[6] = p2;
            if (!longH.Write(request, 250)) return null;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = longH.Read(20, 70);
                if (IsErrorReply(response, dev, featureIndex, address, out errorCode)) return null;
                if (response != null && IsMatch(response, dev, featureIndex, address)) return response;
                if (shortH != longH)
                {
                    response = shortH.Read(20, 70);
                    if (IsErrorReply(response, dev, featureIndex, address, out errorCode)) return null;
                    if (response != null && IsMatch(response, dev, featureIndex, address)) return response;
                }
            }
            return null;
        }

        internal static bool IsErrorReply(byte[] response, byte dev, byte featureIndex, byte address, out byte errorCode)
        {
            errorCode = 0;
            if (response == null || response.Length < 6 || response[1] != dev) return false;
            if (response[2] != Hidpp20Error && response[2] != Hidpp10Error) return false;
            if (response[3] != featureIndex || response[4] != address) return false;
            errorCode = response[5];
            return true;
        }

        private static bool IsMatch(byte[] response, byte dev, byte featureIndex, byte address)
        {
            return response.Length >= 4 && response[1] == dev && response[2] == featureIndex && response[3] == address;
        }
    }
}
