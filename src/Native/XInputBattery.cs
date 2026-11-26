using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DeskVolt
{
    /// <summary>
    /// Reads wireless Xbox / XInput compatible controller battery levels via xinput1_4.dll.
    /// </summary>
    public static class XInputBattery
    {
        private const byte BatteryDevTypeGamepad = 0x00;
        private const byte BatteryTypeDisconnected = 0x00;
        private const byte BatteryTypeWired = 0x01;
        private const byte BatteryTypeAlkaline = 0x02;
        private const byte BatteryTypeNimh = 0x03;
        private const byte BatteryTypeUnknown = 0xFF;

        [StructLayout(LayoutKind.Sequential)]
        private struct BatteryInformation
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetBatteryInformation")]
        private static extern uint XInputGetBatteryInformation(uint dwUserIndex, byte devType, out BatteryInformation batteryInformation);

        public static List<DeviceReading> Scan()
        {
            var results = new List<DeviceReading>();
            for (uint index = 0; index < 4; index++)
            {
                try
                {
                    BatteryInformation info;
                    if (XInputGetBatteryInformation(index, BatteryDevTypeGamepad, out info) != 0)
                        continue;

                    int? percent;
                    string levelNote;
                    if (!Interpret(info.BatteryType, info.BatteryLevel, out percent, out levelNote))
                        continue;

                    var reading = new DeviceReading();
                    reading.Id = "xinput:" + index;
                    reading.Name = "Xbox / XInput 无线手柄 " + (index + 1);
                    reading.Vendor = "XInput";
                    reading.Kind = DeviceKind.Controller;
                    reading.Transport = "无线手柄";
                    reading.Protocol = "Windows XInput";
                    reading.Percent = percent;
                    reading.Updated = DateTime.Now;
                    reading.Note = levelNote;
                    reading.IsBluetooth = false;
                    results.Add(reading);
                }
                catch (DllNotFoundException)
                {
                    break;
                }
                catch (EntryPointNotFoundException)
                {
                    break;
                }
                catch
                {
                }
            }
            return results;
        }

        internal static bool Interpret(byte batteryType, byte batteryLevel, out int? percent, out string note)
        {
            percent = null;
            note = null;
            if (batteryType == BatteryTypeDisconnected || batteryType == BatteryTypeWired)
                return false;
            if (batteryType != BatteryTypeAlkaline && batteryType != BatteryTypeNimh && batteryType != BatteryTypeUnknown)
                return false;

            string cellType = batteryType == BatteryTypeAlkaline ? "碱性电池"
                : (batteryType == BatteryTypeNimh ? "充电电池" : "无线电池");

            switch (batteryLevel)
            {
                case 0:
                    percent = 5;
                    note = cellType + " · 电量耗尽（4 档估算）";
                    return true;
                case 1:
                    percent = 25;
                    note = cellType + " · 低电量（4 档估算）";
                    return true;
                case 2:
                    percent = 65;
                    note = cellType + " · 中等电量（4 档估算）";
                    return true;
                case 3:
                    percent = 95;
                    note = cellType + " · 高电量（4 档估算）";
                    return true;
                default:
                    return false;
            }
        }
    }
}
