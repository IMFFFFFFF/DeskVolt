using System;
using System.Collections.Generic;
using System.Linq;

namespace DeskVolt
{
    /// <summary>
    /// Universal standard HID battery reader supporting both Generic Device Controls
    /// (Usage Page 0x06 / Usage 0x20 Battery Strength) and HID Battery System
    /// (Usage Page 0x85: Relative/Absolute state of charge, Remaining/Full capacity, Charging/Full flags).
    /// </summary>
    public sealed class GenericHidBatteryProtocol : HidProtocol
    {
        private static readonly ushort[] BatterySystemUsages = new ushort[] { 0x64, 0x65, 0x66, 0x67, 0x44, 0x46 };

        public override string Name { get { return "HID 标准电量"; } }
        public override bool Matches(DeviceGroup group) { return true; }

        public override ProbeResult Probe(DeviceGroup group)
        {
            foreach (HidInterfaceInfo iface in group.Interfaces)
            {
                var caps = iface.ValueCaps.Where(c =>
                    c.Contains(0x06, 0x20) || BatterySystemUsages.Any(u => c.Contains(0x85, u))).ToList();
                if (caps.Count == 0) continue;

                string error;
                HidHandle handle = HidHandle.OpenReadOnly(iface.Path, out error) ?? HidHandle.Open(iface.Path, false, out error);
                if (handle == null) continue;
                using (handle)
                {
                    IntPtr preparsed;
                    if (!NativeMethods.HidD_GetPreparsedData(handle.HandleForQuery, out preparsed)) continue;
                    try
                    {
                        int? percent = null;
                        int? remaining = null;
                        int? fullCap = null;
                        HidValueCap remainingCap = null;
                        HidValueCap fullCapInfo = null;
                        bool charging = false;
                        bool full = false;

                        foreach (var reportGroup in caps.GroupBy(c => ((int)c.ReportType << 8) | c.ReportId))
                        {
                            HidValueCap sampleCap = reportGroup.First();
                            byte[] report = ReadReport(handle, iface, sampleCap.ReportType, sampleCap.ReportId);
                            if (report == null) continue;
                            int rType = sampleCap.ReportType == HidReportType.Feature ? 2 : 0;

                            foreach (HidValueCap cap in reportGroup)
                            {
                                if (cap.Contains(0x06, 0x20))
                                {
                                    int? raw = ReadUsage(preparsed, rType, 0x06, 0x20, cap.LinkCollection, report);
                                    int? scaled = ScaleToPercent(raw, cap.LogicalMin, cap.LogicalMax);
                                    if (scaled.HasValue) percent = scaled;
                                }
                                foreach (ushort usage in BatterySystemUsages)
                                {
                                    if (!cap.Contains(0x85, usage)) continue;
                                    int? raw = ReadUsage(preparsed, rType, 0x85, usage, cap.LinkCollection, report);
                                    if (!raw.HasValue) continue;
                                    if ((usage == 0x64 || usage == 0x65) && !percent.HasValue)
                                        percent = ScaleToPercent(raw, cap.LogicalMin, cap.LogicalMax);
                                    else if (usage == 0x66) { remaining = raw; remainingCap = cap; }
                                    else if (usage == 0x67) { fullCap = raw; fullCapInfo = cap; }
                                    else if (usage == 0x44 && raw.Value != 0) charging = true;
                                    else if (usage == 0x46 && raw.Value != 0) full = true;
                                }
                            }
                        }

                        if (!percent.HasValue && remaining.HasValue && fullCap.HasValue && fullCap.Value > 0 &&
                            remainingCap != null && fullCapInfo != null && remainingCap.Units == fullCapInfo.Units)
                        {
                            percent = ComputeCapacityPercent(remaining.Value, remainingCap.UnitExponent, fullCap.Value, fullCapInfo.UnitExponent);
                        }

                        if (percent.HasValue || charging || full)
                        {
                            return Result(percent, charging && (!percent.HasValue || percent.Value < 100), full || (percent.HasValue && percent.Value >= 100),
                                false, Name, "标准 HID 电量描述符");
                        }
                    }
                    finally
                    {
                        NativeMethods.HidD_FreePreparsedData(preparsed);
                    }
                }
            }
            return null;
        }

        private static byte[] ReadReport(HidHandle handle, HidInterfaceInfo iface, HidReportType type, byte reportId)
        {
            if (type == HidReportType.Feature && iface.FeatureLength > 0)
            {
                var buffer = new byte[iface.FeatureLength];
                buffer[0] = reportId;
                return handle.GetFeature(buffer) ? buffer : null;
            }
            if (type == HidReportType.Input && iface.InputLength > 0)
            {
                var buffer = new byte[iface.InputLength];
                buffer[0] = reportId;
                if (handle.GetInputReport(buffer)) return buffer;
                return handle.Read(iface.InputLength, 220);
            }
            return null;
        }

        private static int? ReadUsage(IntPtr preparsed, int reportType, ushort page, ushort usage, ushort linkCollection, byte[] report)
        {
            ushort[] links = new ushort[] { linkCollection, 0 };
            foreach (ushort link in links)
            {
                uint raw;
                if (NativeMethods.HidP_GetUsageValue(reportType, page, link, usage, out raw, preparsed, report, report.Length) >= 0)
                    return unchecked((int)raw);
            }
            return null;
        }

        internal static int? ScaleToPercent(int? raw, int logicalMin, int logicalMax)
        {
            if (!raw.HasValue) return null;
            int value = raw.Value;
            if (logicalMax > logicalMin)
            {
                if (value < logicalMin || value > logicalMax) return null;
                if (logicalMin == 0 && logicalMax == 100) return value;
                return ClampPercent((int)Math.Round(100.0 * (value - logicalMin) / (double)(logicalMax - logicalMin)));
            }
            if (value >= 0 && value <= 100) return value;
            if (value > 100 && value <= 255) return ClampPercent((int)Math.Round(value * 100.0 / 255.0));
            return null;
        }

        internal static int? ComputeCapacityPercent(int remaining, uint remExp, int fullCap, uint fullExp)
        {
            if (remaining < 0 || fullCap <= 0) return null;
            double rem = remaining * Math.Pow(10.0, SignedNibble(remExp));
            double full = fullCap * Math.Pow(10.0, SignedNibble(fullExp));
            if (full <= 0 || rem > full * 1.05) return null;
            return ClampPercent((int)Math.Round(100.0 * rem / full));
        }

        private static int SignedNibble(uint exp)
        {
            int n = (int)(exp & 0x0F);
            return n >= 8 ? n - 16 : n;
        }
    }
}
