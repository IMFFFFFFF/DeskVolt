using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DeskVolt
{
    public sealed class InventoryRow
    {
        public string Name;
        public string Kind;
        public string VidPid;
        public string Usage;
        public string Interface;
        public string Reports;
        public string Status;
        public string Path;
        public bool IsSupported;

        private string detail;
        private Func<string> detailFactory;

        public string Detail
        {
            get
            {
                if (detail == null && detailFactory != null)
                {
                    detail = detailFactory() ?? "";
                    detailFactory = null;
                }
                return detail ?? "";
            }
            set
            {
                detail = value;
                detailFactory = null;
            }
        }

        internal void SetDetailFactory(Func<string> factory)
        {
            detail = null;
            detailFactory = factory;
        }
    }

    public sealed class ScanResult
    {
        public List<DeviceReading> Readings = new List<DeviceReading>();
        public List<InventoryRow> Inventory = new List<InventoryRow>();
        public string Error;
        public double Seconds;
        public int HidCount;
        public int BluetoothCount;
    }

    public static class Scanner
    {
        private static int lastLoggedHidCount = -1;
        private static string lastLoggedSummary;

        public static ScanResult Scan()
        {
            return Scan(false);
        }

        public static ScanResult Scan(bool forceBluetoothRefresh)
        {
            var watch = Stopwatch.StartNew();
            var result = new ScanResult();

            List<HidInterfaceInfo> interfaces;
            try
            {
                interfaces = HidEnumerator.Enumerate();
            }
            catch (Exception ex)
            {
                Log.Error("HID enumeration failed: " + ex);
                result.Error = "无法枚举 HID 设备：" + ex.Message;
                return result;
            }

            result.HidCount = interfaces.Count;
            bool verboseLog = lastLoggedHidCount != interfaces.Count;
            if (verboseLog)
            {
                Log.Info("Scan start: " + interfaces.Count + " HID interfaces in " +
                    watch.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + "s");
            }

            var groups = new Dictionary<string, DeviceGroup>(StringComparer.OrdinalIgnoreCase);
            var groupOrder = new List<string>();
            foreach (HidInterfaceInfo iface in interfaces)
            {
                string key = iface.PhysicalKey;
                DeviceGroup group;
                if (!groups.TryGetValue(key, out group))
                {
                    group = new DeviceGroup();
                    group.Key = key;
                    groups[key] = group;
                    groupOrder.Add(key);
                }
                group.Interfaces.Add(iface);
            }

            var summaryBuilder = new StringBuilder();
            foreach (string key in groupOrder)
            {
                DeviceGroup group = groups[key];
                PrepareGroup(group);
                ProbeResult probe = null;
                try
                {
                    if (verboseLog)
                    {
                        Log.Debug("Probe " + group.Name + " " + group.Vid.ToString("X4") + ":" + group.Pid.ToString("X4")
                            + " (" + group.Interfaces.Count + " collections)");
                    }
                    probe = ProtocolRegistry.Probe(group);
                }
                catch (Exception ex)
                {
                    Log.Error("Probe " + group.Name + " failed: " + ex);
                }

                if (probe != null)
                {
                    DeviceReading reading = ToReading(group, probe);
                    if (reading != null)
                    {
                        result.Readings.Add(reading);
                        summaryBuilder.Append(reading.Id).Append('=').Append(reading.Percent.HasValue ? reading.Percent.Value.ToString(CultureInfo.InvariantCulture) : "?")
                            .Append(reading.Charging ? "C" : "").Append(reading.Asleep ? "S" : "").Append(';');
                    }
                }
            }

            // Collect container IDs already covered by HID devices to prevent duplicates.
            var seenContainers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (HidInterfaceInfo iface in interfaces)
            {
                if (!string.IsNullOrEmpty(iface.ContainerId)) seenContainers.Add(iface.ContainerId);
            }

            // 1) Windows Bluetooth battery properties (classic Bluetooth + BLE)
            try
            {
                List<BluetoothBatteryInfo> bt = HidEnumerator.EnumerateBluetoothBattery();
                foreach (BluetoothBatteryInfo info in bt)
                {
                    if (!string.IsNullOrEmpty(info.ContainerId) && !seenContainers.Add(info.ContainerId)) continue;
                    result.BluetoothCount++;
                    result.Readings.Add(ToBluetoothReading(info));
                }
            }
            catch (Exception ex)
            {
                Log.Error("Bluetooth battery enumeration failed: " + ex);
            }

            // 2) Direct BLE GATT Battery Service (0x180F / 0x2A19) fallback
            try
            {
                List<BluetoothBatteryInfo> gatt = BluetoothGatt.Enumerate(seenContainers, forceBluetoothRefresh);
                foreach (BluetoothBatteryInfo info in gatt)
                {
                    if (!string.IsNullOrEmpty(info.ContainerId) && !seenContainers.Add(info.ContainerId)) continue;
                    result.BluetoothCount++;
                    result.Readings.Add(ToBluetoothReading(info));
                }
            }
            catch (Exception ex)
            {
                Log.Debug("BLE GATT fallback failed: " + ex.Message);
            }

            // 3) Wireless Xbox / XInput controllers
            try
            {
                List<DeviceReading> pads = XInputBattery.Scan();
                foreach (DeviceReading pad in pads)
                {
                    string custom = L10n.GetCustomName(0, 0, pad.Id);
                    if (!string.IsNullOrEmpty(custom)) pad.Name = custom;
                    result.Readings.Add(pad);
                }
            }
            catch (Exception ex)
            {
                Log.Debug("XInput battery scan failed: " + ex.Message);
            }

            result.Readings.Sort(CompareReadings);
            BuildInventory(interfaces, groups, result);

            result.Seconds = watch.Elapsed.TotalSeconds;
            string currentSummary = summaryBuilder.ToString() + "|bt=" + result.BluetoothCount;
            if (verboseLog || !string.Equals(currentSummary, lastLoggedSummary, StringComparison.Ordinal))
            {
                lastLoggedHidCount = result.HidCount;
                lastLoggedSummary = currentSummary;
                foreach (DeviceReading reading in result.Readings)
                {
                    if (reading.IsBluetooth) continue;
                    Log.Info(string.Format(CultureInfo.InvariantCulture,
                        "{0} ({1:X4}:{2:X4}) -> {3}% via {4}",
                        reading.Name, reading.Vid, reading.Pid,
                        reading.Percent.HasValue ? reading.Percent.Value.ToString() : "?",
                        reading.Protocol));
                }
                Log.Info("Scan done in " + result.Seconds.ToString("0.00", CultureInfo.InvariantCulture) + "s, " + result.Readings.Count + " devices");
            }
            return result;
        }

        private static DeviceReading ToBluetoothReading(BluetoothBatteryInfo info)
        {
            string id = "bt:" + (string.IsNullOrEmpty(info.ContainerId) ? info.InstanceId : info.ContainerId);
            string custom = L10n.GetCustomName(0, 0, id);
            var reading = new DeviceReading();
            reading.Id = id;
            reading.Name = !string.IsNullOrEmpty(custom) ? custom : info.Name;
            reading.Vendor = "蓝牙";
            reading.Kind = info.Kind;
            reading.Transport = string.Equals(info.Source, "蓝牙 GATT", StringComparison.Ordinal) ? "蓝牙 LE" : "蓝牙";
            reading.Protocol = string.IsNullOrEmpty(info.Source) ? "Windows 蓝牙电量" : info.Source;
            reading.Percent = info.Percent;
            reading.Updated = DateTime.Now;
            reading.FromCache = info.FromCache;
            reading.Note = string.Equals(info.Source, "蓝牙 GATT", StringComparison.Ordinal)
                ? (info.FromCache ? "BLE GATT 系统缓存（上次读数）" : "BLE GATT 0x180F 电池服务")
                : "系统蓝牙电量属性";
            reading.IsBluetooth = true;
            return reading;
        }

        private static int CompareReadings(DeviceReading a, DeviceReading b)
        {
            int left = a.Asleep ? 200 : (a.Percent.HasValue ? a.Percent.Value : 150);
            int right = b.Asleep ? 200 : (b.Percent.HasValue ? b.Percent.Value : 150);
            int cmp = left.CompareTo(right);
            if (cmp != 0) return cmp;
            return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
        }

        private static void PrepareGroup(DeviceGroup group)
        {
            group.Interfaces.Sort((a, b) =>
            {
                int av = a.Vid == 0 ? 1 : 0;
                int bv = b.Vid == 0 ? 1 : 0;
                return av.CompareTo(bv);
            });

            HidInterfaceInfo primary = group.Interfaces[0];
            string product = group.Interfaces
                .Select(i => L10n.CleanProduct(i.Product))
                .Where(s => !string.IsNullOrEmpty(s))
                .OrderByDescending(s => L10n.IsGenericName(s) ? 0 : 1000 + s.Length)
                .FirstOrDefault();
            if (string.IsNullOrEmpty(product)) product = primary.FriendlyName;
            group.Product = product ?? "";
            group.Vendor = L10n.VendorName(primary.Vid);
            group.Name = L10n.GetCustomName(primary.Vid, primary.Pid, group.Key)
                ?? L10n.DisplayName(primary.Vid, primary.Pid, group.Product);
            group.Known = KnownDevices.Find(primary.Vid, primary.Pid);

            DeviceKind kind = DeviceKind.Other;
            if (group.Known != null) kind = group.Known.Kind;
            else kind = L10n.KindFromName(group.Name + " " + group.Product);
            if (kind == DeviceKind.Other)
            {
                foreach (HidInterfaceInfo iface in group.Interfaces)
                {
                    if (iface.UsagePage == 0x01 && iface.Usage == 0x02) { kind = DeviceKind.Mouse; break; }
                    if (iface.UsagePage == 0x01 && iface.Usage == 0x06) { kind = DeviceKind.Keyboard; break; }
                    if (iface.UsagePage == 0x01 && iface.Usage == 0x05) { kind = DeviceKind.Controller; break; }
                    if (iface.UsagePage == 0x0C && iface.Usage == 0x01) { kind = DeviceKind.Headset; break; }
                }
            }
            group.Kind = kind;
        }

        internal static DeviceReading ToReading(DeviceGroup group, ProbeResult probe)
        {
            if (!probe.Percent.HasValue && !probe.Charging && !probe.Full && !probe.Asleep && !probe.BatteryUnavailable) return null;

            var reading = new DeviceReading();
            reading.Id = group.Key;
            string customName = L10n.GetCustomName(group.Vid, group.Pid, group.Key);
            reading.Name = !string.IsNullOrEmpty(customName)
                ? customName
                : (string.IsNullOrEmpty(probe.ModelName) ? group.Name : probe.ModelName);
            reading.Vendor = group.Vendor;
            DeviceKind resolvedKind = group.Kind;
            if (probe.Kind.HasValue)
            {
                resolvedKind = probe.Kind.Value;
            }
            else if (group.Known == null && !string.IsNullOrEmpty(probe.ModelName))
            {
                DeviceKind fromModel = L10n.KindFromName(probe.ModelName);
                if (fromModel != DeviceKind.Other) resolvedKind = fromModel;
            }
            reading.Kind = resolvedKind;
            reading.Transport = L10n.Transport(group.Vid, group.Pid, group.Product, false);
            reading.Protocol = probe.Protocol;
            reading.Percent = probe.Percent;
            reading.Charging = probe.Charging;
            reading.Full = probe.Full;
            reading.Asleep = probe.Asleep;
            reading.BatteryUnavailable = probe.BatteryUnavailable;
            reading.VoltageMv = probe.VoltageMv;
            reading.Note = probe.Note;
            reading.Updated = DateTime.Now;
            reading.Vid = group.Vid;
            reading.Pid = group.Pid;
            reading.Path = group.Interfaces.Count > 0 ? group.Interfaces[0].Path : "";
            return reading;
        }

        private static void BuildInventory(List<HidInterfaceInfo> interfaces, Dictionary<string, DeviceGroup> groups, ScanResult result)
        {
            var readingByGroup = new Dictionary<string, DeviceReading>(StringComparer.OrdinalIgnoreCase);
            foreach (DeviceReading reading in result.Readings)
            {
                if (!reading.IsBluetooth && !reading.Id.StartsWith("xinput:", StringComparison.OrdinalIgnoreCase))
                    readingByGroup[reading.Id] = reading;
            }

            foreach (HidInterfaceInfo iface in interfaces)
            {
                var row = new InventoryRow();
                string key = iface.PhysicalKey;
                DeviceGroup group;
                groups.TryGetValue(key, out group);
                DeviceReading reading;
                readingByGroup.TryGetValue(key, out reading);

                row.Name = (reading != null && !string.IsNullOrEmpty(reading.Name))
                    ? reading.Name
                    : (group != null ? group.Name : L10n.DisplayName(iface.Vid, iface.Pid, iface.Product));
                if (iface.InterfaceNumber >= 0) row.Name += "  ·  IF" + iface.InterfaceNumber;
                row.Kind = KindNames.Label(reading != null ? reading.Kind : (group != null ? group.Kind : L10n.KindFromName(iface.Product)));
                row.VidPid = iface.VidPid;
                row.Usage = iface.UsageText;
                row.Interface = iface.InterfaceNumber >= 0 ? iface.InterfaceNumber.ToString(CultureInfo.InvariantCulture) : "—";
                row.Reports = iface.ReportsText;
                row.Path = iface.Path;
                row.IsSupported = reading != null;

                if (reading != null)
                {
                    if (reading.BatteryUnavailable) row.Status = "暂未读到电量";
                    else if (reading.Asleep)
                        row.Status = reading.Percent.HasValue ? "休眠中 · 上次 " + reading.Percent.Value + "%" : "休眠中";
                    else if (reading.Percent.HasValue) row.Status = "电量 " + reading.Percent.Value + "%";
                    else if (reading.Charging) row.Status = "充电中";
                    else row.Status = "已识别";
                    row.Status += " · " + reading.Protocol;
                }
                else if (iface.FindBatteryValueCap() != null)
                {
                    row.Status = "含标准电量字段（未响应）";
                }
                else
                {
                    row.Status = "—";
                }

                HidInterfaceInfo capturedIface = iface;
                string capturedRowName = row.Name;
                string capturedRowInterface = row.Interface;
                string capturedProduct = group != null ? group.Product : iface.Product;
                DeviceReading capturedReading = reading;
                row.SetDetailFactory(() => BuildInterfaceDetail(capturedIface, capturedRowName, capturedRowInterface, capturedProduct, capturedReading));
                result.Inventory.Add(row);
            }

            foreach (DeviceReading reading in result.Readings)
            {
                if (!reading.IsBluetooth && !reading.Id.StartsWith("xinput:", StringComparison.OrdinalIgnoreCase)) continue;
                var row = new InventoryRow();
                row.Name = reading.Name;
                row.Kind = KindNames.Label(reading.Kind);
                row.VidPid = reading.IsBluetooth ? "蓝牙" : "XInput";
                row.Usage = reading.IsBluetooth ? "BLE / 经典蓝牙" : "XInput 手柄";
                row.Interface = "—";
                row.Reports = "—";
                row.Status = "电量 " + (reading.Percent.HasValue ? reading.Percent.Value + "%" : "—") + " · " + reading.Protocol;
                row.IsSupported = true;
                row.Path = reading.Id;
                string devName = reading.Name;
                string devNote = reading.Note;
                string devTransport = reading.Transport;
                row.SetDetailFactory(() => devName + Environment.NewLine + devTransport + Environment.NewLine + devNote);
                result.Inventory.Add(row);
            }
        }

        private static string BuildInterfaceDetail(HidInterfaceInfo iface, string rowName, string rowInterface, string groupProduct, DeviceReading reading)
        {
            var detail = new StringBuilder();
            detail.AppendLine(rowName);
            detail.AppendLine("VID:PID  " + iface.VidPid);
            if (!string.IsNullOrEmpty(iface.Product)) detail.AppendLine("硬件名  " + iface.Product);
            detail.AppendLine("用途页  " + iface.UsageText);
            detail.AppendLine("报告    " + iface.ReportsText);
            detail.AppendLine("传输    " + L10n.Transport(iface.Vid, iface.Pid, groupProduct, false));
            detail.AppendLine("接口号  " + rowInterface);
            if (reading != null && !string.IsNullOrEmpty(reading.Protocol)) detail.AppendLine("协议    " + reading.Protocol);
            if (reading != null && !string.IsNullOrEmpty(reading.Note)) detail.AppendLine("说明    " + reading.Note);
            detail.AppendLine("路径    " + iface.Path);
            if (!string.IsNullOrEmpty(iface.InstanceId)) detail.AppendLine("实例    " + iface.InstanceId);
            if (!string.IsNullOrEmpty(iface.ContainerId)) detail.AppendLine("容器    " + iface.ContainerId);
            if (!string.IsNullOrEmpty(iface.OpenError)) detail.AppendLine("打开    " + iface.OpenError);
            detail.AppendLine();
            detail.AppendLine("字段：");
            if (iface.ValueCaps.Count == 0)
            {
                detail.AppendLine("(无)");
            }
            else
            {
                foreach (HidValueCap cap in iface.ValueCaps)
                {
                    detail.AppendLine("  " + cap.Describe());
                }
            }
            return detail.ToString();
        }
    }
}
