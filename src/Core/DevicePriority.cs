using System;
using System.Collections.Generic;
using System.Linq;

namespace DeskVolt
{
    /// <summary>
    /// Priority used by the tray icon, hover card, menu, summary focus and taskbar strip.
    /// Charging devices never outrank discharging devices purely because of a lower percentage.
    /// </summary>
    public static class DevicePriority
    {
        public static bool IsLive(DeviceReading reading)
        {
            return reading != null && !reading.Disconnected && !reading.Asleep && !reading.BatteryUnavailable && !reading.FromCache;
        }

        public static List<DeviceReading> Sort(IEnumerable<DeviceReading> readings)
        {
            if (readings == null) return new List<DeviceReading>();
            return readings
                .Where(r => r != null)
                .OrderBy(Rank)
                .ThenBy(r => r.Percent.HasValue ? r.Percent.Value : 101)
                .ToList();
        }

        public static DeviceReading Primary(IEnumerable<DeviceReading> readings)
        {
            if (readings == null) return null;
            List<DeviceReading> withLevel = readings
                .Where(r => r != null && r.Percent.HasValue)
                .ToList();
            if (withLevel.Count == 0) return null;

            List<DeviceReading> live = withLevel.Where(IsLive).ToList();
            List<DeviceReading> scope = live.Count > 0 ? live : withLevel;

            List<DeviceReading> discharging = scope.Where(r => !r.Charging).ToList();
            IEnumerable<DeviceReading> pool = discharging.Count > 0 ? discharging : scope;
            return pool.OrderBy(r => r.Percent.Value).FirstOrDefault();
        }

        private static int Rank(DeviceReading reading)
        {
            if (!reading.Percent.HasValue) return 4;
            bool live = IsLive(reading);
            if (!live) return 3;
            if (reading.Charging) return 2;
            return 0;
        }
    }
}
