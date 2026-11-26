using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DeskVolt
{
    public enum ThemeMode { System, Light, Dark }
    public enum AccentPreset { Green, Pink, Yellow, Blue }

    public static class ThemeManager
    {
        private const string PersonalizePath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private static Window window;
        private static Dictionary<string, object> values = BuildPalette(false, AccentPreset.Blue);
        private static DispatcherTimer titleTimer;

        public static ThemeMode Mode { get; private set; }
        public static AccentPreset Accent { get; private set; }
        public static bool IsDark { get; private set; }
        public static event EventHandler Changed;

        public static void Initialize(Window owner)
        {
            window = owner;
            Mode = LoadMode();
            Accent = LoadAccent();
            Apply(false);
            if (window != null)
            {
                window.SourceInitialized += (s, e) => ApplyTitleBar();
                window.Activated += (s, e) => ApplyTitleBar();
                window.Loaded += (s, e) => { ApplyTitleBar(); ScheduleTitleBar(); };
                window.ContentRendered += (s, e) => { ApplyTitleBar(); ScheduleTitleBar(); };
            }
        }

        public static void SetMode(ThemeMode mode) { SetMode(mode, true); }
        public static void SetMode(ThemeMode mode, bool save)
        {
            Mode = mode;
            if (save) SaveMode();
            Apply(true);
        }

        public static void SetAccent(AccentPreset accent) { SetAccent(accent, true); }
        public static void SetAccent(AccentPreset accent, bool save)
        {
            Accent = accent;
            if (save) SaveAccent();
            Apply(true);
        }

        public static void RefreshSystem()
        {
            if (Mode != ThemeMode.System || window == null) return;
            if (SystemUsesDark() != IsDark) Apply(true);
        }

        public static object GetResource(string key)
        {
            object value;
            return values.TryGetValue(key, out value) ? value : null;
        }

        public static void ApplyTitleBar()
        {
            if (window == null) return;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            Color bg = Theme.SurfaceColor;
            Color fg = Theme.TextColor;
            Color border = Theme.PanelBorderColor;
            int capBgr = bg.R | (bg.G << 8) | (bg.B << 16);
            int textBgr = fg.R | (fg.G << 8) | (fg.B << 16);
            int borderBgr = border.R | (border.G << 8) | (border.B << 16);
            HidEnumerator.SetTitleBarTheme(hwnd, IsDark, capBgr, textBgr, borderBgr);
        }

        private static void ScheduleTitleBar()
        {
            if (window == null) return;
            if (titleTimer == null)
            {
                titleTimer = new DispatcherTimer();
                titleTimer.Interval = TimeSpan.FromMilliseconds(1600);
                titleTimer.Tick += (s, e) => { titleTimer.Stop(); ApplyTitleBar(); };
            }
            titleTimer.Stop();
            titleTimer.Start();
        }

        private static void Apply(bool notify)
        {
            IsDark = Mode == ThemeMode.Dark || (Mode == ThemeMode.System && SystemUsesDark());
            values = BuildPalette(IsDark, Accent);

            if (window != null)
            {
                foreach (KeyValuePair<string, object> pair in values)
                    window.Resources[pair.Key] = pair.Value;
            }

            ApplyTitleBar();
            ScheduleTitleBar();
            if (window != null)
                window.Dispatcher.BeginInvoke(new Action(ApplyTitleBar), DispatcherPriority.ApplicationIdle);

            if (notify)
            {
                EventHandler handler = Changed;
                if (handler != null) handler(null, EventArgs.Empty);
            }
        }

        private static ThemeMode LoadMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RegistryRoot))
                {
                    if (key != null)
                    {
                        string text = key.GetValue("ThemeMode") as string;
                        if (!string.IsNullOrEmpty(text))
                        {
                            if (text.Equals("light", StringComparison.OrdinalIgnoreCase)) return ThemeMode.Light;
                            if (text.Equals("dark", StringComparison.OrdinalIgnoreCase)) return ThemeMode.Dark;
                            if (text.Equals("system", StringComparison.OrdinalIgnoreCase)) return ThemeMode.System;
                        }
                    }
                }
            }
            catch { }
            return ThemeMode.System;
        }

        private static void SaveMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.RegistryRoot))
                {
                    if (key != null) key.SetValue("ThemeMode", Mode.ToString().ToLowerInvariant());
                }
            }
            catch { }
        }

        private static AccentPreset LoadAccent()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RegistryRoot))
                {
                    if (key != null)
                    {
                        string text = key.GetValue("AccentColor") as string;
                        if (!string.IsNullOrEmpty(text))
                        {
                            if (text.Equals("blue", StringComparison.OrdinalIgnoreCase)) return AccentPreset.Blue;
                            if (text.Equals("yellow", StringComparison.OrdinalIgnoreCase)) return AccentPreset.Yellow;
                            if (text.Equals("green", StringComparison.OrdinalIgnoreCase)) return AccentPreset.Green;
                            if (text.Equals("pink", StringComparison.OrdinalIgnoreCase)) return AccentPreset.Pink;
                        }
                    }
                }
            }
            catch { }
            return AccentPreset.Blue;
        }

        private static void SaveAccent()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Program.RegistryRoot))
                {
                    if (key != null) key.SetValue("AccentColor", Accent.ToString().ToLowerInvariant());
                }
            }
            catch { }
        }

        private static bool SystemUsesDark()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizePath))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("AppsUseLightTheme");
                        if (value is int) return (int)value == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// FlClash (prism_ui) x Windows 11 Fluent surface hierarchy:
        /// clean neutral canvas + frosted sidebar + pure white / lifted obsidian cards
        /// + vibrant accent tokens used strictly on interactive focal points.
        /// </summary>
        private static Dictionary<string, object> BuildPalette(bool dark, AccentPreset accentPreset)
        {
            // Clean neutral Win11 / FlClash structural surfaces
            string bg = dark ? "#1A1918" : "#F4F5F7";
            string rail = dark ? "#131211" : "#EAECEF";
            string railHover = dark ? "#22201E" : "#E1E4EA";
            string railActive = dark ? "#292623" : "#DFE3EB";
            string card = dark ? "#252321" : "#FFFFFF";
            string cardHigh = dark ? "#1E1C1A" : "#F2F4F7";
            string cardHover = dark ? "#2B2825" : "#FAFBFD";
            string border = dark ? "#33302D" : "#E5E7EB";
            string track = dark ? "#373430" : "#E2E6EE";
            string text = dark ? "#F4F2EF" : "#181B20";
            string sub = dark ? "#B4AFA7" : "#525866";
            string muted = dark ? "#7E7971" : "#868E9C";
            string segTrack = dark ? "#1C1A18" : "#ECEFF4";

            string pill, pillFg, primary, onPrimary, primaryHover, primaryPressed, heroTint;

            switch (accentPreset)
            {
                case AccentPreset.Yellow: // FlClash Dark signature warm amber
                    if (dark)
                    {
                        primary = "#F59E3E"; onPrimary = "#2A1602";
                        primaryHover = "#FAB364"; primaryPressed = "#DF8624";
                        pill = "#422C14"; pillFg = "#FFD9AD"; heroTint = "#38291A";
                    }
                    else
                    {
                        primary = "#E07A16"; onPrimary = "#FFFFFF";
                        primaryHover = "#C96A0F"; primaryPressed = "#A85609";
                        pill = "#FFF0DD"; pillFg = "#9A4A06"; heroTint = "#FFF4E5";
                    }
                    break;
                case AccentPreset.Green:
                    if (dark)
                    {
                        primary = "#3ECF76"; onPrimary = "#062713";
                        primaryHover = "#63DF92"; primaryPressed = "#26B55E";
                        pill = "#183B26"; pillFg = "#B9F6CE"; heroTint = "#1A3224";
                    }
                    else
                    {
                        primary = "#16A34A"; onPrimary = "#FFFFFF";
                        primaryHover = "#15803D"; primaryPressed = "#166534";
                        pill = "#E6F8EE"; pillFg = "#146C36"; heroTint = "#ECFAF2";
                    }
                    break;
                case AccentPreset.Pink:
                    if (dark)
                    {
                        primary = "#F472B6"; onPrimary = "#37081F";
                        primaryHover = "#F9A1CE"; primaryPressed = "#E0529B";
                        pill = "#451E33"; pillFg = "#FBCFE8"; heroTint = "#361E2C";
                    }
                    else
                    {
                        primary = "#DB2777"; onPrimary = "#FFFFFF";
                        primaryHover = "#BE185D"; primaryPressed = "#9D174D";
                        pill = "#FCE7F3"; pillFg = "#9D174D"; heroTint = "#FDF0F7";
                    }
                    break;
                default: // AccentPreset.Blue — FlClash Light / Win11 Fluent Blue
                    if (dark)
                    {
                        primary = "#4C9AFF"; onPrimary = "#081C36";
                        primaryHover = "#6EB0FF"; primaryPressed = "#2B7DE9";
                        pill = "#1D3454"; pillFg = "#C2DEFF"; heroTint = "#1F2E44";
                    }
                    else
                    {
                        primary = "#1677FF"; onPrimary = "#FFFFFF";
                        primaryHover = "#0958D9"; primaryPressed = "#003EB3";
                        pill = "#E6F2FF"; pillFg = "#0958D9"; heroTint = "#EAF3FF";
                    }
                    break;
            }

            var d = new Dictionary<string, object>();
            AddColor(d, "SurfaceBrush", bg);
            AddColor(d, "AppBackgroundBrush", bg);
            AddColor(d, "RailBrush", rail);
            AddColor(d, "RailHoverBrush", railHover);
            AddColor(d, "RailActiveBrush", railActive);
            AddColor(d, "CardSurfaceBrush", card);
            AddColor(d, "CardHighBrush", cardHigh);
            AddColor(d, "PillBrush", pill);
            AddColor(d, "PillForegroundBrush", pillFg);
            AddColor(d, "HeroTintBrush", heroTint);
            AddColor(d, "FabBrush", primary);
            AddColor(d, "FabForegroundBrush", onPrimary);

            AddColor(d, "TextPrimaryBrush", text);
            AddColor(d, "TextSecondaryBrush", sub);
            AddColor(d, "TextMutedBrush", muted);
            AddColor(d, "AccentBrush", primary);
            AddColor(d, "AccentDimBrush", pill);
            AddColor(d, "SuccessBrush", dark ? "#4ADE80" : "#16A34A");
            AddColor(d, "SuccessBgBrush", dark ? "#183924" : "#DCFCE7");
            AddColor(d, "SuccessFgBrush", dark ? "#86EFAC" : "#15803D");
            AddColor(d, "WarnBrush", dark ? "#FBBF24" : "#D97706");
            AddColor(d, "WarnBgBrush", dark ? "#3B2E12" : "#FEF3C7");
            AddColor(d, "DangerBrush", dark ? "#F87171" : "#DC2626");
            AddColor(d, "DangerBgBrush", dark ? "#3F1D1D" : "#FEE2E2");
            AddColor(d, "InfoBrush", dark ? "#60A5FA" : "#2563EB");

            AddColor(d, "PanelBrush", card);
            AddColor(d, "PanelBorderBrush", border);
            AddColor(d, "OptionBorderBrush", border);
            AddColor(d, "OptionSelectedBorderBrush", primary);
            AddColor(d, "CardBorderBrush", border);
            AddGradient(d, "CardBackgroundBrush", card, card, null);
            AddGradient(d, "CardHoverBackgroundBrush", cardHover, cardHover, null);
            AddHeroGlow(d, "HeroWaveBrush", heroTint, card);

            AddColor(d, "TrackBrush", track);
            AddColor(d, "TabBarBrush", rail);
            AddColor(d, "TabActiveBrush", pill);
            AddColor(d, "TabActiveForegroundBrush", pillFg);
            AddColor(d, "TabInactiveForegroundBrush", sub);

            AddColor(d, "SegmentTrackBrush", segTrack);
            AddColor(d, "SegmentThumbBrush", primary);
            AddColor(d, "SegmentThumbFgBrush", onPrimary);

            AddColor(d, "HeaderIconBgBrush", pill);
            AddColor(d, "HeaderIconBorderBrush", border);
            AddColor(d, "GhostForegroundBrush", sub);
            AddColor(d, "GhostHoverBrush", dark ? "#2E2B28" : "#E8EBF0");
            AddColor(d, "GhostPressedBrush", dark ? "#36332F" : "#DCE1EA");

            AddColor(d, "SwitchOnBrush", primary);
            AddColor(d, "SwitchOffBrush", dark ? "#383430" : "#D5DAE2");
            AddColor(d, "SwitchBorderBrush", dark ? "#4A453F" : "#C5CCD6");
            AddColor(d, "SwitchKnobBrush", "#FFFFFF");
            AddColor(d, "SwitchKnobOnBrush", "#FFFFFF");

            AddColor(d, "SummaryBrush", card);
            AddColor(d, "SummaryBorderBrush", border);
            AddColor(d, "InputBrush", dark ? "#1C1A18" : "#F3F5F8");
            AddColor(d, "InputBorderBrush", border);
            AddColor(d, "RowBorderBrush", dark ? "#2C2926" : "#EEF0F4");
            AddColor(d, "RowHoverBrush", dark ? "#2D2A27" : "#F5F7FA");
            AddAlpha(d, "RowSupportedBrush", dark ? (byte)28 : (byte)20, primary);

            AddColor(d, "ScrollThumbBrush", dark ? "#4F4B45" : "#C2C8D4");
            AddColor(d, "TooltipBgBrush", dark ? "#2B2825" : "#FFFFFF");
            AddColor(d, "TooltipBorderBrush", border);
            AddColor(d, "TooltipForegroundBrush", text);

            AddColor(d, "ToastBgBrush", dark ? "#2B2825" : "#181B20");
            AddColor(d, "ToastBorderBrush", dark ? "#433F3A" : "#2D323B");
            AddColor(d, "ToastTextBrush", "#FFFFFF");

            AddColor(d, "DemoBgBrush", dark ? "#382D14" : "#FEF3C7");
            AddColor(d, "DemoBorderBrush", dark ? "#5E4B1E" : "#FDE68A");
            AddColor(d, "DemoTextBrush", dark ? "#FBBF24" : "#B45309");

            AddColor(d, "EmptyOrbBrush", card);
            AddColor(d, "EmptyRingBrush", border);
            AddColor(d, "EmptyGlyphBrush", muted);

            AddColor(d, "PrimaryButtonBgBrush", primary);
            AddColor(d, "PrimaryButtonForegroundBrush", onPrimary);
            AddColor(d, "PrimaryButtonHoverBrush", primaryHover);
            AddColor(d, "PrimaryButtonPressedBrush", primaryPressed);
            AddColor(d, "DividerBrush", border);
            AddColor(d, "RefreshGlyphBrush", onPrimary);
            return d;
        }

        private static Color Parse(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        private static SolidColorBrush Frozen(Color color) { var b = new SolidColorBrush(color); b.Freeze(); return b; }
        private static void AddColor(Dictionary<string, object> target, string key, string hex) { target[key] = Frozen(Parse(hex)); }
        private static void AddAlpha(Dictionary<string, object> target, string key, byte alpha, string hex)
        {
            Color c = Parse(hex);
            target[key] = Frozen(Color.FromArgb(alpha, c.R, c.G, c.B));
        }
        private static void AddGradient(Dictionary<string, object> target, string key, string start, string end, string middle)
        {
            var brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, 1);
            brush.GradientStops.Add(new GradientStop(Parse(start), 0));
            if (!string.IsNullOrEmpty(middle)) brush.GradientStops.Add(new GradientStop(Parse(middle), 0.55));
            brush.GradientStops.Add(new GradientStop(Parse(end), 1));
            brush.Freeze();
            target[key] = brush;
        }
        private static void AddHeroGlow(Dictionary<string, object> target, string key, string tintHex, string baseHex)
        {
            Color tint = Parse(tintHex);
            Color baseC = Parse(baseHex);
            var brush = new RadialGradientBrush();
            brush.Center = new Point(0.88, 0.52);
            brush.GradientOrigin = new Point(0.88, 0.52);
            brush.RadiusX = 0.52;
            brush.RadiusY = 1.25;
            brush.GradientStops.Add(new GradientStop(tint, 0.0));
            brush.GradientStops.Add(new GradientStop(tint, 0.58));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, baseC.R, baseC.G, baseC.B), 1.0));
            brush.Freeze();
            target[key] = brush;
        }
    }
}
