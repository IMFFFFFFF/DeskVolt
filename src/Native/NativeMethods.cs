using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace DeskVolt
{
    [StructLayout(LayoutKind.Sequential)]
    public struct HidCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    public sealed class HidValueCap
    {
        public HidReportType ReportType;
        public ushort UsagePage;
        public ushort Usage;
        public ushort UsageMax;
        public byte ReportId;
        public int BitOffset;
        public int BitSize;
        public int ReportCount;
        public int LogicalMin;
        public int LogicalMax;
        public uint Units;
        public uint UnitExponent;
        public ushort LinkCollection;

        public bool Contains(ushort page, ushort usage)
        {
            if (UsagePage != page) return false;
            ushort max = UsageMax >= Usage ? UsageMax : Usage;
            return usage >= Usage && usage <= max;
        }

        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "{0} id={1} usage={2:X4}/{3:X4} bit={4}+{5} count={6} logical={7}..{8}",
                ReportType, ReportId, UsagePage, Usage, BitOffset, BitSize, ReportCount, LogicalMin, LogicalMax);
        }
    }

    public sealed class HidInterfaceInfo
    {
        public string Path;
        public ushort Vid;
        public ushort Pid;
        public ushort Version;
        public string Product;
        public string Manufacturer;
        public string Serial;
        public string FriendlyName;
        public string InstanceId;
        public string ContainerId;
        public ushort UsagePage;
        public ushort Usage;
        public int InterfaceNumber = -1;
        public int InputLength;
        public int OutputLength;
        public int FeatureLength;
        private static readonly byte[] EmptyBytes = new byte[0];
        public byte[] ReportDescriptor = EmptyBytes;
        public HidReportDescriptor Parsed;
        public List<HidValueCap> ValueCaps = new List<HidValueCap>();
        public bool Openable;
        public string OpenError;

        public HidValueCap FindBatteryValueCap()
        {
            HidValueCap input = null;
            foreach (HidValueCap cap in ValueCaps)
            {
                if (cap.Contains(0x06, 0x20) || cap.Contains(0x85, 0x64) || cap.Contains(0x85, 0x65) || cap.Contains(0x85, 0x66))
                {
                    if (cap.ReportType == HidReportType.Feature) return cap;
                    if (input == null && cap.ReportType == HidReportType.Input) input = cap;
                }
            }
            return input;
        }

        public string VidPid
        {
            get { return string.Format(CultureInfo.InvariantCulture, "{0:X4}:{1:X4}", Vid, Pid); }
        }

        public string UsageText
        {
            get { return string.Format(CultureInfo.InvariantCulture, "{0:X4}/{1:X4}", UsagePage, Usage); }
        }

        public string ReportsText
        {
            get
            {
                return string.Format(CultureInfo.InvariantCulture, "IN {0} · OUT {1} · F {2}", InputLength, OutputLength, FeatureLength);
            }
        }

        public string PhysicalKey
        {
            get
            {
                if (!string.IsNullOrEmpty(ContainerId)) return "container:" + ContainerId;
                string instance = InstanceId ?? "";
                int cut = instance.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
                if (cut > 0) instance = instance.Substring(0, cut);
                if (instance.Length > 0) return "instance:" + instance;
                string serial = string.IsNullOrEmpty(Serial) ? "" : Serial;
                if (serial.Length > 0) return string.Format(CultureInfo.InvariantCulture, "v{0:X4}p{1:X4}:{2}", Vid, Pid, serial);
                return "path:" + Path;
            }
        }
    }

    public sealed class BluetoothBatteryInfo
    {
        public string Name;
        public int Percent;
        public string ContainerId;
        public string InstanceId;
        public DeviceKind Kind;
        public string Source;
        public bool FromCache;
    }

    internal static class NativeMethods
    {
        [DllImport("user32.dll")]
        internal static extern bool GetWindowRect(IntPtr hwnd, out Rect32 rect);

        [DllImport("user32.dll")]
        internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        public const uint DIGCF_PRESENT = 0x00000002;
        public const uint DIGCF_DEVICEINTERFACE = 0x00000010;

        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int ERROR_IO_PENDING = 997;
        public const int ERROR_INSUFFICIENT_BUFFER = 122;
        public const uint WAIT_OBJECT_0 = 0;
        public const uint WAIT_TIMEOUT = 258;

        public const uint IOCTL_HID_GET_REPORT_DESCRIPTOR = 0x000B0000;
        public const uint IOCTL_HID_GET_FEATURE = 0x000B0192;
        public const uint IOCTL_HID_SET_FEATURE = 0x000B0191;
        public const uint IOCTL_HID_GET_INPUT_REPORT = 0x000B01A2;
        public const uint IOCTL_HID_SET_OUTPUT_REPORT = 0x000B0195;
        public const int ERROR_INVALID_FUNCTION = 1;
        public const int ERROR_NOT_SUPPORTED = 50;
        public const int ERROR_TIMEOUT = 1460;

        public static readonly Guid HidInterfaceGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
        public static readonly Guid BluetoothClassGuid = new Guid("e0cbf06c-cd8b-4647-bb8a-263b43f0f974");

        public static readonly DevPropKey KeyFriendlyName = new DevPropKey(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
        public static readonly DevPropKey KeyContainerId = new DevPropKey(new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"), 2);
        public static readonly DevPropKey KeyInstanceId = new DevPropKey(new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"), 256);
        public static readonly DevPropKey KeyBluetoothBattery = new DevPropKey(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
        public static readonly DevPropKey KeyBluetoothBattery2 = new DevPropKey(new Guid("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A"), 2);

        [StructLayout(LayoutKind.Sequential)]
        public struct Point32 { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect32 { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MinMaxInfo
        {
            public Point32 Reserved;
            public Point32 MaxSize;
            public Point32 MaxPosition;
            public Point32 MinTrackSize;
            public Point32 MaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MonitorInfo
        {
            public int cbSize;
            public Rect32 rcMonitor;
            public Rect32 rcWork;
            public uint dwFlags;
        }

        public const uint MONITOR_DEFAULTTONEAREST = 2;
        public const uint NIM_ADD = 0x00000000;
        public const uint NIM_MODIFY = 0x00000001;
        public const uint NIM_DELETE = 0x00000002;
        public const uint NIF_MESSAGE = 0x00000001;
        public const uint NIF_ICON = 0x00000002;
        public const uint NIF_TIP = 0x00000004;
        public const uint NIF_INFO = 0x00000010;
        public const uint NIIF_INFO = 0x00000001;

        public const int CC_RGBINIT = 0x00000001;
        public const int CC_FULLOPEN = 0x00000002;
        public const int CC_ANYCOLOR = 0x00000100;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct NotifyIconData
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ChooseColorData
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public int rgbResult;
            public IntPtr lpCustColors;
            public int Flags;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
        }

        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point32 point, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point32 point);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string lpString);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr handle);
        [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] public static extern bool ChooseColorW(ref ChooseColorData lpcc);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("psapi.dll", SetLastError = true)] public static extern bool EmptyWorkingSet(IntPtr hProcess);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetProcessWorkingSetSizeEx(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        public struct SpDeviceInterfaceData { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SpDevInfoData { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct DevPropKey
        {
            public Guid fmtid;
            public uint pid;
            public DevPropKey(Guid id, uint propertyId) { fmtid = id; pid = propertyId; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HidAttributes { public int Size; public ushort VendorID; public ushort ProductID; public ushort VersionNumber; }

        [StructLayout(LayoutKind.Sequential)]
        public struct Overlapped { public IntPtr Internal; public IntPtr InternalHigh; public int Offset; public int OffsetHigh; public IntPtr hEvent; }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, ref SpDevInfoData deviceInfoData);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, IntPtr deviceInfoData);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SpDevInfoData deviceInfoData);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDevicePropertyW(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, ref DevPropKey propertyKey, out uint propertyType, IntPtr propertyBuffer, uint propertyBufferSize, out uint requiredSize, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        public static extern uint CM_Get_Device_IDW(uint dnDevInst, StringBuilder buffer, int bufferLen, int ulFlags);

        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HidAttributes attributes);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetProductString(IntPtr hidDeviceObject, StringBuilder buffer, int bufferLength);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetManufacturerString(IntPtr hidDeviceObject, StringBuilder buffer, int bufferLength);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetSerialNumberString(IntPtr hidDeviceObject, StringBuilder buffer, int bufferLength);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetPreparsedData(IntPtr hidDeviceObject, out IntPtr preparsedData);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);
        [DllImport("hid.dll", SetLastError = true)] public static extern int HidP_GetCaps(IntPtr preparsedData, out HidCaps capabilities);
        [DllImport("hid.dll", SetLastError = true)] public static extern int HidP_GetValueCaps(int reportType, IntPtr valueCaps, ref ushort valueCapsLength, IntPtr preparsedData);
        [DllImport("hid.dll", SetLastError = true)] public static extern int HidP_GetUsageValue(int reportType, ushort usagePage, ushort linkCollection, ushort usage, out uint usageValue, IntPtr preparsedData, byte[] report, int reportLength);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct HidpValueCaps
        {
            public ushort UsagePage;
            public byte ReportID;
            public byte IsAlias;
            public ushort BitField;
            public ushort LinkCollection;
            public ushort LinkUsage;
            public ushort LinkUsagePage;
            public byte IsRange;
            public byte IsStringRange;
            public byte IsDesignatorRange;
            public byte IsAbsolute;
            public byte HasNull;
            public byte Reserved;
            public ushort BitSize;
            public ushort ReportCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 5)]
            public ushort[] Reserved2;
            public uint UnitsExp;
            public uint Units;
            public int LogicalMin;
            public int LogicalMax;
            public int PhysicalMin;
            public int PhysicalMax;
            public HidpValueCapsUnion Union;
        }

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        public struct HidpValueCapsUnion
        {
            [FieldOffset(0)] public ushort UsageMin;
            [FieldOffset(2)] public ushort UsageMax;
            [FieldOffset(0)] public ushort Usage;
        }

        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetFeature(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_SetFeature(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetInputReport(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_SetOutputReport(IntPtr hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFileW(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool ReadFile(IntPtr file, IntPtr buffer, int numberOfBytesToRead, IntPtr numberOfBytesRead, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool WriteFile(IntPtr file, IntPtr buffer, int numberOfBytesToWrite, IntPtr numberOfBytesWritten, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetOverlappedResult(IntPtr file, IntPtr overlapped, out int numberOfBytesTransferred, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr CreateEventW(IntPtr eventAttributes, bool manualReset, bool initialState, string name);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool ResetEvent(IntPtr eventHandle);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CancelIoEx(IntPtr file, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool DeviceIoControl(IntPtr device, uint ioControlCode, IntPtr inBuffer, uint inBufferSize, [Out] byte[] outBuffer, uint outBufferSize, out uint bytesReturned, IntPtr overlapped);
        [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)] public static extern bool DeviceIoControlAsync(IntPtr device, uint ioControlCode, IntPtr inBuffer, int inBufferSize, IntPtr outBuffer, int outBufferSize, IntPtr bytesReturned, IntPtr overlapped);

        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string subAppName, IntPtr subIdList);

        public const uint CF_UNICODETEXT = 13;
        public const uint GMEM_MOVEABLE = 0x0002;
        [DllImport("user32.dll", SetLastError = true)] public static extern bool OpenClipboard(IntPtr hWndNewOwner);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool CloseClipboard();
        [DllImport("user32.dll", SetLastError = true)] public static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr GlobalFree(IntPtr hMem);
    }

    internal static class Win32Helper
    {
        private static readonly int[] CustomColors = new int[]
        {
            0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF,
            0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF,
            0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF,
            0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF, 0x00FFFFFF
        };

        public static System.Drawing.Point GetCursorPosition()
        {
            NativeMethods.Point32 pt;
            if (NativeMethods.GetCursorPos(out pt)) return new System.Drawing.Point(pt.X, pt.Y);
            return System.Drawing.Point.Empty;
        }

        public static System.Drawing.Rectangle GetMonitorBoundsFromWindow(IntPtr hwnd)
        {
            IntPtr monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                var info = new NativeMethods.MonitorInfo();
                info.cbSize = Marshal.SizeOf(typeof(NativeMethods.MonitorInfo));
                if (NativeMethods.GetMonitorInfoW(monitor, ref info))
                {
                    return System.Drawing.Rectangle.FromLTRB(
                        info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom);
                }
            }
            return new System.Drawing.Rectangle(0, 0,
                (int)Math.Round(System.Windows.SystemParameters.PrimaryScreenWidth),
                (int)Math.Round(System.Windows.SystemParameters.PrimaryScreenHeight));
        }

        public static System.Drawing.Rectangle GetMonitorWorkAreaFromPoint(int x, int y)
        {
            var pt = new NativeMethods.Point32();
            pt.X = x; pt.Y = y;
            IntPtr monitor = NativeMethods.MonitorFromPoint(pt, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                var info = new NativeMethods.MonitorInfo();
                info.cbSize = Marshal.SizeOf(typeof(NativeMethods.MonitorInfo));
                if (NativeMethods.GetMonitorInfoW(monitor, ref info))
                {
                    return System.Drawing.Rectangle.FromLTRB(
                        info.rcWork.Left, info.rcWork.Top, info.rcWork.Right, info.rcWork.Bottom);
                }
            }
            System.Windows.Rect work = System.Windows.SystemParameters.WorkArea;
            return new System.Drawing.Rectangle((int)work.Left, (int)work.Top, (int)work.Width, (int)work.Height);
        }

        public static bool PickColor(IntPtr ownerHwnd, System.Windows.Media.Color initial, out System.Windows.Media.Color picked)
        {
            picked = initial;
            GCHandle handle = GCHandle.Alloc(CustomColors, GCHandleType.Pinned);
            try
            {
                var data = new NativeMethods.ChooseColorData();
                data.lStructSize = Marshal.SizeOf(typeof(NativeMethods.ChooseColorData));
                data.hwndOwner = ownerHwnd;
                data.rgbResult = initial.R | (initial.G << 8) | (initial.B << 16);
                data.lpCustColors = handle.AddrOfPinnedObject();
                data.Flags = NativeMethods.CC_RGBINIT | NativeMethods.CC_FULLOPEN | NativeMethods.CC_ANYCOLOR;
                if (!NativeMethods.ChooseColorW(ref data)) return false;
                byte r = (byte)(data.rgbResult & 0xFF);
                byte g = (byte)((data.rgbResult >> 8) & 0xFF);
                byte b = (byte)((data.rgbResult >> 16) & 0xFF);
                picked = System.Windows.Media.Color.FromRgb(r, g, b);
                return true;
            }
            finally { handle.Free(); }
        }

        public static bool TrySetClipboardText(IntPtr ownerHwnd, string text, out string error)
        {
            error = null;
            string safe = text ?? "";
            int lastErr = 0;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (NativeMethods.OpenClipboard(ownerHwnd))
                {
                    IntPtr hGlobal = IntPtr.Zero;
                    try
                    {
                        if (!NativeMethods.EmptyClipboard())
                        {
                            lastErr = Marshal.GetLastWin32Error();
                            continue;
                        }
                        char[] chars = safe.ToCharArray();
                        int bytes = (chars.Length + 1) * 2;
                        hGlobal = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (UIntPtr)bytes);
                        if (hGlobal == IntPtr.Zero)
                        {
                            lastErr = Marshal.GetLastWin32Error();
                            continue;
                        }
                        IntPtr ptr = NativeMethods.GlobalLock(hGlobal);
                        if (ptr == IntPtr.Zero)
                        {
                            lastErr = Marshal.GetLastWin32Error();
                            NativeMethods.GlobalFree(hGlobal);
                            hGlobal = IntPtr.Zero;
                            continue;
                        }
                        try
                        {
                            if (chars.Length > 0) Marshal.Copy(chars, 0, ptr, chars.Length);
                            Marshal.WriteInt16(ptr, chars.Length * 2, 0);
                        }
                        finally
                        {
                            NativeMethods.GlobalUnlock(hGlobal);
                        }
                        if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, hGlobal) == IntPtr.Zero)
                        {
                            lastErr = Marshal.GetLastWin32Error();
                            NativeMethods.GlobalFree(hGlobal);
                            hGlobal = IntPtr.Zero;
                            continue;
                        }
                        // Ownership transferred to Windows clipboard on success.
                        hGlobal = IntPtr.Zero;
                        return true;
                    }
                    finally
                    {
                        NativeMethods.CloseClipboard();
                        if (hGlobal != IntPtr.Zero) NativeMethods.GlobalFree(hGlobal);
                    }
                }
                lastErr = Marshal.GetLastWin32Error();
                System.Threading.Thread.Sleep(15);
            }
            error = "Win32 clipboard error " + lastErr;
            return false;
        }

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true);
            }
            catch { }
            try
            {
                IntPtr proc = NativeMethods.GetCurrentProcess();
                if (!NativeMethods.EmptyWorkingSet(proc))
                    NativeMethods.SetProcessWorkingSetSizeEx(proc, new IntPtr(-1), new IntPtr(-1), 0);
            }
            catch
            {
                try
                {
                    IntPtr proc = NativeMethods.GetCurrentProcess();
                    NativeMethods.SetProcessWorkingSetSizeEx(proc, new IntPtr(-1), new IntPtr(-1), 0);
                }
                catch { }
            }
        }
    }

    public sealed class HidHandle : IDisposable
    {
        private static readonly int OverlappedSize = Marshal.SizeOf(typeof(NativeMethods.Overlapped));
        private readonly object ioGate = new object();
        private IntPtr handle;
        private IntPtr readEvent;
        private bool disposed;

        public string Path { get; private set; }
        public IntPtr HandleForQuery { get { return handle; } }

        private HidHandle(IntPtr h, IntPtr ev, string path)
        {
            handle = h;
            readEvent = ev;
            Path = path;
        }

        public static HidHandle Open(string path, bool readWrite, out string error)
        {
            return OpenAccess(path, readWrite ? (NativeMethods.GENERIC_READ | NativeMethods.GENERIC_WRITE) : 0, out error);
        }

        public static HidHandle OpenReadOnly(string path, out string error)
        {
            return OpenAccess(path, NativeMethods.GENERIC_READ, out error);
        }

        public static HidHandle OpenWriteOnly(string path, out string error)
        {
            return OpenAccess(path, NativeMethods.GENERIC_WRITE, out error);
        }

        private static HidHandle OpenAccess(string path, uint access, out string error)
        {
            error = null;
            IntPtr h = NativeMethods.CreateFileW(path, access,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero, NativeMethods.OPEN_EXISTING, NativeMethods.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h == IntPtr.Zero || h == new IntPtr(-1))
            {
                int e = Marshal.GetLastWin32Error();
                error = new Win32Exception(e).Message + " (" + e + ")";
                return null;
            }
            IntPtr ev = NativeMethods.CreateEventW(IntPtr.Zero, true, false, null);
            if (ev == IntPtr.Zero)
            {
                int e = Marshal.GetLastWin32Error();
                error = new Win32Exception(e).Message;
                NativeMethods.CloseHandle(h);
                return null;
            }
            return new HidHandle(h, ev, path);
        }

        public bool GetFeature(byte[] buffer) { return GetFeature(buffer, 900); }
        public bool GetFeature(byte[] buffer, int timeoutMs)
        {
            if (disposed) return false;
            int error;
            if (Ioctl(NativeMethods.IOCTL_HID_GET_FEATURE, null, 0, buffer, buffer.Length, timeoutMs, out error)) return true;
            if (error == NativeMethods.ERROR_INVALID_FUNCTION || error == NativeMethods.ERROR_NOT_SUPPORTED)
                return NativeMethods.HidD_GetFeature(handle, buffer, buffer.Length);
            return false;
        }

        public bool SetFeature(byte[] buffer) { return SetFeature(buffer, 900); }
        public bool SetFeature(byte[] buffer, int timeoutMs)
        {
            if (disposed) return false;
            int error;
            if (Ioctl(NativeMethods.IOCTL_HID_SET_FEATURE, buffer, buffer.Length, null, 0, timeoutMs, out error)) return true;
            if (error == NativeMethods.ERROR_INVALID_FUNCTION || error == NativeMethods.ERROR_NOT_SUPPORTED)
                return NativeMethods.HidD_SetFeature(handle, buffer, buffer.Length);
            return false;
        }

        public bool GetInputReport(byte[] buffer)
        {
            if (disposed) return false;
            int error;
            if (Ioctl(NativeMethods.IOCTL_HID_GET_INPUT_REPORT, null, 0, buffer, buffer.Length, 700, out error)) return true;
            if (error == NativeMethods.ERROR_INVALID_FUNCTION || error == NativeMethods.ERROR_NOT_SUPPORTED)
                return NativeMethods.HidD_GetInputReport(handle, buffer, buffer.Length);
            return false;
        }

        public bool SetOutputReport(byte[] buffer)
        {
            if (disposed) return false;
            int error;
            if (Ioctl(NativeMethods.IOCTL_HID_SET_OUTPUT_REPORT, buffer, buffer.Length, null, 0, 700, out error)) return true;
            if (error == NativeMethods.ERROR_INVALID_FUNCTION || error == NativeMethods.ERROR_NOT_SUPPORTED)
                return NativeMethods.HidD_SetOutputReport(handle, buffer, buffer.Length);
            return false;
        }

        private bool RunOverlapped(
            byte[] inBuffer, int inSize,
            byte[] outBuffer, int outSize,
            int timeoutMs,
            Func<IntPtr, IntPtr, IntPtr, bool> issue,
            out int transferred,
            out int error)
        {
            transferred = 0;
            error = 0;

            lock (ioGate)
            {
                if (disposed) return false;
                if (inBuffer == null || inSize <= 0) inSize = 0;
                else if (inSize > inBuffer.Length) inSize = inBuffer.Length;
                if (outBuffer == null || outSize <= 0) outSize = 0;
                else if (outSize > outBuffer.Length) outSize = outBuffer.Length;

                GCHandle inPin = default(GCHandle);
                GCHandle outPin = default(GCHandle);
                bool hasInPin = false;
                bool hasOutPin = false;
                IntPtr ovPtr = IntPtr.Zero;
                bool pending = false;
                bool kernelDone = true;

                try
                {
                    IntPtr inPtr = IntPtr.Zero;
                    IntPtr outPtr = IntPtr.Zero;
                    if (inSize > 0)
                    {
                        inPin = GCHandle.Alloc(inBuffer, GCHandleType.Pinned);
                        hasInPin = true;
                        inPtr = inPin.AddrOfPinnedObject();
                    }
                    if (outSize > 0)
                    {
                        if (object.ReferenceEquals(inBuffer, outBuffer) && hasInPin)
                        {
                            outPtr = inPtr;
                        }
                        else
                        {
                            outPin = GCHandle.Alloc(outBuffer, GCHandleType.Pinned);
                            hasOutPin = true;
                            outPtr = outPin.AddrOfPinnedObject();
                        }
                    }

                    ovPtr = Marshal.AllocHGlobal(OverlappedSize);
                    var ov = new NativeMethods.Overlapped();
                    ov.hEvent = readEvent;
                    Marshal.StructureToPtr(ov, ovPtr, false);
                    NativeMethods.ResetEvent(readEvent);

                    bool ok = issue(inPtr, outPtr, ovPtr);
                    if (ok)
                    {
                        if (!NativeMethods.GetOverlappedResult(handle, ovPtr, out transferred, true))
                        {
                            error = Marshal.GetLastWin32Error();
                            return false;
                        }
                        return true;
                    }

                    int e = Marshal.GetLastWin32Error();
                    if (e != NativeMethods.ERROR_IO_PENDING)
                    {
                        error = e;
                        return false;
                    }

                    pending = true;
                    kernelDone = false;

                    uint wait = NativeMethods.WaitForSingleObject(readEvent, (uint)Math.Max(1, timeoutMs));
                    if (wait != NativeMethods.WAIT_OBJECT_0)
                    {
                        NativeMethods.CancelIoEx(handle, ovPtr);
                        int ignored;
                        NativeMethods.GetOverlappedResult(handle, ovPtr, out ignored, true);
                        kernelDone = true;
                        error = NativeMethods.ERROR_TIMEOUT;
                        return false;
                    }

                    bool completed = NativeMethods.GetOverlappedResult(handle, ovPtr, out transferred, true);
                    kernelDone = true;
                    if (!completed)
                    {
                        error = Marshal.GetLastWin32Error();
                        return false;
                    }
                    return true;
                }
                finally
                {
                    if (pending && !kernelDone && ovPtr != IntPtr.Zero)
                    {
                        try
                        {
                            NativeMethods.CancelIoEx(handle, ovPtr);
                            int ignored;
                            NativeMethods.GetOverlappedResult(handle, ovPtr, out ignored, true);
                            kernelDone = true;
                        }
                        catch { }
                    }

                    // Only unpin and free once Windows has confirmed the IRP is no longer in flight.
                    if (kernelDone)
                    {
                        if (hasInPin) inPin.Free();
                        if (hasOutPin) outPin.Free();
                        if (ovPtr != IntPtr.Zero) Marshal.FreeHGlobal(ovPtr);
                    }
                }
            }
        }

        private bool Ioctl(uint code, byte[] inBuffer, int inSize, byte[] outBuffer, int outSize, int timeoutMs, out int error)
        {
            int bytes;
            int safeIn = inBuffer != null ? Math.Min(inSize, inBuffer.Length) : 0;
            int safeOut = outBuffer != null ? Math.Min(outSize, outBuffer.Length) : 0;
            return RunOverlapped(inBuffer, safeIn, outBuffer, safeOut, timeoutMs,
                (inPtr, outPtr, ovPtr) => NativeMethods.DeviceIoControlAsync(
                    handle, code, inPtr, safeIn, outPtr, safeOut, IntPtr.Zero, ovPtr),
                out bytes, out error);
        }

        public byte[] Read(int length, int timeoutMs)
        {
            if (disposed || length <= 0) return null;
            var buffer = new byte[length];
            int read;
            int error;
            if (!RunOverlapped(null, 0, buffer, length, timeoutMs,
                (inPtr, outPtr, ovPtr) => NativeMethods.ReadFile(handle, outPtr, length, IntPtr.Zero, ovPtr),
                out read, out error))
            {
                return null;
            }
            if (read <= 0) return null;
            if (read == length) return buffer;
            var trimmed = new byte[read];
            Buffer.BlockCopy(buffer, 0, trimmed, 0, read);
            return trimmed;
        }

        public bool Write(byte[] buffer, int timeoutMs)
        {
            if (disposed || buffer == null || buffer.Length == 0) return false;
            int length = buffer.Length;
            int written;
            int error;
            if (!RunOverlapped(buffer, length, null, 0, timeoutMs,
                (inPtr, outPtr, ovPtr) => NativeMethods.WriteFile(handle, inPtr, length, IntPtr.Zero, ovPtr),
                out written, out error))
            {
                return false;
            }
            return written > 0;
        }

        public void Dispose()
        {
            lock (ioGate)
            {
                if (disposed) return;
                disposed = true;
                if (handle != IntPtr.Zero && handle != new IntPtr(-1)) NativeMethods.CloseHandle(handle);
                if (readEvent != IntPtr.Zero) NativeMethods.CloseHandle(readEvent);
                handle = IntPtr.Zero;
                readEvent = IntPtr.Zero;
            }
        }
    }

    public static class HidEnumerator
    {
        public static List<HidInterfaceInfo> Enumerate()
        {
            var list = new List<HidInterfaceInfo>();
            Guid guid = NativeMethods.HidInterfaceGuid;
            IntPtr set = NativeMethods.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;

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

                    HidInterfaceInfo info = ReadInterface(set, ref did, propBuf, guidBuf, ref detailBuf, ref detailCap);
                    if (info != null) list.Add(info);
                }
            }
            finally
            {
                if (detailBuf != IntPtr.Zero) Marshal.FreeHGlobal(detailBuf);
                Marshal.FreeHGlobal(guidBuf);
                Marshal.FreeHGlobal(propBuf);
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return list;
        }

        private static HidInterfaceInfo ReadInterface(IntPtr set, ref NativeMethods.SpDeviceInterfaceData did,
            IntPtr propBuf, IntPtr guidBuf, ref IntPtr detailBuf, ref int detailCap)
        {
            uint required;
            NativeMethods.SetupDiGetDeviceInterfaceDetailW(set, ref did, IntPtr.Zero, 0, out required, IntPtr.Zero);
            if (required == 0) return null;

            if ((int)required > detailCap)
            {
                if (detailBuf != IntPtr.Zero) { Marshal.FreeHGlobal(detailBuf); detailBuf = IntPtr.Zero; }
                detailCap = (int)required;
                detailBuf = Marshal.AllocHGlobal(detailCap);
            }

            Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
            var devInfo = new NativeMethods.SpDevInfoData();
            devInfo.cbSize = Marshal.SizeOf(typeof(NativeMethods.SpDevInfoData));
            if (!NativeMethods.SetupDiGetDeviceInterfaceDetailW(set, ref did, detailBuf, required, out required, ref devInfo))
                return null;

            string path = Marshal.PtrToStringUni(new IntPtr(detailBuf.ToInt64() + 4));
            if (string.IsNullOrEmpty(path)) return null;

            var info = new HidInterfaceInfo();
            info.Path = path;
            info.FriendlyName = ReadStringProperty(set, ref devInfo, NativeMethods.KeyFriendlyName, propBuf);
            info.ContainerId = ReadGuidProperty(set, ref devInfo, NativeMethods.KeyContainerId, guidBuf);
            info.InstanceId = ReadStringProperty(set, ref devInfo, NativeMethods.KeyInstanceId, propBuf);
            if (string.IsNullOrEmpty(info.InstanceId)) info.InstanceId = GetInstanceId(devInfo.DevInst);
            info.InterfaceNumber = ParseInterfaceNumber(path);

            string openError;
            HidHandle handle = HidHandle.Open(path, false, out openError);
            info.Openable = handle != null;
            using (handle)
            {
                if (handle == null) { info.OpenError = openError; return info; }
                var attrs = new NativeMethods.HidAttributes();
                attrs.Size = Marshal.SizeOf(typeof(NativeMethods.HidAttributes));
                if (NativeMethods.HidD_GetAttributes(handle.HandleForQuery, ref attrs))
                {
                    info.Vid = attrs.VendorID;
                    info.Pid = attrs.ProductID;
                    info.Version = attrs.VersionNumber;
                }
                info.Product = GetHidString(handle.HandleForQuery, true);
                info.Manufacturer = GetHidString(handle.HandleForQuery, false);
                info.Serial = GetHidSerial(handle.HandleForQuery);
                ReadCaps(handle.HandleForQuery, info);
            }
            return info;
        }

        private static int ParseInterfaceNumber(string path)
        {
            string p = path.ToLowerInvariant();
            int i = p.IndexOf("mi_");
            if (i < 0 || i + 5 > p.Length) return -1;
            int value;
            if (int.TryParse(p.Substring(i + 3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)) return value;
            return -1;
        }

        private static string GetHidString(IntPtr handle, bool product)
        {
            var sb = new StringBuilder(256);
            bool ok = product
                ? NativeMethods.HidD_GetProductString(handle, sb, 512)
                : NativeMethods.HidD_GetManufacturerString(handle, sb, 512);
            return ok ? sb.ToString().Trim() : "";
        }

        private static string GetHidSerial(IntPtr handle)
        {
            var sb = new StringBuilder(256);
            return NativeMethods.HidD_GetSerialNumberString(handle, sb, 512) ? sb.ToString().Trim() : "";
        }

        private static void ReadCaps(IntPtr handle, HidInterfaceInfo info)
        {
            IntPtr preparsed;
            if (!NativeMethods.HidD_GetPreparsedData(handle, out preparsed)) return;
            try
            {
                HidCaps caps;
                if (NativeMethods.HidP_GetCaps(preparsed, out caps) < 0) return;
                info.Usage = caps.Usage;
                info.UsagePage = caps.UsagePage;
                info.InputLength = caps.InputReportByteLength;
                info.OutputLength = caps.OutputReportByteLength;
                info.FeatureLength = caps.FeatureReportByteLength;
                ReadValueCaps(preparsed, 0, caps.NumberInputValueCaps, info.ValueCaps);
                ReadValueCaps(preparsed, 2, caps.NumberFeatureValueCaps, info.ValueCaps);
            }
            finally { NativeMethods.HidD_FreePreparsedData(preparsed); }
        }

        private static void ReadValueCaps(IntPtr preparsed, int reportType, ushort expectedCount, List<HidValueCap> output)
        {
            if (expectedCount == 0) return;
            int structSize = Marshal.SizeOf(typeof(NativeMethods.HidpValueCaps));
            IntPtr buffer = Marshal.AllocHGlobal(structSize * expectedCount);
            try
            {
                ushort length = expectedCount;
                int status = NativeMethods.HidP_GetValueCaps(reportType, buffer, ref length, preparsed);
                if (status < 0) return;
                for (int i = 0; i < length; i++)
                {
                    IntPtr item = new IntPtr(buffer.ToInt64() + i * structSize);
                    NativeMethods.HidpValueCaps caps = (NativeMethods.HidpValueCaps)Marshal.PtrToStructure(item, typeof(NativeMethods.HidpValueCaps));
                    var value = new HidValueCap();
                    value.ReportType = reportType == 0 ? HidReportType.Input : HidReportType.Feature;
                    value.UsagePage = caps.UsagePage;
                    value.Usage = caps.IsRange != 0 ? caps.Union.UsageMin : caps.Union.Usage;
                    value.UsageMax = caps.IsRange != 0 ? caps.Union.UsageMax : caps.Union.Usage;
                    value.ReportId = caps.ReportID;
                    value.BitOffset = caps.BitField;
                    value.BitSize = caps.BitSize;
                    value.ReportCount = caps.ReportCount;
                    value.LogicalMin = caps.LogicalMin;
                    value.LogicalMax = caps.LogicalMax;
                    value.Units = caps.Units;
                    value.UnitExponent = caps.UnitsExp;
                    value.LinkCollection = caps.LinkCollection;
                    output.Add(value);
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static string GetInstanceId(int devInst)
        {
            var sb = new StringBuilder(512);
            return NativeMethods.CM_Get_Device_IDW((uint)devInst, sb, sb.Capacity, 0) == 0 ? sb.ToString() : "";
        }

        internal static string ReadStringProperty(IntPtr set, ref NativeMethods.SpDevInfoData devInfo, NativeMethods.DevPropKey key, IntPtr buffer)
        {
            uint type, required;
            if (!NativeMethods.SetupDiGetDevicePropertyW(set, ref devInfo, ref key, out type, buffer, 2048, out required, 0))
                return "";
            if (type != 18) return "";
            return Marshal.PtrToStringUni(buffer) ?? "";
        }

        internal static string ReadGuidProperty(IntPtr set, ref NativeMethods.SpDevInfoData devInfo, NativeMethods.DevPropKey key, IntPtr buffer)
        {
            uint type, required;
            if (!NativeMethods.SetupDiGetDevicePropertyW(set, ref devInfo, ref key, out type, buffer, 32, out required, 0))
                return "";
            if (type != 13) return "";
            Guid g = (Guid)Marshal.PtrToStructure(buffer, typeof(Guid));
            return g.ToString();
        }

        public static List<BluetoothBatteryInfo> EnumerateBluetoothBattery()
        {
            var result = new List<BluetoothBatteryInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Guid guid = NativeMethods.BluetoothClassGuid;
            IntPtr set = NativeMethods.SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero, NativeMethods.DIGCF_PRESENT);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return result;

            IntPtr propBuf = Marshal.AllocHGlobal(2048);
            IntPtr guidBuf = Marshal.AllocHGlobal(32);
            IntPtr batteryBuf = Marshal.AllocHGlobal(64);
            try
            {
                uint index = 0;
                while (true)
                {
                    var devInfo = new NativeMethods.SpDevInfoData();
                    devInfo.cbSize = Marshal.SizeOf(typeof(NativeMethods.SpDevInfoData));
                    if (!NativeMethods.SetupDiEnumDeviceInfo(set, index, ref devInfo)) break;
                    index++;

                    int percent;
                    if (!TryGetBattery(set, ref devInfo, batteryBuf, out percent)) continue;
                    if (percent <= 0 || percent > 100) continue;

                    string name = ReadStringProperty(set, ref devInfo, NativeMethods.KeyFriendlyName, propBuf);
                    string container = ReadGuidProperty(set, ref devInfo, NativeMethods.KeyContainerId, guidBuf);
                    string instance = ReadStringProperty(set, ref devInfo, NativeMethods.KeyInstanceId, propBuf);
                    if (string.IsNullOrEmpty(instance)) instance = GetInstanceId(devInfo.DevInst);

                    string key = string.IsNullOrEmpty(container) ? instance : container;
                    if (!string.IsNullOrEmpty(key) && !seen.Add(key)) continue;

                    var info = new BluetoothBatteryInfo();
                    info.Name = string.IsNullOrEmpty(name) ? "蓝牙设备" : name;
                    info.Percent = percent;
                    info.ContainerId = container;
                    info.InstanceId = instance;
                    info.Source = "Windows 蓝牙电量";
                    info.Kind = L10n.KindFromName(name);
                    if (info.Kind == DeviceKind.Other)
                    {
                        string lower = (instance ?? "").ToLowerInvariant();
                        if (lower.Contains("audio") || lower.Contains("a2dp") || lower.Contains("hfp")) info.Kind = DeviceKind.Headset;
                    }
                    result.Add(info);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(batteryBuf);
                Marshal.FreeHGlobal(guidBuf);
                Marshal.FreeHGlobal(propBuf);
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return result;
        }

        private static readonly NativeMethods.DevPropKey[] BluetoothBatteryKeys = new NativeMethods.DevPropKey[]
        {
            NativeMethods.KeyBluetoothBattery,
            NativeMethods.KeyBluetoothBattery2
        };

        private static bool TryGetBattery(IntPtr set, ref NativeMethods.SpDevInfoData devInfo, IntPtr buffer, out int percent)
        {
            percent = -1;
            foreach (NativeMethods.DevPropKey stored in BluetoothBatteryKeys)
            {
                NativeMethods.DevPropKey key = stored;
                uint type, required;
                if (!NativeMethods.SetupDiGetDevicePropertyW(set, ref devInfo, ref key, out type, buffer, 64, out required, 0))
                    continue;
                if (type == 17) { percent = Marshal.ReadByte(buffer); return true; }
                if (type == 19 || type == 7)
                {
                    percent = Marshal.ReadInt32(buffer);
                    if (percent >= 0 && percent <= 100) return true;
                    continue;
                }
                if (type == 18)
                {
                    string text = Marshal.PtrToStringUni(buffer) ?? "";
                    int value;
                    if (int.TryParse(text.TrimEnd('%', ' '), out value)) { percent = value; return true; }
                }
            }
            return false;
        }

        public static void SetTitleBarTheme(IntPtr hwnd, bool dark)
        {
            SetTitleBarTheme(hwnd, dark, dark ? 0x0018191A : 0x00F7F5F4, dark ? 0x00EFF2F4 : 0x00201B18, dark ? 0x002D3033 : 0x00EBE7E5);
        }

        public static void SetTitleBarTheme(IntPtr hwnd, bool dark, int captionBgr, int captionTextBgr)
        {
            SetTitleBarTheme(hwnd, dark, captionBgr, captionTextBgr, dark ? 0x002D3033 : 0x00EBE7E5);
        }

        public static void SetTitleBarTheme(IntPtr hwnd, bool dark, int captionBgr, int captionTextBgr, int borderBgr)
        {
            try
            {
                try { NativeMethods.SetWindowTheme(hwnd, dark ? "DarkMode_Explorer" : "Explorer", IntPtr.Zero); }
                catch { }

                int enabled = dark ? 1 : 0;
                int hr1 = NativeMethods.DwmSetWindowAttribute(hwnd, 20, ref enabled, 4);
                int hr2 = NativeMethods.DwmSetWindowAttribute(hwnd, 19, ref enabled, 4);
                int rounded = 2; // DWMWCP_ROUND (Win11 native 8px rounded corners + DWM drop shadow)
                int hr3 = NativeMethods.DwmSetWindowAttribute(hwnd, 33, ref rounded, 4);

                int border = borderBgr;
                int hrBorder = NativeMethods.DwmSetWindowAttribute(hwnd, 34, ref border, 4);

                int caption = captionBgr;
                int captionText = captionTextBgr;
                int hr4 = NativeMethods.DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
                int hr5 = NativeMethods.DwmSetWindowAttribute(hwnd, 36, ref captionText, 4);

                Log.Debug("DWM title dark=" + dark + " hwnd=0x" + hwnd.ToString("X") + " hr=" + hr1 + "/" + hr2 + " round=" + hr3
                    + " border=" + hrBorder + " cap=" + hr4 + "/" + hr5);
            }
            catch (Exception ex)
            {
                Log.Debug("DWM title failed: " + ex.Message);
            }
        }
    }
}
