using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DeskVolt
{
    /// <summary>
    /// Reads standard Bluetooth Low Energy GATT Battery Service (0x180F / 0x2A19)
    /// via Windows BluetoothApis.dll as a fallback when PnP battery properties are absent.
    /// </summary>
    public static class BluetoothGatt
    {
        internal const uint BluetoothGattFlagNone = 0x00000000;
        internal const uint BluetoothGattFlagForceReadFromDevice = 0x00000004;
        internal const uint BluetoothGattFlagForceReadFromCache = 0x00000008;
        private const int ErrorMoreDataHResult = unchecked((int)0x800700EA);
        private const int LiveReadTimeoutMs = 1500;
        private static readonly TimeSpan BackgroundDeviceRefreshInterval = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan FailedDeviceBackoff = TimeSpan.FromMinutes(3);
        private static readonly Guid BleDeviceInterfaceGuid = new Guid("781AEE18-7733-4CE4-ADD0-91F41C67B592");

        private sealed class DeviceReadState
        {
            public DateTime LastAttemptUtc;
            public bool LastLiveSucceeded;
            public int InFlight;
        }

        private static readonly object StateGate = new object();
        private static readonly Dictionary<string, DeviceReadState> ReadStates =
            new Dictionary<string, DeviceReadState>(StringComparer.OrdinalIgnoreCase);

        [StructLayout(LayoutKind.Explicit, Size = 20)]
        private struct BthLeUuid
        {
            [FieldOffset(0)] public byte IsShortUuid;
            [FieldOffset(4)] public ushort ShortUuid;
            [FieldOffset(4)] public Guid LongUuid;

            public bool Matches(ushort shortId)
            {
                if (IsShortUuid != 0) return ShortUuid == shortId;
                return LongUuid == new Guid(shortId.ToString("x8", CultureInfo.InvariantCulture) + "-0000-1000-8000-00805f9b34fb");
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BthLeGattService
        {
            public BthLeUuid ServiceUuid;
            public ushort AttributeHandle;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BthLeGattCharacteristic
        {
            public ushort ServiceHandle;
            public BthLeUuid CharacteristicUuid;
            public ushort AttributeHandle;
            public ushort CharacteristicValueHandle;
            public byte IsBroadcastable;
            public byte IsReadable;
            public byte IsWritable;
            public byte IsWritableWithoutResponse;
            public byte IsSignedWritable;
            public byte IsNotifiable;
            public byte IsIndicatable;
            public byte HasExtendedProperties;
        }

        [DllImport("BluetoothApis.dll")]
        private static extern int BluetoothGATTGetServices(
            IntPtr hDevice, ushort servicesBufferCount, [Out] BthLeGattService[] servicesBuffer,
            out ushort servicesBufferActual, uint flags);

        [DllImport("BluetoothApis.dll")]
        private static extern int BluetoothGATTGetCharacteristics(
            IntPtr hDevice, ref BthLeGattService service, ushort characteristicsBufferCount,
            [Out] BthLeGattCharacteristic[] characteristicsBuffer, out ushort characteristicsBufferActual, uint flags);

        [DllImport("BluetoothApis.dll")]
        private static extern int BluetoothGATTGetCharacteristicValue(
            IntPtr hDevice, ref BthLeGattCharacteristic characteristic, uint characteristicValueDataSize,
            [Out] byte[] characteristicValue, out ushort characteristicValueSizeRequired, uint flags);

        public static List<BluetoothBatteryInfo> Enumerate(HashSet<string> skipContainers)
        {
            return Enumerate(skipContainers, false);
        }

        public static List<BluetoothBatteryInfo> Enumerate(HashSet<string> skipContainers, bool forceRefresh)
        {
            var result = new List<BluetoothBatteryInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Guid guid = BleDeviceInterfaceGuid;
            IntPtr set = NativeMethods.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return result;

            IntPtr propBuf = Marshal.AllocHGlobal(2048);
            IntPtr guidBuf = Marshal.AllocHGlobal(32);
            IntPtr detailBuf = Marshal.AllocHGlobal(1024);
            int detailCap = 1024;
            try
            {
                uint index = 0;
                while (true)
                {
                    var did = new NativeMethods.SpDeviceInterfaceData();
                    did.cbSize = Marshal.SizeOf(typeof(NativeMethods.SpDeviceInterfaceData));
                    if (!NativeMethods.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref did)) break;
                    index++;

                    uint required;
                    NativeMethods.SetupDiGetDeviceInterfaceDetailW(set, ref did, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required == 0) continue;
                    if ((int)required > detailCap)
                    {
                        Marshal.FreeHGlobal(detailBuf);
                        detailCap = (int)required;
                        detailBuf = Marshal.AllocHGlobal(detailCap);
                    }

                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    var devInfo = new NativeMethods.SpDevInfoData();
                    devInfo.cbSize = Marshal.SizeOf(typeof(NativeMethods.SpDevInfoData));
                    if (!NativeMethods.SetupDiGetDeviceInterfaceDetailW(set, ref did, detailBuf, required, out required, ref devInfo))
                        continue;

                    string path = Marshal.PtrToStringUni(new IntPtr(detailBuf.ToInt64() + 4));
                    if (string.IsNullOrEmpty(path)) continue;

                    string container = HidEnumerator.ReadGuidProperty(set, ref devInfo, NativeMethods.KeyContainerId, guidBuf);
                    if (!string.IsNullOrEmpty(container) && skipContainers != null && skipContainers.Contains(container))
                        continue;

                    string instance = HidEnumerator.ReadStringProperty(set, ref devInfo, NativeMethods.KeyInstanceId, propBuf);
                    string dedupKey = string.IsNullOrEmpty(container) ? (string.IsNullOrEmpty(instance) ? path : instance) : container;
                    if (!seen.Add(dedupKey)) continue;

                    bool fromCache;
                    int? percent = ReadBatteryPercent(path, dedupKey, forceRefresh, out fromCache);
                    if (!percent.HasValue) continue;

                    string name = HidEnumerator.ReadStringProperty(set, ref devInfo, NativeMethods.KeyFriendlyName, propBuf);
                    if (string.IsNullOrEmpty(name)) name = "蓝牙 LE 设备";

                    var info = new BluetoothBatteryInfo();
                    info.Name = name;
                    info.Percent = percent.Value;
                    info.ContainerId = container;
                    info.InstanceId = string.IsNullOrEmpty(instance) ? path : instance;
                    info.Kind = L10n.KindFromName(name);
                    info.Source = "蓝牙 GATT";
                    info.FromCache = fromCache;
                    result.Add(info);
                }
            }
            catch (Exception ex)
            {
                Log.Debug("BLE GATT enumeration failed: " + ex.Message);
            }
            finally
            {
                if (detailBuf != IntPtr.Zero) Marshal.FreeHGlobal(detailBuf);
                Marshal.FreeHGlobal(guidBuf);
                Marshal.FreeHGlobal(propBuf);
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return result;
        }

        internal static bool ShouldAttemptLiveRead(bool forceRefresh, DateTime? lastAttemptUtc, bool lastLiveSucceeded, DateTime nowUtc)
        {
            if (forceRefresh || !lastAttemptUtc.HasValue) return true;
            TimeSpan elapsed = nowUtc - lastAttemptUtc.Value;
            if (elapsed < TimeSpan.Zero) return true;
            TimeSpan interval = lastLiveSucceeded ? BackgroundDeviceRefreshInterval : FailedDeviceBackoff;
            return elapsed >= interval;
        }

        internal static int? ResolveGattRead(Func<int?> readDevice, Func<int?> readCache, bool tryDevice, bool treatCacheAsFresh, out bool fromCache)
        {
            fromCache = false;
            if (tryDevice && readDevice != null)
            {
                int? live = readDevice();
                if (live.HasValue)
                {
                    fromCache = false;
                    return live;
                }
                treatCacheAsFresh = false;
            }
            if (readCache != null)
            {
                int? cached = readCache();
                if (cached.HasValue)
                {
                    fromCache = !treatCacheAsFresh;
                    return cached;
                }
            }
            return null;
        }

        private static DeviceReadState GetReadState(string dedupKey)
        {
            lock (StateGate)
            {
                DeviceReadState state;
                if (!ReadStates.TryGetValue(dedupKey, out state))
                {
                    state = new DeviceReadState();
                    ReadStates[dedupKey] = state;
                }
                return state;
            }
        }

        private static int? ReadBatteryPercent(string devicePath, string dedupKey, bool forceRefresh, out bool fromCache)
        {
            DeviceReadState state = GetReadState(dedupKey);
            DateTime nowUtc = DateTime.UtcNow;
            DateTime? lastAttempt;
            bool lastSucceeded;
            lock (StateGate)
            {
                lastAttempt = state.LastAttemptUtc == DateTime.MinValue ? (DateTime?)null : state.LastAttemptUtc;
                lastSucceeded = state.LastLiveSucceeded;
            }

            bool tryDevice = ShouldAttemptLiveRead(forceRefresh, lastAttempt, lastSucceeded, nowUtc) &&
                Interlocked.CompareExchange(ref state.InFlight, 0, 0) == 0;
            bool recentLiveFresh = !tryDevice && lastSucceeded && lastAttempt.HasValue;

            return ResolveGattRead(
                () => TryReadLiveWithTimeout(devicePath, state),
                () => ReadBatteryPercentDirect(devicePath, BluetoothGattFlagForceReadFromCache),
                tryDevice,
                recentLiveFresh,
                out fromCache);
        }

        private static int? TryReadLiveWithTimeout(string devicePath, DeviceReadState state)
        {
            if (Interlocked.CompareExchange(ref state.InFlight, 1, 0) != 0) return null;
            lock (StateGate) { state.LastAttemptUtc = DateTime.UtcNow; }

            var sync = new object();
            bool completed = false;
            int? result = null;
            var worker = new Thread(() =>
            {
                int? value = null;
                try
                {
                    value = ReadBatteryPercentDirect(devicePath, BluetoothGattFlagForceReadFromDevice);
                }
                catch { }
                finally
                {
                    lock (StateGate) { state.LastLiveSucceeded = value.HasValue; }
                    Interlocked.Exchange(ref state.InFlight, 0);
                    lock (sync)
                    {
                        result = value;
                        completed = true;
                        Monitor.PulseAll(sync);
                    }
                }
            });
            worker.IsBackground = true;
            worker.Name = "DeskVolt-GattLive";
            try
            {
                worker.Start();
            }
            catch
            {
                Interlocked.Exchange(ref state.InFlight, 0);
                return null;
            }

            bool finished;
            int? output;
            lock (sync)
            {
                if (!completed) Monitor.Wait(sync, LiveReadTimeoutMs);
                finished = completed;
                output = result;
            }

            if (!finished)
            {
                lock (StateGate) { state.LastLiveSucceeded = false; }
                return null;
            }
            return output;
        }

        private static int? ReadBatteryPercentDirect(string devicePath, uint readFlag)
        {
            IntPtr handle = NativeMethods.CreateFileW(
                devicePath,
                NativeMethods.GENERIC_READ,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeMethods.OPEN_EXISTING,
                0,
                IntPtr.Zero);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return null;

            try
            {
                ushort count;
                int hr = BluetoothGATTGetServices(handle, 0, null, out count, BluetoothGattFlagNone);
                if (hr != ErrorMoreDataHResult || count == 0 || count > 128) return null;

                var services = new BthLeGattService[count];
                hr = BluetoothGATTGetServices(handle, count, services, out count, BluetoothGattFlagNone);
                if (hr < 0) return null;

                for (int i = 0; i < count; i++)
                {
                    if (!services[i].ServiceUuid.Matches(0x180F)) continue;
                    BthLeGattService service = services[i];
                    int? value = ReadServiceBattery(handle, ref service, readFlag);
                    if (value.HasValue) return value;
                }
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                NativeMethods.CloseHandle(handle);
            }
        }

        private static int? ReadServiceBattery(IntPtr handle, ref BthLeGattService service, uint readFlag)
        {
            ushort count;
            int hr = BluetoothGATTGetCharacteristics(handle, ref service, 0, null, out count, BluetoothGattFlagNone);
            if (hr != ErrorMoreDataHResult || count == 0 || count > 128) return null;

            var chars = new BthLeGattCharacteristic[count];
            hr = BluetoothGATTGetCharacteristics(handle, ref service, count, chars, out count, BluetoothGattFlagNone);
            if (hr < 0) return null;

            for (int i = 0; i < count; i++)
            {
                if (!chars[i].CharacteristicUuid.Matches(0x2A19) || chars[i].IsReadable == 0) continue;
                BthLeGattCharacteristic ch = chars[i];
                var buffer = new byte[16];
                ushort actual;
                if (BluetoothGATTGetCharacteristicValue(handle, ref ch, (uint)buffer.Length, buffer, out actual, readFlag) >= 0)
                {
                    int? parsed = ParseGattBatteryValue(buffer, actual);
                    if (parsed.HasValue) return parsed;
                }
            }
            return null;
        }

        internal static int? ParseGattBatteryValue(byte[] data, int size)
        {
            if (data == null || size < 5 || size > data.Length) return null;
            uint dataSize = BitConverter.ToUInt32(data, 0);
            if (dataSize != 1) return null;
            byte level = data[4];
            return level <= 100 ? (int?)level : null;
        }
    }
}
