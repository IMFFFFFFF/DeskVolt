using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Drawing = System.Drawing;

namespace DeskVolt
{
    /// <summary>
    /// FlClash x Windows 11 Fluent hover flyout shown while the cursor rests on
    /// the tray icon: pure vector icons, animated capsule bars and usage estimate.
    /// </summary>
    public static class TrayHoverWindow
    {
        private static readonly DropShadowEffect CardShadow = CreateShadow();
        private static Window current;

        private static DropShadowEffect CreateShadow()
        {
            var shadow = new DropShadowEffect();
            shadow.BlurRadius = 22;
            shadow.ShadowDepth = 6;
            shadow.Opacity = 0.26;
            shadow.Color = Colors.Black;
            shadow.Freeze();
            return shadow;
        }

        public static bool IsVisible
        {
            get { return current != null && current.IsVisible; }
        }

        public static void Show(int screenX, int screenY, List<DeviceReading> readings)
        {
            Hide();

            List<DeviceReading> data = readings == null
                ? new List<DeviceReading>()
                : new List<DeviceReading>(readings);
            data = DevicePriority.Sort(data);
            DeviceReading primary = TrayIconRenderer.Primary(data);

            var card = new Border();
            card.Width = 316;
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(16);
            card.Padding = new Thickness(12);
            card.Effect = CardShadow;
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);
            card.SnapsToDevicePixels = true;

            var root = new StackPanel();
            root.Children.Add(BuildHeader(data, primary));

            var divider = new Border();
            divider.Height = 1;
            divider.Background = Theme.RowBorder;
            divider.Margin = new Thickness(2, 9, 2, 9);
            root.Children.Add(divider);

            if (data.Count == 0)
            {
                var emptyBox = new Border();
                emptyBox.Background = Theme.CardHigh;
                emptyBox.CornerRadius = new CornerRadius(11);
                emptyBox.Padding = new Thickness(12, 12, 12, 12);
                var empty = Text("未发现无线电量设备", 12, Theme.Muted, FontWeights.Normal);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                emptyBox.Child = empty;
                root.Children.Add(emptyBox);
            }
            else
            {
                int shown = 0;
                foreach (DeviceReading reading in data)
                {
                    if (shown >= 6)
                    {
                        var more = Text("还有 " + (data.Count - shown) + " 台设备", 11, Theme.Muted, FontWeights.Normal);
                        more.HorizontalAlignment = HorizontalAlignment.Center;
                        more.Margin = new Thickness(0, 6, 0, 2);
                        root.Children.Add(more);
                        break;
                    }
                    UIElement row = BuildRow(reading, primary, data.Count, shown > 0);
                    root.Children.Add(row);
                    shown++;
                }
            }

            card.Child = root;

            var slide = new TranslateTransform(0, 10);
            var scale = new ScaleTransform(0.965, 0.965);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(slide);

            var host = new Grid();
            host.Margin = new Thickness(12);
            host.RenderTransformOrigin = new Point(0.5, 0.85);
            host.RenderTransform = tg;
            host.Children.Add(card);

            var hover = new Window();
            hover.WindowStyle = WindowStyle.None;
            hover.ResizeMode = ResizeMode.NoResize;
            hover.AllowsTransparency = true;
            hover.Background = Brushes.Transparent;
            hover.ShowInTaskbar = false;
            hover.Topmost = true;
            hover.ShowActivated = false;
            hover.Focusable = false;
            hover.IsHitTestVisible = false;
            hover.SizeToContent = SizeToContent.WidthAndHeight;
            hover.WindowStartupLocation = WindowStartupLocation.Manual;
            hover.Content = host;
            hover.Opacity = 0;
            hover.Closed += (s, e) =>
            {
                if (ReferenceEquals(current, hover)) current = null;
            };

            current = hover;
            hover.Show();
            hover.UpdateLayout();
            Position(hover, screenX, screenY);

            FluentMotion.AnimateFlyoutIn(hover, slide, scale, 10);
        }

        private static UIElement BuildHeader(List<DeviceReading> readings, DeviceReading primary)
        {
            var header = new Grid();
            header.Margin = new Thickness(2, 0, 2, 0);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;

            var badge = new Border();
            badge.Width = 22;
            badge.Height = 22;
            badge.CornerRadius = new CornerRadius(7);
            badge.Background = Theme.Accent;
            badge.Child = VectorIcons.Bolt(12, Theme.FabForeground);
            brand.Children.Add(badge);

            var title = Text("DeskVolt", 13, Theme.Text, FontWeights.SemiBold);
            title.Margin = new Thickness(8, 0, 0, 0);
            brand.Children.Add(title);
            header.Children.Add(brand);

            var countPill = new Border();
            countPill.Background = Theme.CardHigh;
            countPill.CornerRadius = new CornerRadius(8);
            countPill.Padding = new Thickness(8, 3, 8, 3);
            countPill.HorizontalAlignment = HorizontalAlignment.Right;
            countPill.VerticalAlignment = VerticalAlignment.Center;
            string subtitleText = readings.Count == 0
                ? "0 台设备"
                : (primary != null && primary.Percent.HasValue
                    ? readings.Count + " 台 · 优先 " + primary.Percent.Value + "%"
                    : readings.Count + " 台设备");
            countPill.Child = Text(subtitleText, 11, Theme.Secondary, FontWeights.Normal);
            Grid.SetColumn(countPill, 1);
            header.Children.Add(countPill);
            return header;
        }

        private static UIElement BuildRow(DeviceReading reading, DeviceReading primary, int count, bool addTopMargin)
        {
            bool mutedVisual = reading.Asleep || reading.BatteryUnavailable || reading.FromCache || reading.Disconnected;
            Color color = mutedVisual ? Theme.MutedColor : TrayIconRenderer.ColorFor(reading);
            Brush colorBrush = mutedVisual ? Theme.Muted : Theme.Frozen(color);
            bool isPrimary = count > 1 && primary != null && primary.Percent.HasValue && ReferenceEquals(reading, primary);

            var box = new Border();
            box.Background = Theme.CardHigh;
            box.CornerRadius = new CornerRadius(12);
            box.Padding = new Thickness(11, 9, 11, 9);
            box.BorderThickness = new Thickness(1);
            box.BorderBrush = isPrimary ? Theme.WithAlpha(Theme.AccentColor, 100) : Brushes.Transparent;
            if (addTopMargin) box.Margin = new Thickness(0, 7, 0, 0);

            var stack = new StackPanel();

            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconWrap = new Border();
            iconWrap.VerticalAlignment = VerticalAlignment.Center;
            iconWrap.Margin = new Thickness(0, 0, 8, 0);
            iconWrap.Child = VectorIcons.ForDevice(reading.Kind, 15, colorBrush, 1.9);
            top.Children.Add(iconWrap);

            var nameRow = new StackPanel();
            nameRow.Orientation = Orientation.Horizontal;
            nameRow.VerticalAlignment = VerticalAlignment.Center;
            var name = Text(reading.Name, 12.5, Theme.Text, FontWeights.SemiBold);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.MaxWidth = isPrimary ? 142 : 176;
            nameRow.Children.Add(name);
            if (isPrimary)
            {
                var pBadge = new Border();
                pBadge.Background = Theme.Pill;
                pBadge.CornerRadius = new CornerRadius(6);
                pBadge.Padding = new Thickness(6, 1.5, 6, 1.5);
                pBadge.Margin = new Thickness(6, 0, 0, 0);
                pBadge.VerticalAlignment = VerticalAlignment.Center;
                pBadge.Child = Text("优先", 10, Theme.PillForeground, FontWeights.Medium);
                nameRow.Children.Add(pBadge);
            }
            Grid.SetColumn(nameRow, 1);
            top.Children.Add(nameRow);

            string value = reading.Percent.HasValue
                ? reading.Percent.Value + "%"
                : (reading.Asleep ? "休眠" : "—");
            var valueText = new TextBlock();
            valueText.Text = value;
            valueText.FontFamily = Theme.NumberFont;
            valueText.FontSize = 14.5;
            valueText.FontWeight = FontWeights.SemiBold;
            valueText.Foreground = reading.Percent.HasValue ? colorBrush : Theme.Muted;
            valueText.VerticalAlignment = VerticalAlignment.Center;
            TextOptions.SetTextFormattingMode(valueText, TextFormattingMode.Ideal);
            Grid.SetColumn(valueText, 2);
            top.Children.Add(valueText);
            stack.Children.Add(top);

            var barTrack = new Border();
            barTrack.Height = 6;
            barTrack.CornerRadius = new CornerRadius(3);
            barTrack.Background = Theme.Track;
            barTrack.Margin = new Thickness(0, 7, 0, 6);
            barTrack.ClipToBounds = true;

            if (reading.Percent.HasValue)
            {
                double ratio = Math.Max(0.0, Math.Min(1.0, reading.Percent.Value / 100.0));
                var fill = new Border();
                fill.Height = 6;
                fill.Width = 6;
                fill.CornerRadius = new CornerRadius(3);
                fill.Background = colorBrush;
                fill.Opacity = mutedVisual ? 0.45 : 1.0;
                fill.HorizontalAlignment = HorizontalAlignment.Left;
                barTrack.Child = fill;

                bool animated = false;
                barTrack.SizeChanged += (s, e) =>
                {
                    double trackW = e.NewSize.Width;
                    if (trackW <= 0) return;
                    double targetW = ratio <= 0 ? 0 : Math.Max(6.0, trackW * ratio);
                    if (!animated)
                    {
                        animated = true;
                        FluentMotion.AnimateDecelerate(fill, FrameworkElement.WidthProperty, Math.Min(6.0, targetW), targetW, 300, 0);
                    }
                    else
                    {
                        fill.BeginAnimation(FrameworkElement.WidthProperty, null);
                        fill.Width = targetW;
                    }
                };
            }
            stack.Children.Add(barTrack);

            var bottom = new Grid();
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string status;
            if (reading.BatteryUnavailable) status = "暂未读到电量 · 上次读数";
            else if (reading.FromCache) status = "上次读数";
            else if (reading.Asleep) status = "休眠中";
            else if (reading.Charging) status = "充电中";
            else status = "使用中";
            var statusText = Text(status, 11, Theme.Muted, FontWeights.Normal);
            statusText.TextTrimming = TextTrimming.CharacterEllipsis;
            bottom.Children.Add(statusText);

            string hoverUsage = BatteryUsage.HoverText(reading);
            if (!string.IsNullOrEmpty(hoverUsage))
            {
                var usageText = Text(hoverUsage, 11, Theme.Secondary, FontWeights.Normal);
                usageText.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(usageText, 1);
                bottom.Children.Add(usageText);
            }
            stack.Children.Add(bottom);

            box.Child = stack;
            return box;
        }

        private static TextBlock Text(string value, double size, Brush brush, FontWeight weight)
        {
            var text = new TextBlock();
            text.Text = value;
            text.FontFamily = Theme.UiFont;
            text.FontSize = size;
            text.Foreground = brush;
            text.FontWeight = weight;
            text.VerticalAlignment = VerticalAlignment.Center;
            return text;
        }

        private static void Position(Window hover, int screenX, int screenY)
        {
            try
            {
                Drawing.Rectangle work = Win32Helper.GetMonitorWorkAreaFromPoint(screenX, screenY);
                DpiScale dpi = VisualTreeHelper.GetDpi(hover);
                double scale = dpi.DpiScaleX <= 0 ? 1 : dpi.DpiScaleX;
                double x = screenX / scale;
                double y = screenY / scale;
                double width = hover.ActualWidth;
                double height = hover.ActualHeight;
                double left = work.Left / scale;
                double top = work.Top / scale;
                double right = work.Right / scale;
                double bottom = work.Bottom / scale;

                x = x - 18;
                if (x + width > right - 6) x = right - width - 6;
                if (x < left + 6) x = left + 6;
                if (y - height - 10 > top + 6) y = y - height - 10;
                else y = y + 18;
                if (y + height > bottom - 6) y = bottom - height - 6;

                hover.Left = x;
                hover.Top = y;
            }
            catch { }
        }

        public static void Hide()
        {
            Window hover = current;
            current = null;
            if (hover == null) return;
            try { hover.Close(); } catch { }
        }
    }
}
