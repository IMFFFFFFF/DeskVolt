using System;
using System.Windows;
using System.Windows.Media;

namespace DeskVolt
{
    public static class Theme
    {
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily NumberFont = new FontFamily("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily IconFont = new FontFamily("Segoe MDL2 Assets");

        public static Color SurfaceColor { get { return GetColor("SurfaceBrush"); } }
        public static Color AccentColor { get { return GetColor("AccentBrush"); } }
        public static Color SuccessColor { get { return GetColor("SuccessBrush"); } }
        public static Color WarnColor { get { return GetColor("WarnBrush"); } }
        public static Color DangerColor { get { return GetColor("DangerBrush"); } }
        public static Color InfoColor { get { return GetColor("InfoBrush"); } }
        public static Color MutedColor { get { return GetColor("TextMutedBrush"); } }
        public static Color TextColor { get { return GetColor("TextPrimaryBrush"); } }
        public static Color SecondaryColor { get { return GetColor("TextSecondaryBrush"); } }
        public static Color PanelColor { get { return GetColor("PanelBrush"); } }
        public static Color PanelBorderColor { get { return GetColor("PanelBorderBrush"); } }
        public static Color GhostHoverColor { get { return GetColor("GhostHoverBrush"); } }
        public static Color PillColor { get { return GetColor("PillBrush"); } }
        public static Color PillForegroundColor { get { return GetColor("PillForegroundBrush"); } }

        public static Brush Surface { get { return GetBrush("SurfaceBrush"); } }
        public static Brush Rail { get { return GetBrush("RailBrush"); } }
        public static Brush RailHover { get { return GetBrush("RailHoverBrush"); } }
        public static Brush RailActive { get { return GetBrush("RailActiveBrush"); } }
        public static Brush CardSurface { get { return GetBrush("CardSurfaceBrush"); } }
        public static Brush CardHigh { get { return GetBrush("CardHighBrush"); } }
        public static Brush Pill { get { return GetBrush("PillBrush"); } }
        public static Brush PillForeground { get { return GetBrush("PillForegroundBrush"); } }
        public static Brush Fab { get { return GetBrush("FabBrush"); } }
        public static Brush FabForeground { get { return GetBrush("FabForegroundBrush"); } }

        public static Brush Text { get { return GetBrush("TextPrimaryBrush"); } }
        public static Brush Secondary { get { return GetBrush("TextSecondaryBrush"); } }
        public static Brush Muted { get { return GetBrush("TextMutedBrush"); } }
        public static Brush Accent { get { return GetBrush("AccentBrush"); } }
        public static Brush AccentDim { get { return GetBrush("AccentDimBrush"); } }
        public static Brush Success { get { return GetBrush("SuccessBrush"); } }
        public static Brush SuccessBg { get { return GetBrush("SuccessBgBrush"); } }
        public static Brush SuccessFg { get { return GetBrush("SuccessFgBrush"); } }
        public static Brush Warn { get { return GetBrush("WarnBrush"); } }
        public static Brush WarnBg { get { return GetBrush("WarnBgBrush"); } }
        public static Brush Danger { get { return GetBrush("DangerBrush"); } }
        public static Brush DangerBg { get { return GetBrush("DangerBgBrush"); } }
        public static Brush Info { get { return GetBrush("InfoBrush"); } }
        public static Brush Panel { get { return GetBrush("PanelBrush"); } }
        public static Brush PanelBorder { get { return GetBrush("PanelBorderBrush"); } }
        public static Brush OptionBorder { get { return GetBrush("OptionBorderBrush"); } }
        public static Brush OptionSelectedBorder { get { return GetBrush("OptionSelectedBorderBrush"); } }
        public static Brush CardBorder { get { return GetBrush("CardBorderBrush"); } }
        public static Brush Track { get { return GetBrush("TrackBrush"); } }
        public static Brush Input { get { return GetBrush("InputBrush"); } }
        public static Brush InputBorder { get { return GetBrush("InputBorderBrush"); } }
        public static Brush RowBorder { get { return GetBrush("RowBorderBrush"); } }
        public static Brush RowHover { get { return GetBrush("RowHoverBrush"); } }
        public static Brush RowSupported { get { return GetBrush("RowSupportedBrush"); } }
        public static Brush TabActive { get { return GetBrush("TabActiveBrush"); } }
        public static Brush TabActiveForeground { get { return GetBrush("TabActiveForegroundBrush"); } }
        public static Brush TabInactiveForeground { get { return GetBrush("TabInactiveForegroundBrush"); } }
        public static Brush GhostHover { get { return GetBrush("GhostHoverBrush"); } }
        public static Brush GhostPressed { get { return GetBrush("GhostPressedBrush"); } }
        public static Brush SegmentTrack { get { return GetBrush("SegmentTrackBrush"); } }
        public static Brush SegmentThumb { get { return GetBrush("SegmentThumbBrush"); } }
        public static Brush SegmentThumbFg { get { return GetBrush("SegmentThumbFgBrush"); } }

        public static LinearGradientBrush CardBackground { get { return (LinearGradientBrush)GetBrush("CardBackgroundBrush"); } }
        public static LinearGradientBrush CardHoverBackground { get { return (LinearGradientBrush)GetBrush("CardHoverBackgroundBrush"); } }

        public static Color LevelColor(int? percent, bool charging)
        {
            if (charging) return AccentColor;
            if (!percent.HasValue) return MutedColor;
            if (percent.Value <= 15) return DangerColor;
            if (percent.Value <= 35) return WarnColor;
            return SuccessColor;
        }

        public static Brush LevelBrush(int? percent, bool charging)
        {
            Color color = LevelColor(percent, charging);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush WithAlpha(Color color, byte alpha)
        {
            var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Brush GetBrush(string key)
        {
            Brush brush = ThemeManager.GetResource(key) as Brush;
            return brush ?? Brushes.Transparent;
        }

        private static Color GetColor(string key)
        {
            var brush = ThemeManager.GetResource(key) as SolidColorBrush;
            return brush == null ? Colors.Gray : brush.Color;
        }
    }
}
