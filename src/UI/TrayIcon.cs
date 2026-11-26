using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using WpfColor = System.Windows.Media.Color;
using Drawing = System.Drawing;

namespace DeskVolt
{
    public sealed class TrayMenuEventArgs : EventArgs
    {
        public int ScreenX { get; private set; }
        public int ScreenY { get; private set; }
        public List<DeviceReading> Readings { get; private set; }

        public TrayMenuEventArgs(int screenX, int screenY, List<DeviceReading> readings)
        {
            ScreenX = screenX;
            ScreenY = screenY;
            Readings = readings;
        }
    }

    /// <summary>
    /// System tray icon: pure Win32 Shell_NotifyIconW hosted on a hidden
    /// HwndSource message window. Supports TaskbarCreated recovery, event-driven
    /// taskbar theme updates, hover card, custom tray menu and balloons without
    /// loading System.Windows.Forms.
    /// </summary>
    public sealed class TrayController : IDisposable
    {
        private const uint TrayIconId = 1;
        private const int WmTrayIcon = 0x8001; // WM_APP + 1
        private const int WmSettingChange = 0x001A;
        private const int WmDpiChanged = 0x02E0;
        private const int WmMouseMove = 0x0200;
        private const int WmLButtonUp = 0x0202;
        private const int WmLButtonDblClk = 0x0203;
        private const int WmRButtonUp = 0x0205;
        private const int WmContextMenu = 0x007B;
        private const int WsExToolWindow = 0x00000080;

        private readonly Dispatcher dispatcher;
        private readonly HwndSource messageSource;
        private readonly uint taskbarCreatedMsg;
        private readonly List<IntPtr> retiredHicons = new List<IntPtr>();
        private readonly DispatcherTimer hoverDelay;
        private readonly DispatcherTimer hoverWatch;
        private List<DeviceReading> readings = new List<DeviceReading>();
        private bool taskbarLight;
        private string lastIconSignature;
        private bool iconAdded;
        private IntPtr currentHicon;
        private Drawing.Point hoverAnchor;
        private DateTime hoverShownAt;
        private DateTime lastOpenAtUtc = DateTime.MinValue;
        private bool balloonShown;
        private bool startupHintShown;
        private bool disposed;

        public bool HoverEnabled { get; set; }
        public bool IsIconAdded { get { return iconAdded; } }

        public event EventHandler OpenRequested;
        public event EventHandler<TrayMenuEventArgs> MenuRequested;

        public TrayController()
        {
            HoverEnabled = true;
            dispatcher = Dispatcher.CurrentDispatcher;

            hoverDelay = new DispatcherTimer();
            hoverDelay.Interval = TimeSpan.FromMilliseconds(520);
            hoverDelay.Tick += (s, e) =>
            {
                hoverDelay.Stop();
                ShowHover();
            };
            hoverWatch = new DispatcherTimer();
            hoverWatch.Interval = TimeSpan.FromMilliseconds(180);
            hoverWatch.Tick += (s, e) => WatchHover();

            taskbarCreatedMsg = NativeMethods.RegisterWindowMessageW("TaskbarCreated");

            var parameters = new HwndSourceParameters("DeskVoltTrayHost");
            parameters.Width = 0;
            parameters.Height = 0;
            parameters.WindowStyle = 0;
            parameters.ExtendedWindowStyle = WsExToolWindow;
            messageSource = new HwndSource(parameters);
            messageSource.AddHook(TrayWndProc);

            taskbarLight = TaskbarTheme.IsLight;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            int size = TrayIconRenderer.GetIconSize();
            lastIconSignature = BuildSignature(readings, taskbarLight, size);
            currentHicon = TrayIconRenderer.RenderHicon(readings, size, taskbarLight);
            iconAdded = AddIcon();
            Log.Info("Tray icon created, visible=" + iconAdded);
        }

        private IntPtr TrayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (disposed) return IntPtr.Zero;

            if (msg == WmTrayIcon)
            {
                int mouseMsg = (int)(lParam.ToInt64() & 0xFFFF);
                if (mouseMsg == WmMouseMove)
                {
                    if (HoverEnabled && !TrayHoverWindow.IsVisible)
                    {
                        hoverAnchor = Win32Helper.GetCursorPosition();
                        hoverDelay.Stop();
                        hoverDelay.Start();
                    }
                }
                else if (mouseMsg == WmLButtonUp || mouseMsg == WmLButtonDblClk)
                {
                    CancelHover();
                    DateTime now = DateTime.UtcNow;
                    if ((now - lastOpenAtUtc).TotalMilliseconds >= 250)
                    {
                        lastOpenAtUtc = now;
                        NativeMethods.SetForegroundWindow(hwnd);
                        RaiseOpen();
                    }
                }
                else if (mouseMsg == WmRButtonUp || mouseMsg == WmContextMenu)
                {
                    CancelHover();
                    NativeMethods.SetForegroundWindow(hwnd);
                    RaiseMenu();
                }
                handled = true;
                return IntPtr.Zero;
            }

            if (taskbarCreatedMsg != 0 && msg == (int)taskbarCreatedMsg)
            {
                iconAdded = false;
                iconAdded = AddIcon();
                Log.Info("Tray icon restored after TaskbarCreated, visible=" + iconAdded);
                return IntPtr.Zero;
            }

            if (msg == WmSettingChange || msg == WmDpiChanged)
            {
                RefreshAppearanceIfChanged();
            }

            return IntPtr.Zero;
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (disposed) return;
            try
            {
                if (dispatcher.CheckAccess()) RefreshAppearanceIfChanged();
                else dispatcher.BeginInvoke(new Action(RefreshAppearanceIfChanged));
            }
            catch
            {
            }
        }

        private void RefreshAppearanceIfChanged()
        {
            if (disposed) return;
            bool light = TaskbarTheme.IsLight;
            int size = TrayIconRenderer.GetIconSize();
            string signature = BuildSignature(readings, light, size);
            taskbarLight = light;
            if (signature != lastIconSignature || currentHicon == IntPtr.Zero)
            {
                ApplyIcon(signature, size, light);
            }
            else if (!iconAdded)
            {
                iconAdded = AddIcon();
            }
        }

        public void Update(List<DeviceReading> newReadings)
        {
            if (disposed) return;
            readings = newReadings == null ? new List<DeviceReading>() : new List<DeviceReading>(newReadings);
            bool light = TaskbarTheme.IsLight;
            int size = TrayIconRenderer.GetIconSize();
            string signature = BuildSignature(readings, light, size);
            taskbarLight = light;

            if (signature != lastIconSignature || currentHicon == IntPtr.Zero)
            {
                ApplyIcon(signature, size, light);
            }
            else if (!iconAdded)
            {
                iconAdded = AddIcon();
            }
            if (TrayHoverWindow.IsVisible) CancelHover();
        }

        private void ApplyIcon(string signature, int size, bool light)
        {
            try
            {
                IntPtr hicon = TrayIconRenderer.RenderHicon(readings, size, light);
                IntPtr old = currentHicon;
                currentHicon = hicon;
                lastIconSignature = signature;

                if (iconAdded)
                {
                    if (!ModifyIcon())
                    {
                        iconAdded = AddIcon();
                    }
                }
                else
                {
                    iconAdded = AddIcon();
                }

                if (old != IntPtr.Zero)
                {
                    // Keep a couple of old handles alive: Explorer can still be
                    // using the previous handle while switching icons.
                    retiredHicons.Add(old);
                    while (retiredHicons.Count > 2)
                    {
                        NativeMethods.DestroyIcon(retiredHicons[0]);
                        retiredHicons.RemoveAt(0);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug("Tray icon update failed: " + ex.Message);
            }
        }

        private static string BuildSignature(List<DeviceReading> list, bool light, int size)
        {
            DeviceReading primary = TrayIconRenderer.Primary(list);
            if (primary == null)
                return "none|" + (light ? "1" : "0") + "|" + size;
            return (primary.Percent.HasValue ? primary.Percent.Value.ToString() : "n") + "|" +
                   (primary.Charging ? "1" : "0") + "|" +
                   (primary.Asleep ? "1" : "0") + "|" +
                   (primary.FromCache ? "1" : "0") + "|" +
                   (light ? "1" : "0") + "|" + size;
        }

        private NativeMethods.NotifyIconData CreateIconData(uint flags)
        {
            var data = new NativeMethods.NotifyIconData();
            data.cbSize = Marshal.SizeOf(typeof(NativeMethods.NotifyIconData));
            data.hWnd = messageSource != null && !messageSource.IsDisposed ? messageSource.Handle : IntPtr.Zero;
            data.uID = TrayIconId;
            data.uFlags = flags;
            data.uCallbackMessage = WmTrayIcon;
            data.hIcon = currentHicon;
            data.szTip = "";
            data.szInfo = "";
            data.szInfoTitle = "";
            return data;
        }

        private bool AddIcon()
        {
            if (messageSource == null || messageSource.IsDisposed || messageSource.Handle == IntPtr.Zero)
                return false;
            NativeMethods.NotifyIconData data = CreateIconData(
                NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
            return NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref data);
        }

        private bool ModifyIcon()
        {
            if (messageSource == null || messageSource.IsDisposed || messageSource.Handle == IntPtr.Zero)
                return false;
            NativeMethods.NotifyIconData data = CreateIconData(
                NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
            return NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref data);
        }

        private void DeleteIcon()
        {
            if (!iconAdded || messageSource == null || messageSource.IsDisposed || messageSource.Handle == IntPtr.Zero)
                return;
            NativeMethods.NotifyIconData data = CreateIconData(0);
            NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_DELETE, ref data);
            iconAdded = false;
        }

        private void ShowBalloon(string title, string text, int timeoutMs)
        {
            if (disposed || messageSource == null || messageSource.IsDisposed) return;
            if (!iconAdded) iconAdded = AddIcon();
            if (!iconAdded) return;
            try
            {
                NativeMethods.NotifyIconData data = CreateIconData(NativeMethods.NIF_INFO);
                data.szInfoTitle = title ?? "";
                data.szInfo = text ?? "";
                data.dwInfoFlags = NativeMethods.NIIF_INFO;
                data.uTimeoutOrVersion = (uint)Math.Max(1000, timeoutMs);
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref data);
            }
            catch
            {
            }
        }

        public void ShowBalloonOnce()
        {
            if (balloonShown || disposed) return;
            balloonShown = true;
            ShowBalloon("DeskVolt 仍在后台运行", "双击托盘图标可以重新打开主界面。", 3000);
        }

        public void EnsureVisible()
        {
            if (disposed || messageSource == null || messageSource.IsDisposed) return;
            try
            {
                // Re-add once the WPF message loop is running. Some Windows 11
                // builds ignore the first NIM_ADD if it happens too early.
                if (iconAdded) DeleteIcon();
                iconAdded = AddIcon();
                Log.Info("Tray icon re-added, visible=" + iconAdded);
            }
            catch (Exception ex)
            {
                Log.Error("Tray icon re-add failed: " + ex.Message);
            }
        }

        public void ShowStartupHint()
        {
            if (startupHintShown || disposed) return;
            startupHintShown = true;
            ShowBalloon("DeskVolt 已在后台待命", "如果任务栏没有图标，请点击 ^ 打开隐藏图标区，把 DeskVolt 拖到任务栏。", 6000);
        }

        private void RaiseOpen()
        {
            EventHandler handler = OpenRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void RaiseMenu()
        {
            EventHandler<TrayMenuEventArgs> handler = MenuRequested;
            if (handler == null) return;
            Drawing.Point point = Win32Helper.GetCursorPosition();
            handler(this, new TrayMenuEventArgs(point.X, point.Y, new List<DeviceReading>(readings)));
        }

        private void ShowHover()
        {
            if (disposed || TrayHoverWindow.IsVisible) return;
            Drawing.Point point = Win32Helper.GetCursorPosition();
            if (Math.Abs(point.X - hoverAnchor.X) > 24 || Math.Abs(point.Y - hoverAnchor.Y) > 24)
                return;
            hoverShownAt = DateTime.Now;
            TrayHoverWindow.Show(point.X, point.Y, readings);
            hoverWatch.Start();
        }

        private void WatchHover()
        {
            if (!TrayHoverWindow.IsVisible)
            {
                hoverWatch.Stop();
                return;
            }
            if ((DateTime.Now - hoverShownAt).TotalSeconds > 9)
            {
                CancelHover();
                return;
            }
            Drawing.Point point = Win32Helper.GetCursorPosition();
            if (Math.Abs(point.X - hoverAnchor.X) > 30 || Math.Abs(point.Y - hoverAnchor.Y) > 30)
                CancelHover();
        }

        private void CancelHover()
        {
            hoverDelay.Stop();
            hoverWatch.Stop();
            TrayHoverWindow.Hide();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            }
            catch
            {
            }
            try
            {
                hoverDelay.Stop();
                hoverWatch.Stop();
                TrayHoverWindow.Hide();
                DeleteIcon();
            }
            catch
            {
            }
            if (messageSource != null)
            {
                try { messageSource.RemoveHook(TrayWndProc); } catch { }
                try { if (!messageSource.IsDisposed) messageSource.Dispose(); } catch { }
            }
            foreach (IntPtr hicon in retiredHicons)
            {
                if (hicon != IntPtr.Zero)
                {
                    try { NativeMethods.DestroyIcon(hicon); } catch { }
                }
            }
            retiredHicons.Clear();
            if (currentHicon != IntPtr.Zero)
            {
                try { NativeMethods.DestroyIcon(currentHicon); } catch { }
                currentHicon = IntPtr.Zero;
            }
        }
    }

    public static class TrayIconRenderer
    {
        internal static int GetIconSize()
        {
            int size = 16;
            try
            {
                uint dpi = NativeMethods.GetDpiForSystem();
                if (dpi > 0) size = (int)Math.Round(16.0 * dpi / 96.0);
            }
            catch
            {
            }
            return Math.Max(16, Math.Min(32, size));
        }

        internal static IntPtr RenderHicon(List<DeviceReading> readings, int size, bool lightTaskbar)
        {
            using (Drawing.Bitmap bitmap = RenderBitmap(readings, size, lightTaskbar))
            {
                return bitmap.GetHicon();
            }
        }

        public static Drawing.Icon Render(List<DeviceReading> readings)
        {
            int size = GetIconSize();
            IntPtr handle = RenderHicon(readings, size, TaskbarTheme.IsLight);
            try
            {
                using (Drawing.Icon temporary = Drawing.Icon.FromHandle(handle))
                {
                    return (Drawing.Icon)temporary.Clone();
                }
            }
            finally
            {
                NativeMethods.DestroyIcon(handle);
            }
        }

        public static DeviceReading Primary(List<DeviceReading> readings)
        {
            return DevicePriority.Primary(readings);
        }

        public static WpfColor ColorFor(DeviceReading reading)
        {
            return ColorFor(reading != null && reading.Percent.HasValue ? reading.Percent : null);
        }

        public static WpfColor ColorFor(int? percent)
        {
            if (!percent.HasValue) return WpfColor.FromRgb(0x94, 0xA3, 0xB8);
            int value = Math.Max(0, Math.Min(100, percent.Value));
            if (value <= 20) return WpfColor.FromRgb(0xF8, 0x71, 0x71); // red
            if (value <= 40) return WpfColor.FromRgb(0xFB, 0xBF, 0x24); // amber
            return WpfColor.FromRgb(0x4A, 0xDE, 0x80); // green
        }

        public static Drawing.Bitmap RenderBitmap(List<DeviceReading> readings, int size)
        {
            return RenderBitmap(readings, size, false);
        }

        public static Drawing.Bitmap RenderBitmap(List<DeviceReading> readings, int size, bool lightTaskbar)
        {
            var bitmap = new Drawing.Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Drawing.Graphics graphics = Drawing.Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = size <= 26
                    ? System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit
                    : System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                graphics.Clear(Drawing.Color.Transparent);

                DeviceReading primary = Primary(readings);
                bool hasPercent = primary != null && primary.Percent.HasValue;
                int? percent = hasPercent ? primary.Percent : null;
                bool stale = primary != null && (primary.FromCache || primary.Asleep);
                WpfColor color = ColorFor(percent);
                Drawing.Color draw = ToDrawing(color);

                // iPhone-style horizontal battery: rounded body, terminal nub,
                // and a left-to-right fill. No outer badge.
                float bodyWidth = size * 0.76f;
                float bodyHeight = size * 0.52f;
                float capWidth = Math.Max(1.7f, size * 0.10f);
                float gap = Math.Max(0.6f, size * 0.035f);
                float totalWidth = bodyWidth + gap + capWidth;
                float left = (size - totalWidth) / 2f;
                float top = (size - bodyHeight) / 2f;
                float outlineWidth = Math.Max(1f, size * 0.055f);
                float bodyRadius = Math.Max(1.2f, size * 0.12f);

                Drawing.Color outlineColor;
                if (!hasPercent) outlineColor = lightTaskbar
                    ? Drawing.Color.FromArgb(190, 100, 116, 139)
                    : Drawing.Color.FromArgb(190, 148, 163, 184);
                else outlineColor = lightTaskbar
                    ? Drawing.Color.FromArgb(230, 30, 41, 59)
                    : Drawing.Color.FromArgb(235, 248, 250, 252);

                var body = new Drawing.RectangleF(left, top, bodyWidth, bodyHeight);
                using (var bodyPath = RoundedRect(body, bodyRadius))
                using (var outline = new Drawing.Pen(outlineColor, outlineWidth))
                {
                    outline.LineJoin = LineJoin.Round;
                    graphics.DrawPath(outline, bodyPath);
                }

                float capHeight = bodyHeight * 0.46f;
                var cap = new Drawing.RectangleF(left + bodyWidth + gap, top + (bodyHeight - capHeight) / 2f,
                    capWidth, capHeight);
                using (var capPath = RoundedRect(cap, capWidth * 0.35f))
                using (var capBrush = new Drawing.SolidBrush(outlineColor))
                {
                    graphics.FillPath(capBrush, capPath);
                }

                if (hasPercent)
                {
                    int value = Math.Max(0, Math.Min(100, percent.Value));
                    float pad = Math.Max(1f, size * 0.07f);
                    var inner = new Drawing.RectangleF(
                        body.X + pad, body.Y + pad,
                        Math.Max(0, body.Width - pad * 2), Math.Max(0, body.Height - pad * 2));
                    if (value > 0)
                    {
                        float fillWidth = inner.Width * value / 100f;
                        fillWidth = Math.Max(Math.Min(inner.Width, 1.4f), fillWidth);
                        var fill = new Drawing.RectangleF(inner.X, inner.Y, fillWidth, inner.Height);
                        using (var fillPath = RoundedRect(fill, Math.Max(0.7f, size * 0.035f)))
                        using (var fillBrush = new Drawing.SolidBrush(
                            Drawing.Color.FromArgb(stale ? 155 : 255, draw.R, draw.G, draw.B)))
                        {
                            graphics.FillPath(fillBrush, fillPath);
                        }
                    }

                    // At 16px there is no room for digits. At 24px+ (125-200%
                    // scaling) the number fits inside the battery body.
                    if (size >= 24)
                    {
                        string text = percent.Value.ToString();
                        float fontSize = size * 0.30f;
                        if (text.Length >= 3) fontSize *= 0.86f;
                        Drawing.Color textColor = lightTaskbar
                            ? Drawing.Color.FromArgb(245, 15, 23, 42)
                            : Drawing.Color.FromArgb(245, 255, 255, 255);
                        using (var font = new Drawing.Font("Segoe UI", fontSize, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel))
                        using (var brush = new Drawing.SolidBrush(textColor))
                        using (var format = new StringFormat())
                        {
                            format.Alignment = StringAlignment.Center;
                            format.LineAlignment = StringAlignment.Center;
                            format.FormatFlags = StringFormatFlags.NoWrap;
                            var textRect = new Drawing.RectangleF(body.X, body.Y - size * 0.01f, body.Width, body.Height);
                            graphics.DrawString(text, font, brush, textRect, format);
                        }
                    }
                }
            }
            return bitmap;
        }

        private static GraphicsPath RoundedRect(Drawing.RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Max(0.5f, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Drawing.Color ToDrawing(WpfColor color)
        {
            return Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);
        }
    }
}
