using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing = System.Drawing;

namespace DeskVolt
{
    internal sealed class TaskbarSnapshot
    {
        public IntPtr TaskbarHandle;
        public bool Found;
        public bool Visible;
        public bool Centered;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int StartLeft;
        public int TrayLeft;
        public int RightBound;
        public string Reason;

        public int FreeLeft
        {
            get { return StartLeft - Left; }
        }

        public bool IsHorizontal
        {
            get { return (Right - Left) > (Bottom - Top) * 3; }
        }
    }

    internal sealed class TaskbarPlacement
    {
        public bool CanShow;
        public int ScreenX;
        public string StatusText;
        public string HideReason;
    }

    internal static class TaskbarLayout
    {
        internal const int PositionAuto = 0;
        internal const int PositionLeft = 1;
        internal const int PositionRight = 2;
        internal const int StyleName = 0;
        internal const int StyleRing = 1;
        internal const int BackgroundHighContrast = 0;
        internal const int BackgroundTheme = 1;
        internal const int BackgroundTransparent = 2;

        internal static int ResolveBackgroundSetting(object backgroundValue, object legacyHighContrastValue)
        {
            if (backgroundValue is int)
            {
                int bg = (int)backgroundValue;
                if (bg >= BackgroundHighContrast && bg <= BackgroundTransparent) return bg;
            }
            if (legacyHighContrastValue is int)
            {
                return (int)legacyHighContrastValue != 0 ? BackgroundHighContrast : BackgroundTheme;
            }
            return BackgroundHighContrast;
        }

        internal static TaskbarPlacement Plan(TaskbarSnapshot snapshot, int widgetWidthPx)
        {
            return Plan(snapshot, widgetWidthPx, PositionAuto);
        }

        internal static TaskbarPlacement Plan(TaskbarSnapshot snapshot, int widgetWidthPx, int position)
        {
            var plan = new TaskbarPlacement();
            if (snapshot == null || !snapshot.Found || !snapshot.Visible)
            {
                plan.HideReason = snapshot != null && !string.IsNullOrEmpty(snapshot.Reason)
                    ? snapshot.Reason : "任务栏不可见";
                return plan;
            }
            if (!snapshot.IsHorizontal)
            {
                plan.HideReason = "竖向任务栏，已隐藏";
                return plan;
            }

            int barWidth = snapshot.Right - snapshot.Left;
            int rightLimit = snapshot.RightBound > 0 ? snapshot.RightBound : snapshot.TrayLeft;
            if (rightLimit <= 0 || rightLimit > snapshot.Right) rightLimit = snapshot.Right;

            int leftAvail = snapshot.FreeLeft - 16;
            bool canLeft = snapshot.Centered && leftAvail >= widgetWidthPx;

            int minRightStart = snapshot.Left + (int)Math.Round(barWidth * 0.52);
            int rightAvail = rightLimit - minRightStart - 16;
            bool canRight = rightAvail >= widgetWidthPx && rightLimit - widgetWidthPx - 8 >= snapshot.Left + 8;

            if (position == PositionRight)
            {
                if (canRight)
                {
                    plan.CanShow = true;
                    plan.ScreenX = rightLimit - widgetWidthPx - 8;
                    plan.StatusText = "已显示：任务栏右侧";
                    return plan;
                }
                if (canLeft)
                {
                    plan.CanShow = true;
                    plan.ScreenX = snapshot.Left + 8;
                    plan.StatusText = "已显示：任务栏左侧";
                    return plan;
                }
            }
            else
            {
                if (canLeft)
                {
                    plan.CanShow = true;
                    plan.ScreenX = snapshot.Left + 8;
                    plan.StatusText = "已显示：任务栏左侧";
                    return plan;
                }
                if (canRight)
                {
                    plan.CanShow = true;
                    plan.ScreenX = rightLimit - widgetWidthPx - 8;
                    plan.StatusText = "已显示：任务栏右侧";
                    return plan;
                }
            }

            plan.HideReason = snapshot.Centered ? "任务栏空间不足" : "右侧空间不足";
            return plan;
        }
    }

    internal static class TaskbarGeometry
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int count);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public static TaskbarSnapshot Get()
        {
            var snapshot = new TaskbarSnapshot();
            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar == IntPtr.Zero)
            {
                snapshot.Reason = "任务栏不可见";
                return snapshot;
            }
            snapshot.TaskbarHandle = taskbar;
            snapshot.Found = true;
            if (!IsWindowVisible(taskbar))
            {
                snapshot.Reason = "任务栏不可见";
                return snapshot;
            }

            RECT rect;
            if (!GetWindowRect(taskbar, out rect))
            {
                snapshot.Reason = "任务栏不可见";
                return snapshot;
            }
            snapshot.Left = rect.Left;
            snapshot.Top = rect.Top;
            snapshot.Right = rect.Right;
            snapshot.Bottom = rect.Bottom;
            if (snapshot.Right - snapshot.Left < 100 || snapshot.Bottom - snapshot.Top < 20)
            {
                snapshot.Reason = "任务栏不可见";
                return snapshot;
            }

            Drawing.Rectangle bounds = Win32Helper.GetMonitorBoundsFromWindow(taskbar);
            if (IsFullscreenForeground())
            {
                snapshot.Reason = "全屏应用";
                return snapshot;
            }
            if (snapshot.Top >= bounds.Bottom - 4)
            {
                snapshot.Reason = "任务栏自动隐藏";
                return snapshot;
            }

            snapshot.Centered = ReadCentered();
            IntPtr start = FindWindowEx(taskbar, IntPtr.Zero, "Start", null);
            RECT startRect;
            if (start != IntPtr.Zero && GetWindowRect(start, out startRect))
                snapshot.StartLeft = startRect.Left;
            else
                snapshot.StartLeft = snapshot.Left + (snapshot.Right - snapshot.Left) / 3;

            IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            RECT trayRect;
            snapshot.TrayLeft = tray != IntPtr.Zero && GetWindowRect(tray, out trayRect)
                ? trayRect.Left
                : snapshot.Right;
            snapshot.RightBound = FindRightBound(taskbar, snapshot);

            snapshot.Visible = true;
            return snapshot;
        }

        private static int FindRightBound(IntPtr taskbar, TaskbarSnapshot snapshot)
        {
            int limit = snapshot.TrayLeft > 0 ? snapshot.TrayLeft : snapshot.Right;
            int barWidth = snapshot.Right - snapshot.Left;
            if (barWidth <= 0) return limit;
            int midpoint = snapshot.Left + barWidth / 2;
            IntPtr child = IntPtr.Zero;
            for (int i = 0; i < 64; i++)
            {
                child = FindWindowEx(taskbar, child, null, null);
                if (child == IntPtr.Zero) break;
                if (!IsWindowVisible(child)) continue;
                var cls = new System.Text.StringBuilder(64);
                if (GetClassName(child, cls, cls.Capacity) <= 0) continue;
                string name = cls.ToString();
                if (name.Equals("ReBarWindow32", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("DesktopWindowXamlSource", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Windows.UI.Composition.DesktopWindowContentBridge", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("HwndWrapper[", StringComparison.OrdinalIgnoreCase))
                    continue;
                RECT r;
                if (!GetWindowRect(child, out r)) continue;
                int w = r.Right - r.Left;
                if (w <= 0 || w > barWidth / 3) continue;
                if (r.Left >= midpoint && r.Left < limit && r.Right <= snapshot.Right + 2)
                    limit = r.Left;
            }
            return limit;
        }

        public static bool IsFullscreenForeground()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero) return false;

            var className = new System.Text.StringBuilder(128);
            if (GetClassName(foreground, className, className.Capacity) > 0)
            {
                string name = className.ToString();
                if (name.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("WorkerW", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("XamlExplorerHostIslandWindow", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Xaml_WindowedPopupClass", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Shell_InputSwitchTopLevelWindow", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("LauncherTipWnd", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("ForegroundStaging", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            RECT rect;
            if (!GetWindowRect(foreground, out rect)) return false;
            // Use the foreground monitor and geometry, independently of the
            // overlay/taskbar Z-order. Borderless games count as fullscreen.
            return CoversScreen(Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom),
                Win32Helper.GetMonitorBoundsFromWindow(foreground));
        }

        internal static bool CoversScreen(Drawing.Rectangle frame, Drawing.Rectangle bounds)
        {
            return frame.Width > 0 && frame.Height > 0 &&
                frame.Left <= bounds.Left + 2 && frame.Top <= bounds.Top + 2 &&
                frame.Right >= bounds.Right - 2 && frame.Bottom >= bounds.Bottom - 2;
        }

        private static bool centeredLoaded;
        private static bool cachedCentered = true;
        private static bool taskbarLightLoaded;
        private static bool cachedTaskbarLight;

        public static void InvalidateSettingsCache()
        {
            centeredLoaded = false;
            taskbarLightLoaded = false;
        }

        public static bool IsSystemTaskbarLight()
        {
            if (taskbarLightLoaded) return cachedTaskbarLight;
            bool light = false;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("SystemUsesLightTheme");
                        if (value is int) light = (int)value != 0;
                    }
                }
            }
            catch
            {
            }
            cachedTaskbarLight = light;
            taskbarLightLoaded = true;
            return light;
        }

        private static bool IsWindows11OrLater()
        {
            try
            {
                Version version = Environment.OSVersion.Version;
                return version.Major > 10 || (version.Major == 10 && version.Build >= 22000);
            }
            catch
            {
                return false;
            }
        }

        private static bool ReadCentered()
        {
            if (centeredLoaded) return cachedCentered;
            if (!IsWindows11OrLater())
            {
                cachedCentered = false;
                centeredLoaded = true;
                return false;
            }
            bool centered = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("TaskbarAl");
                        if (value is int) centered = (int)value != 0;
                    }
                }
            }
            catch
            {
            }
            cachedCentered = centered;
            centeredLoaded = true;
            return centered;
        }

        public static double DpiScale
        {
            get
            {
                try
                {
                    uint dpi = GetDpiForSystem();
                    if (dpi > 0) return dpi / 96.0;
                }
                catch
                {
                }
                return 1.0;
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();
    }

    /// <summary>
    /// Display-only overlay for the empty part of a centered Windows 11
    /// taskbar. It never injects into Explorer and is click-through.
    /// </summary>
    public sealed class TaskbarWidgetController : IDisposable
    {
        private const int SwpNoMove = 0x0002;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoActivate = 0x0010;
        private const int SwpNoOwnerZOrder = 0x0200;
        private const int SwpNoZOrder = 0x0004;
        private const int GwlExStyle = -20;
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExNoParentNotify = 0x00000004;
        private const int WsExLayered = 0x00080000;
        private const int WsChild = 0x40000000;
        private const uint GwHwndPrev = 3;
        private const uint EventSystemForeground = 0x0003;
        private const uint EventObjectCreate = 0x8000;
        private const uint EventObjectShow = 0x8002;
        private const uint EventObjectHide = 0x8003;
        private const uint WineventOutofcontext = 0x0000;

        private delegate void WinEventDelegate(IntPtr hook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint thread, uint time);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module,
            WinEventDelegate callback, uint processId, uint threadId, uint flags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, int flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDpiAwarenessContext();

        [DllImport("user32.dll")]
        private static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder text, int count);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        private static readonly SolidColorBrush HcBackground = FrozenBrush(0x0E, 0x13, 0x18);
        private static readonly SolidColorBrush HcBorder = FrozenBrush(0x2B, 0x36, 0x40);
        private static readonly SolidColorBrush HcDivider = FrozenBrush(0x33, 0x3E, 0x49);
        private static readonly SolidColorBrush HcNameForeground = FrozenBrush(0xE8, 0xED, 0xF2);
        private static readonly SolidColorBrush DarkRingTrack = FrozenBrush(0x45, 0x52, 0x61);
        private static readonly SolidColorBrush LightRingTrack = FrozenBrush(0xC7, 0xCF, 0xDA);
        private static readonly SolidColorBrush LightForeground = FrozenBrush(0x1F, 0x29, 0x37);
        private static readonly SolidColorBrush DarkTransparentDivider = FrozenBrush(0x4A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush LightTransparentDivider = FrozenBrush(0x3D, 0x0F, 0x17, 0x2A);

        private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
        {
            return FrozenBrush(0xFF, r, g, b);
        }

        private static SolidColorBrush FrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly Action<string> statusChanged;
        private readonly DispatcherTimer timer;
        private readonly DispatcherTimer hideTimer;
        private readonly DispatcherTimer previewTimer;
        private readonly WinEventDelegate winEventProc;
        private readonly WinEventDelegate previewEventProc;
        private readonly Dispatcher dispatcher;
        private IntPtr winEventHook;
        private IntPtr previewEventHook;
        private uint previewProcessId;
        private List<DeviceReading> readings = new List<DeviceReading>();
        private Window window;
        private HwndSource childSource;
        private IntPtr childParent;
        private IntPtr failedChildParent;
        private IntPtr fallbackParent;
        private int childX = int.MinValue;
        private int childY = int.MinValue;
        private int childWidth;
        private int childHeight;
        private const double WidgetHeight = 26;
        private int mode;
        private int position;
        private int style;
        private int background;
        private bool allDevicesHidden;
        private bool contentDirty = true;
        private string lastContentSignature;
        private double contentWidth;
        private bool disposed;
        private string lastStatus;
        private Color normalColor = Color.FromRgb(0x4A, 0xDE, 0x80);
        private Color warnColor = Color.FromRgb(0xFB, 0xBF, 0x24);
        private Color dangerColor = Color.FromRgb(0xF8, 0x71, 0x71);

        public TaskbarWidgetController(Action<string> statusChanged)
        {
            this.statusChanged = statusChanged;
            dispatcher = Dispatcher.CurrentDispatcher;
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(3);
            timer.Tick += (s, e) => Refresh();

            hideTimer = new DispatcherTimer();
            hideTimer.Interval = TimeSpan.FromMilliseconds(450);
            hideTimer.Tick += (s, e) =>
            {
                hideTimer.Stop();
                if (!disposed)
                {
                    try { RefreshInternal(true); }
                    catch (Exception ex) { Log.Debug("Taskbar hide refresh failed: " + ex.Message); }
                }
            };

            // Explorer can reorder the taskbar just after creating its preview.
            // One short follow-up catches that final order without continuous polling.
            previewTimer = new DispatcherTimer();
            previewTimer.Interval = TimeSpan.FromMilliseconds(16);
            previewTimer.Tick += (s, e) =>
            {
                previewTimer.Stop();
                if (!disposed && mode != 0) Refresh();
            };

            winEventProc = OnForegroundChanged;
            previewEventProc = OnTaskbarPreviewChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        private void EnsureForegroundHook()
        {
            if (disposed || winEventHook != IntPtr.Zero) return;
            try
            {
                winEventHook = SetWinEventHook(EventSystemForeground, EventSystemForeground,
                    IntPtr.Zero, winEventProc, 0, 0, WineventOutofcontext);
            }
            catch
            {
                winEventHook = IntPtr.Zero;
            }
        }

        private void StopForegroundHook()
        {
            if (winEventHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(winEventHook); } catch { }
                winEventHook = IntPtr.Zero;
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            ScheduleSystemRefresh();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            ScheduleSystemRefresh();
        }

        private void ScheduleSystemRefresh()
        {
            if (disposed) return;
            try
            {
                Action action = () =>
                {
                    if (disposed) return;
                    TaskbarGeometry.InvalidateSettingsCache();
                    if (mode != 0) Refresh();
                };
                if (dispatcher.CheckAccess()) action();
                else dispatcher.BeginInvoke(action);
            }
            catch
            {
            }
        }

        private string BuildContentSignature(List<DeviceReading> data)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(style).Append('|')
              .Append(background).Append('|')
              .Append(IsLightSurface() ? '1' : '0').Append('|')
              .Append(ThemeManager.IsDark ? '1' : '0').Append('|')
              .Append((int)ThemeManager.Accent).Append('|')
              .Append(normalColor.ToString()).Append('|')
              .Append(warnColor.ToString()).Append('|')
              .Append(dangerColor.ToString());
            if (data != null && data.Count > 0)
            {
                int count = Math.Min(data.Count, 3);
                List<DeviceReading> ordered = DevicePriority.Sort(data).Take(count).ToList();
                for (int i = 0; i < ordered.Count; i++)
                {
                    DeviceReading r = ordered[i];
                    sb.Append(';').Append((int)r.Kind).Append(':')
                      .Append(ShortTaskbarName(r.Name ?? ""))
                      .Append('=').Append(r.Percent.HasValue ? r.Percent.Value.ToString() : "n")
                      .Append(r.FromCache ? "~" : "")
                      .Append(r.Charging ? "+" : "");
                }
            }
            return sb.ToString();
        }

        private void MarkDirtyIfChanged()
        {
            string signature = BuildContentSignature(readings);
            if (!string.Equals(signature, lastContentSignature, StringComparison.Ordinal))
            {
                contentDirty = true;
            }
        }

        public void SetMode(int value)
        {
            mode = value;
            contentDirty = true;
            if (mode == 0)
            {
                timer.Stop();
                hideTimer.Stop();
                previewTimer.Stop();
                StopPreviewHook();
                StopForegroundHook();
                HideWindow();
                Report("已关闭");
                return;
            }
            EnsureForegroundHook();
            timer.Start();
            Refresh();
        }

        public void SetColors(Color normal, Color warn, Color danger)
        {
            normalColor = normal;
            warnColor = warn;
            dangerColor = danger;
            MarkDirtyIfChanged();
            if (mode != 0) Refresh();
        }

        public void SetStyle(int value)
        {
            int clamped = (value == TaskbarLayout.StyleRing)
                ? TaskbarLayout.StyleRing
                : TaskbarLayout.StyleName;
            if (style == clamped) return;
            style = clamped;
            MarkDirtyIfChanged();
            if (mode != 0) Refresh();
        }

        public void SetBackground(int value)
        {
            int clamped = (value >= TaskbarLayout.BackgroundHighContrast && value <= TaskbarLayout.BackgroundTransparent)
                ? value
                : TaskbarLayout.BackgroundHighContrast;
            if (background == clamped) return;
            background = clamped;
            MarkDirtyIfChanged();
            if (mode != 0) Refresh();
        }

        public void SetHighContrast(bool enabled)
        {
            SetBackground(enabled ? TaskbarLayout.BackgroundHighContrast : TaskbarLayout.BackgroundTheme);
        }

        public void SetPosition(int value)
        {
            int clamped = (value >= TaskbarLayout.PositionAuto && value <= TaskbarLayout.PositionRight)
                ? value
                : TaskbarLayout.PositionAuto;
            if (position == clamped) return;
            position = clamped;
            if (mode != 0) Refresh();
        }

        public void Update(List<DeviceReading> newReadings)
        {
            bool hasCandidates = TaskbarVisibility.HasOnlineCandidates(newReadings);
            readings = TaskbarVisibility.Filter(newReadings);
            allDevicesHidden = hasCandidates && readings.Count == 0;
            MarkDirtyIfChanged();
            if (mode != 0) Refresh();
        }

        public void RefreshTheme()
        {
            TaskbarGeometry.InvalidateSettingsCache();
            MarkDirtyIfChanged();
            if (mode != 0) Refresh();
        }

        public void OnMainWindowHidden()
        {
            if (disposed || mode == 0) return;
            Refresh();
        }

        public void Refresh()
        {
            try
            {
                RefreshInternal(false);
            }
            catch (Exception ex)
            {
                Log.Debug("Taskbar refresh failed: " + ex.Message);
                if (childSource != null)
                {
                    IntPtr failedParent = childParent;
                    FailChild(failedParent, "unexpected child error: " + ex.Message);
                    try { RefreshInternal(false); return; }
                    catch (Exception fallbackError) { Log.Debug("Taskbar fallback refresh failed: " + fallbackError.Message); }
                }
                try { HideWindow(); } catch { }
            }
        }

        private void RefreshInternal(bool forceHide)
        {
            if (disposed || mode == 0)
            {
                hideTimer.Stop();
                HideWindow();
                return;
            }

            TaskbarSnapshot snapshot = TaskbarGeometry.Get();
            // The preview hook is not needed while a fullscreen app is active.
            if (snapshot.Reason == "全屏应用")
            {
                previewTimer.Stop();
                StopPreviewHook();
            }
            if (!snapshot.Found || !snapshot.Visible)
            {
                HandleHidden(snapshot.Reason ?? "任务栏不可见", forceHide);
                return;
            }
            if (!snapshot.IsHorizontal)
            {
                HandleHidden("竖向任务栏，已隐藏", forceHide);
                return;
            }
            if (readings.Count == 0)
            {
                HandleHidden(allDevicesHidden ? "已隐藏全部设备" : "未发现设备", forceHide);
                return;
            }

            if (childSource != null && (childParent != snapshot.TaskbarHandle ||
                childSource.IsDisposed || !IsWindow(childSource.Handle) ||
                GetParent(childSource.Handle) != snapshot.TaskbarHandle))
                DisposeChild();

            if (failedChildParent != IntPtr.Zero && failedChildParent != snapshot.TaskbarHandle)
            {
                failedChildParent = IntPtr.Zero;
                if (window != null)
                {
                    try { window.Close(); } catch { }
                    window = null;
                    fallbackParent = IntPtr.Zero;
                }
            }
            if (childSource == null && window == null && failedChildParent != snapshot.TaskbarHandle)
                TryCreateChild(snapshot.TaskbarHandle);
            if (childSource == null && window == null)
            {
                CreateWindow();
                contentDirty = true;
            }
            if (childSource != null)
            {
                previewTimer.Stop();
                StopPreviewHook();
            }
            else UpdatePreviewHook(snapshot.TaskbarHandle);
            if (contentDirty)
            {
                UIElement content = BuildContent(readings);
                content.IsHitTestVisible = false;
                content.Measure(new Size(double.PositiveInfinity, WidgetHeight));
                contentWidth = Math.Ceiling(content.DesiredSize.Width) + 2;
                if (childSource != null) childSource.RootVisual = content;
                else window.Content = content;
                lastContentSignature = BuildContentSignature(readings);
                contentDirty = false;
            }

            double scale = TaskbarGeometry.DpiScale;
            if (childSource != null)
            {
                uint childDpi = WindowDpi(childSource.Handle);
                uint parentDpi = WindowDpi(snapshot.TaskbarHandle);
                if (childDpi == 0 || parentDpi == 0 || childDpi != parentDpi ||
                    !HasCompatibleDpi(snapshot.TaskbarHandle))
                {
                    FailChild(snapshot.TaskbarHandle, "DPI context unavailable or changed");
                    RefreshInternal(forceHide);
                    return;
                }
                scale = childDpi / 96.0;
            }
            int widgetWidthPx = (int)Math.Ceiling(contentWidth * scale);
            TaskbarPlacement placement = TaskbarLayout.Plan(snapshot, widgetWidthPx, position);
            if (!placement.CanShow)
            {
                HandleHidden(placement.HideReason ?? "任务栏空间不足", forceHide);
                return;
            }

            hideTimer.Stop();
            if (childSource != null)
            {
                POINT childPos = new POINT();
                childPos.X = placement.ScreenX;
                childPos.Y = snapshot.Top + (int)Math.Round((snapshot.Bottom - snapshot.Top - WidgetHeight * scale) / 2);
                int width = widgetWidthPx;
                int height = (int)Math.Ceiling(WidgetHeight * scale);
                if (!ScreenToClient(snapshot.TaskbarHandle, ref childPos) || width <= 0 || height <= 0 ||
                    ((childPos.X != childX || childPos.Y != childY || width != childWidth || height != childHeight) &&
                    !SetWindowPos(childSource.Handle, IntPtr.Zero, childPos.X, childPos.Y, width, height,
                        SwpNoZOrder | SwpNoActivate | SwpNoOwnerZOrder)))
                {
                    FailChild(snapshot.TaskbarHandle, "positioning failed");
                    RefreshInternal(forceHide);
                    return;
                }
                childX = childPos.X; childY = childPos.Y; childWidth = width; childHeight = height;
                if (!IsWindowVisible(childSource.Handle))
                {
                    // The taskbar's XAML bridge can cover a newly created child.
                    // Raise only our child among its siblings once when shown.
                    if (!SetWindowPos(childSource.Handle, IntPtr.Zero, 0, 0, 0, 0,
                        SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder))
                    {
                        FailChild(snapshot.TaskbarHandle, "child ordering failed");
                        RefreshInternal(forceHide);
                        return;
                    }
                    ShowWindow(childSource.Handle, 8); // SW_SHOWNA
                }
                Report(placement.StatusText);
                return;
            }

            if (window.IsVisible && fallbackParent != snapshot.TaskbarHandle) window.Hide();
            window.Width = contentWidth;
            window.Left = placement.ScreenX / scale;
            window.Top = (snapshot.Top + (snapshot.Bottom - snapshot.Top - window.Height * scale) / 2) / scale;
            bool showing = !window.IsVisible;
            if (showing) window.Show();
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (showing && handle != IntPtr.Zero)
            {
                long style = GetWindowLongPtr(handle, GwlExStyle).ToInt64();
                style |= WsExTransparent | WsExToolWindow | WsExNoActivate;
                SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style));
                if (snapshot.TaskbarHandle != IntPtr.Zero)
                {
                    SetWindowLongPtr(handle, -8, snapshot.TaskbarHandle);
                    fallbackParent = snapshot.TaskbarHandle;
                }
                ReassertTopmost();
            }
            else if (handle != IntPtr.Zero && IsBehindTaskbar(handle, snapshot.TaskbarHandle))
            {
                // Explorer may raise the taskbar when showing thumbnail previews.
                // WPF still reports this window visible even when it is covered.
                ReassertTopmost();
                Log.Debug("Taskbar widget restored above taskbar");
            }
            Report(placement.StatusText);
        }

        private static bool IsBehindTaskbar(IntPtr widget, IntPtr taskbar)
        {
            if (widget == IntPtr.Zero || taskbar == IntPtr.Zero) return false;
            // Walk only windows above the widget; do not change Z-order unless
            // the taskbar is actually covering the widget.
            IntPtr current = widget;
            for (int i = 0; i < 1024; i++)
            {
                current = GetWindow(current, GwHwndPrev);
                if (current == IntPtr.Zero) return false;
                if (current == taskbar) return true;
            }
            return false;
        }

        private void UpdatePreviewHook(IntPtr taskbar)
        {
            uint processId = 0;
            if (taskbar != IntPtr.Zero) GetWindowThreadProcessId(taskbar, out processId);
            if (processId == previewProcessId && previewEventHook != IntPtr.Zero) return;
            StopPreviewHook();
            if (processId == 0) return;
            previewEventHook = SetWinEventHook(EventObjectCreate, EventObjectHide,
                IntPtr.Zero, previewEventProc, processId, 0, WineventOutofcontext);
            if (previewEventHook != IntPtr.Zero) previewProcessId = processId;
        }

        private void StopPreviewHook()
        {
            if (previewEventHook != IntPtr.Zero)
            {
                try { UnhookWinEvent(previewEventHook); } catch { }
                previewEventHook = IntPtr.Zero;
            }
            previewProcessId = 0;
        }

        private void OnTaskbarPreviewChanged(IntPtr hook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint thread, uint time)
        {
            if (disposed || mode == 0 || hwnd == IntPtr.Zero || idObject != 0 || window == null ||
                (eventType != EventObjectCreate && eventType != EventObjectShow && eventType != EventObjectHide)) return;
            var className = new System.Text.StringBuilder(128);
            if (GetClassName(hwnd, className, className.Capacity) == 0) return;
            string name = className.ToString();
            if (name != "TaskListThumbnailWnd" && name != "TaskListOverlayWnd") return;
            try
            {
                Action check = () =>
                {
                    if (disposed || mode == 0) return;
                    Refresh();
                    previewTimer.Stop();
                    previewTimer.Start();
                };
                if (window.Dispatcher.CheckAccess()) check();
                else window.Dispatcher.BeginInvoke(check);
            }
            catch (Exception ex) { Log.Debug("Taskbar preview callback failed: " + ex.Message); }
        }

        private void HandleHidden(string reason, bool forceHide)
        {
            if (!forceHide && reason != "全屏应用")
            {
                if (!hideTimer.IsEnabled) hideTimer.Start();
                return;
            }
            hideTimer.Stop();
            HideWindow();
            Report(reason);
        }

        private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint thread, uint time)
        {
            if (disposed || mode == 0) return;
            try
            {
                Action handleForeground = () =>
                {
                    try
                    {
                        if (disposed) return;
                        Refresh();
                    }
                    catch (Exception ex)
                    {
                        Log.Debug("Taskbar foreground callback failed: " + ex.Message);
                    }
                };
                if (dispatcher.CheckAccess()) handleForeground();
                else dispatcher.BeginInvoke(handleForeground);
            }
            catch
            {
            }
        }

        private void ReassertTopmost()
        {
            if (window == null) return;
            try
            {
                IntPtr handle = new WindowInteropHelper(window).Handle;
                if (handle == IntPtr.Zero) return;
                SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder);
            }
            catch (Exception ex)
            {
                Log.Debug("Taskbar topmost failed: " + ex.Message);
            }
        }

        private static bool HasCompatibleDpi(IntPtr parent)
        {
            try
            {
                IntPtr parentContext = GetWindowDpiAwarenessContext(parent);
                IntPtr threadContext = GetThreadDpiAwarenessContext();
                return parentContext != IntPtr.Zero && threadContext != IntPtr.Zero &&
                    AreDpiAwarenessContextsEqual(parentContext, threadContext);
            }
            catch { return false; }
        }

        private static uint WindowDpi(IntPtr hwnd)
        {
            try { return GetDpiForWindow(hwnd); }
            catch { return 0; }
        }

        private void TryCreateChild(IntPtr parent)
        {
            if (parent == IntPtr.Zero || !IsWindow(parent) || !HasCompatibleDpi(parent))
            {
                failedChildParent = parent;
                Log.Debug("Taskbar child unavailable: missing parent or mismatched DPI context");
                return;
            }
            HwndSource source = null;
            try
            {
                var parameters = new HwndSourceParameters("DeskVolt taskbar widget");
                parameters.ParentWindow = parent;
                parameters.WindowStyle = WsChild;
                parameters.ExtendedWindowStyle = WsExTransparent | WsExNoActivate | WsExNoParentNotify;
                parameters.Width = 1;
                parameters.Height = 1;
                // UsesPerPixelOpacity is ignored for WS_CHILD. The newer property
                // is required to obtain a real layered transparent child window.
                parameters.UsesPerPixelTransparency = true;
                source = new HwndSource(parameters);
                IntPtr hwnd = source.Handle;
                long style = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || GetParent(hwnd) != parent ||
                    (style & WsExLayered) == 0 || (style & WsExTransparent) == 0 ||
                    !HasCompatibleDpi(parent))
                    throw new InvalidOperationException("child parent, layered style or DPI context could not be verified");
                source.CompositionTarget.BackgroundColor = Colors.Transparent;
                childSource = source;
                childParent = parent;
                contentDirty = true;
                Log.Debug("Taskbar child created");
            }
            catch (Exception ex)
            {
                if (source != null) { try { source.Dispose(); } catch { } }
                failedChildParent = parent;
                Log.Debug("Taskbar child unavailable; using existing overlay: " + ex.Message);
            }
        }

        private void DisposeChild()
        {
            HwndSource old = childSource;
            childSource = null;
            childParent = IntPtr.Zero;
            childX = childY = int.MinValue;
            childWidth = childHeight = 0;
            contentDirty = true;
            if (old == null) return;
            try { if (!old.IsDisposed) old.RootVisual = null; } catch { }
            try { if (!old.IsDisposed) old.Dispose(); } catch { }
        }

        private void FailChild(IntPtr parent, string reason)
        {
            Log.Debug("Taskbar child failed; using existing overlay: " + reason);
            failedChildParent = parent;
            DisposeChild();
        }

        private int Mode
        {
            get { return mode; }
        }

        private void CreateWindow()
        {
            window = new Window();
            window.Owner = null;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.AllowsTransparency = true;
            window.Background = Brushes.Transparent;
            window.ShowInTaskbar = false;
            window.Topmost = true;
            window.ShowActivated = false;
            window.Focusable = false;
            window.IsHitTestVisible = false;
            window.SizeToContent = SizeToContent.Manual;
            window.Height = WidgetHeight;
            window.Closed += (s, e) =>
            {
                if (ReferenceEquals(window, s)) window = null;
            };
        }

        private bool IsLightSurface()
        {
            if (background == TaskbarLayout.BackgroundHighContrast) return false;
            if (background == TaskbarLayout.BackgroundTransparent) return TaskbarGeometry.IsSystemTaskbarLight();
            return !ThemeManager.IsDark;
        }

        internal static Color AdaptColorForSurface(Color color, bool lightSurface)
        {
            if (!lightSurface) return color;
            double lum = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
            if (lum <= 0.50) return color;
            byte minC = Math.Min(color.R, Math.Min(color.G, color.B));
            double r = color.R - minC * 0.45;
            double g = color.G - minC * 0.45;
            double b = color.B - minC * 0.45;
            double newLum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            double scale = newLum > 0.001 ? Math.Min(1.0, 0.44 / newLum) : 0.6;
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, Math.Round(r * scale))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(g * scale))),
                (byte)Math.Max(0, Math.Min(255, Math.Round(b * scale))));
        }

        internal static Geometry BuildRingArcGeometry(double size, double strokeThickness, int percent)
        {
            int clamped = Math.Max(0, Math.Min(100, percent));
            if (clamped <= 0) return null;
            double center = size / 2.0;
            double radius = (size - strokeThickness) / 2.0;
            if (radius <= 0) return null;
            if (clamped >= 100)
            {
                var full = new EllipseGeometry(new Point(center, center), radius, radius);
                full.Freeze();
                return full;
            }
            double radians = (-90.0 + clamped * 3.6) * Math.PI / 180.0;
            double endX = center + radius * Math.Cos(radians);
            double endY = center + radius * Math.Sin(radians);
            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(center, center - radius), false, false);
                ctx.ArcTo(new Point(endX, endY), new Size(radius, radius), 0.0, clamped > 50,
                    SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();
            return geo;
        }

        private Color ColorFor(DeviceReading reading, bool lightSurface)
        {
            if (reading == null || !reading.Percent.HasValue) return Theme.MutedColor;
            int value = Math.Max(0, Math.Min(100, reading.Percent.Value));
            Color raw = value <= 20 ? dangerColor : value <= 40 ? warnColor : normalColor;
            return AdaptColorForSurface(raw, lightSurface);
        }

        private static readonly string[] TaskbarNameSuffixes = new string[]
        {
            " 2.4GHz", " 2.4G", " 2.4", " Wireless", " LIGHTSPEED", " Gaming Headset", " Gaming Mouse", " RGB"
        };

        private static readonly string[] TaskbarNamePrefixes = new string[]
        {
            "Logitech G ", "Logitech ", "SteelSeries ", "Attack Shark ",
            "ASUS ROG ", "Corsair ", "Keychron ", "Microsoft ",
            "HyperX ", "Pulsar ", "Razer ", "Dareu ", "ASUS "
        };

        internal static string ShortTaskbarName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.Trim();
            const int maxLen = 18;
            if (s.Length <= maxLen) return s;

            bool stripped;
            do
            {
                stripped = false;
                for (int i = 0; i < TaskbarNameSuffixes.Length; i++)
                {
                    string suffix = TaskbarNameSuffixes[i];
                    if (s.Length > suffix.Length + 3 && s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        s = s.Substring(0, s.Length - suffix.Length).TrimEnd();
                        stripped = true;
                        break;
                    }
                }
            } while (stripped && s.Length > maxLen);

            if (s.Length <= maxLen) return s;

            for (int i = 0; i < TaskbarNamePrefixes.Length; i++)
            {
                string prefix = TaskbarNamePrefixes[i];
                if (s.Length > prefix.Length + 3 && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    string rest = s.Substring(prefix.Length).TrimStart();
                    if (rest.Length >= 4 && !rest.StartsWith("无线", StringComparison.Ordinal))
                    {
                        s = rest;
                    }
                    break;
                }
            }

            return s;
        }

        private UIElement BuildContent(List<DeviceReading> data)
        {
            bool ringMode = style == TaskbarLayout.StyleRing;
            bool highContrast = background == TaskbarLayout.BackgroundHighContrast;
            bool transparent = background == TaskbarLayout.BackgroundTransparent;
            bool lightSurface = IsLightSurface();
            Brush primaryForeground = highContrast
                ? (Brush)HcNameForeground
                : transparent
                    ? (Brush)(lightSurface ? LightForeground : HcNameForeground)
                    : Theme.Text;

            var card = new Border();
            card.Height = WidgetHeight;
            card.SnapsToDevicePixels = true;
            if (transparent)
            {
                card.Background = Brushes.Transparent;
                card.BorderBrush = Brushes.Transparent;
                card.BorderThickness = new Thickness(0);
                card.CornerRadius = new CornerRadius(0);
                card.Padding = new Thickness(4, 0, 4, 0);
                card.Opacity = 1.0;
            }
            else if (highContrast)
            {
                card.Background = HcBackground;
                card.BorderBrush = HcBorder;
                card.BorderThickness = new Thickness(1);
                card.CornerRadius = new CornerRadius(6);
                card.Padding = new Thickness(ringMode ? 8 : 10, 0, ringMode ? 8 : 10, 0);
                card.Opacity = 0.99;
            }
            else
            {
                card.Background = Theme.Panel;
                card.BorderBrush = Theme.PanelBorder;
                card.BorderThickness = new Thickness(1);
                card.CornerRadius = new CornerRadius(6);
                card.Padding = new Thickness(ringMode ? 8 : 10, 0, ringMode ? 8 : 10, 0);
                card.Opacity = 0.97;
            }
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);

            var row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            int count = Math.Min(data.Count, 3);
            var ordered = DevicePriority.Sort(data).Take(count).ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                if (i > 0)
                {
                    var divider = new Border();
                    divider.Width = 1;
                    divider.Height = 13;
                    divider.Background = highContrast
                        ? (Brush)HcDivider
                        : transparent
                            ? (Brush)(lightSurface ? LightTransparentDivider : DarkTransparentDivider)
                            : Theme.PanelBorder;
                    divider.Margin = new Thickness(ringMode ? 9 : 10, 0, ringMode ? 9 : 10, 0);
                    divider.Opacity = (highContrast || transparent) ? 1 : 0.7;
                    row.Children.Add(divider);
                }

                DeviceReading reading = ordered[i];
                Color color = ColorFor(reading, lightSurface);
                var colorBrush = new SolidColorBrush(color);
                colorBrush.Freeze();
                var chip = new StackPanel();
                chip.Orientation = Orientation.Horizontal;
                chip.VerticalAlignment = VerticalAlignment.Center;

                if (ringMode)
                {
                    chip.Children.Add(BuildRingGlyph(reading, colorBrush, primaryForeground, lightSurface));
                }
                else
                {
                    var dot = new Ellipse();
                    dot.Width = 8;
                    dot.Height = 8;
                    dot.Fill = colorBrush;
                    dot.VerticalAlignment = VerticalAlignment.Center;
                    dot.Margin = new Thickness(0, 0, 6, 0);
                    chip.Children.Add(dot);

                    var name = new TextBlock();
                    name.Text = ShortTaskbarName(reading.Name);
                    name.FontFamily = Theme.UiFont;
                    name.FontSize = highContrast ? 15.5 : 15;
                    name.FontWeight = FontWeights.Medium;
                    name.Foreground = primaryForeground;
                    name.MaxWidth = 148;
                    name.TextTrimming = TextTrimming.CharacterEllipsis;
                    name.VerticalAlignment = VerticalAlignment.Center;
                    name.Margin = new Thickness(0, 0, 0, 0.5);
                    TextOptions.SetTextFormattingMode(name, TextFormattingMode.Ideal);
                    chip.Children.Add(name);
                }

                var value = new TextBlock();
                value.Text = reading.Percent.HasValue
                    ? (reading.FromCache ? "~" : "") + reading.Percent.Value + "%"
                    : "—";
                value.FontFamily = Theme.NumberFont;
                value.FontSize = ringMode ? 15.5 : (highContrast ? 17 : 16.5);
                value.FontWeight = FontWeights.Bold;
                value.Foreground = reading.Percent.HasValue ? (Brush)colorBrush : Theme.Muted;
                value.Margin = new Thickness(6, 0, 0, 0.5);
                value.VerticalAlignment = VerticalAlignment.Center;
                TextOptions.SetTextFormattingMode(value, TextFormattingMode.Ideal);
                chip.Children.Add(value);

                if (reading.Charging)
                {
                    var bolt = VectorIcons.Bolt(10.5, primaryForeground) as FrameworkElement;
                    if (bolt != null)
                    {
                        bolt.VerticalAlignment = VerticalAlignment.Center;
                        bolt.Margin = new Thickness(3, 0, 0, 0.5);
                        chip.Children.Add(bolt);
                    }
                }

                row.Children.Add(chip);
            }

            card.Child = row;
            return card;
        }

        private static UIElement BuildRingGlyph(DeviceReading reading, Brush arcBrush, Brush iconBrush, bool lightSurface)
        {
            const double ringSize = 20.0;
            const double ringStroke = 2.2;

            var host = new Grid();
            host.Width = ringSize;
            host.Height = ringSize;
            host.VerticalAlignment = VerticalAlignment.Center;

            var track = new Ellipse();
            track.Width = ringSize;
            track.Height = ringSize;
            track.Stroke = lightSurface ? LightRingTrack : DarkRingTrack;
            track.StrokeThickness = ringStroke;
            host.Children.Add(track);

            if (reading != null && reading.Percent.HasValue && reading.Percent.Value > 0)
            {
                Geometry arcGeo = BuildRingArcGeometry(ringSize, ringStroke, reading.Percent.Value);
                if (arcGeo != null)
                {
                    var arc = new Path();
                    arc.Width = ringSize;
                    arc.Height = ringSize;
                    arc.Data = arcGeo;
                    arc.Stroke = arcBrush;
                    arc.StrokeThickness = ringStroke;
                    arc.StrokeStartLineCap = PenLineCap.Round;
                    arc.StrokeEndLineCap = PenLineCap.Round;
                    host.Children.Add(arc);
                }
            }

            DeviceKind kind = reading != null ? reading.Kind : DeviceKind.Other;
            double iconSize = (kind == DeviceKind.Keyboard || kind == DeviceKind.Controller) ? 10.5 : 11.5;
            UIElement icon = VectorIcons.ForDevice(kind, iconSize, iconBrush, 1.9);
            var iconEl = icon as FrameworkElement;
            if (iconEl != null)
            {
                iconEl.HorizontalAlignment = HorizontalAlignment.Center;
                iconEl.VerticalAlignment = VerticalAlignment.Center;
            }
            host.Children.Add(icon);
            return host;
        }

        private void HideWindow()
        {
            if (childSource != null && !childSource.IsDisposed && IsWindow(childSource.Handle))
                ShowWindow(childSource.Handle, 0); // SW_HIDE
            if (window != null && window.IsVisible) window.Hide();
        }

        private void Report(string text)
        {
            if (text == lastStatus) return;
            lastStatus = text;
            Log.Info("Taskbar widget: " + text);
            if (statusChanged != null) statusChanged(text);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            try { SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged; } catch { }
            timer.Stop();
            hideTimer.Stop();
            previewTimer.Stop();
            StopPreviewHook();
            StopForegroundHook();
            DisposeChild();
            if (window != null)
            {
                try { window.Close(); } catch { }
                window = null;
            }
        }
    }
}
