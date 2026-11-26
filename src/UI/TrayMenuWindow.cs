using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Drawing = System.Drawing;

namespace DeskVolt
{
    /// <summary>
    /// FlClash x Windows 11 Fluent tray context menu with vector icons,
    /// clean device rows, and a 3-button bottom action bar.
    /// </summary>
    public static class TrayMenuWindow
    {
        private static readonly DropShadowEffect CardShadow = CreateShadow();
        private static Window current;

        private static DropShadowEffect CreateShadow()
        {
            var shadow = new DropShadowEffect();
            shadow.BlurRadius = 24;
            shadow.ShadowDepth = 7;
            shadow.Opacity = 0.28;
            shadow.Color = Colors.Black;
            shadow.Freeze();
            return shadow;
        }

        public static void Show(int screenX, int screenY, List<DeviceReading> readings, Action open, Action refresh, Action exit)
        {
            CloseCurrent();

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
            TextOptions.SetTextRenderingMode(card, TextRenderingMode.ClearType);
            card.SnapsToDevicePixels = true;

            var root = new StackPanel();
            root.Children.Add(BuildHeader(data, primary));

            if (data.Count == 0)
            {
                var emptyBox = new Border();
                emptyBox.Background = Theme.CardHigh;
                emptyBox.CornerRadius = new CornerRadius(11);
                emptyBox.Padding = new Thickness(12, 12, 12, 12);
                emptyBox.Margin = new Thickness(0, 9, 0, 2);
                var empty = Text("未发现无线电量设备", 12, Theme.Muted, FontWeights.Normal);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                emptyBox.Child = empty;
                root.Children.Add(emptyBox);
            }
            else
            {
                var list = new StackPanel();
                list.Margin = new Thickness(0, 9, 0, 0);
                int idx = 0;
                foreach (DeviceReading reading in data)
                {
                    list.Children.Add(BuildDeviceRow(reading, idx > 0, open));
                    idx++;
                }
                if (data.Count > 5)
                {
                    var scroll = new ScrollViewer();
                    scroll.MaxHeight = 270;
                    scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                    scroll.Content = list;
                    root.Children.Add(scroll);
                }
                else
                {
                    root.Children.Add(list);
                }
            }

            var sep = new Border();
            sep.Height = 1;
            sep.Background = Theme.RowBorder;
            sep.Margin = new Thickness(2, 10, 2, 10);
            root.Children.Add(sep);

            var actions = new Grid();
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            UIElement openBtn = BuildPillAction(0, "主界面", open, true, false);
            Grid.SetColumn(openBtn, 0);
            actions.Children.Add(openBtn);

            UIElement refreshBtn = BuildPillAction(1, "刷新", refresh, false, false);
            Grid.SetColumn(refreshBtn, 2);
            actions.Children.Add(refreshBtn);

            UIElement exitBtn = BuildPillAction(2, "退出", exit, false, true);
            Grid.SetColumn(exitBtn, 4);
            actions.Children.Add(exitBtn);
            root.Children.Add(actions);

            card.Child = root;

            var slide = new TranslateTransform(0, 10);
            var scale = new ScaleTransform(0.965, 0.965);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(slide);

            var shadowHost = new Grid();
            shadowHost.Margin = new Thickness(12);
            shadowHost.RenderTransformOrigin = new Point(0.5, 0.85);
            shadowHost.RenderTransform = tg;
            shadowHost.Children.Add(card);

            var menu = new Window();
            menu.WindowStyle = WindowStyle.None;
            menu.ResizeMode = ResizeMode.NoResize;
            menu.AllowsTransparency = true;
            menu.Background = Brushes.Transparent;
            menu.ShowInTaskbar = false;
            menu.Topmost = true;
            menu.SizeToContent = SizeToContent.WidthAndHeight;
            menu.WindowStartupLocation = WindowStartupLocation.Manual;
            menu.ShowActivated = true;
            menu.Content = shadowHost;
            menu.Opacity = 0;
            menu.Deactivated += (s, e) =>
            {
                if (ReferenceEquals(current, menu)) CloseCurrent();
            };
            menu.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    CloseCurrent();
                }
            };
            menu.Closed += (s, e) =>
            {
                if (ReferenceEquals(current, menu)) current = null;
            };

            current = menu;
            menu.Show();
            menu.UpdateLayout();
            Position(menu, screenX, screenY);

            FluentMotion.AnimateFlyoutIn(menu, slide, scale, 10);

            menu.Activate();
            menu.Focus();
        }

        private static UIElement BuildHeader(List<DeviceReading> readings, DeviceReading primary)
        {
            var header = new Grid();
            header.Margin = new Thickness(2, 1, 2, 0);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;
            var badge = new Border();
            badge.Width = 20;
            badge.Height = 20;
            badge.CornerRadius = new CornerRadius(6);
            badge.Background = Theme.Accent;
            badge.Child = VectorIcons.Bolt(11, Theme.FabForeground);
            brand.Children.Add(badge);

            var title = Text("无线设备电量", 13, Theme.Text, FontWeights.SemiBold);
            title.Margin = new Thickness(7, 0, 0, 0);
            brand.Children.Add(title);
            header.Children.Add(brand);

            var pill = new Border();
            pill.Background = Theme.Pill;
            pill.CornerRadius = new CornerRadius(8);
            pill.Padding = new Thickness(8, 2.5, 8, 2.5);
            string sub = primary != null && primary.Percent.HasValue
                ? "优先 " + primary.Percent.Value + "%"
                : readings.Count + " 台设备";
            pill.Child = Text(sub, 11, Theme.PillForeground, FontWeights.Medium);
            Grid.SetColumn(pill, 1);
            header.Children.Add(pill);
            return header;
        }

        private static UIElement BuildDeviceRow(DeviceReading reading, bool addTopMargin, Action open)
        {
            bool mutedVisual = reading.Asleep || reading.BatteryUnavailable || reading.FromCache || reading.Disconnected;
            Color color = mutedVisual ? Theme.MutedColor : TrayIconRenderer.ColorFor(reading);
            Brush colorBrush = mutedVisual ? Theme.Muted : Theme.Frozen(color);

            var row = new Border();
            row.CornerRadius = new CornerRadius(11);
            row.Padding = new Thickness(10, 8, 10, 8);
            row.Background = Theme.CardHigh;
            row.Cursor = Cursors.Hand;
            if (addTopMargin) row.Margin = new Thickness(0, 6, 0, 0);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconWrap = new Border();
            iconWrap.HorizontalAlignment = HorizontalAlignment.Left;
            iconWrap.VerticalAlignment = VerticalAlignment.Center;
            iconWrap.Child = VectorIcons.ForDevice(reading.Kind, 15, colorBrush, 1.9);
            grid.Children.Add(iconWrap);

            var texts = new StackPanel();
            texts.VerticalAlignment = VerticalAlignment.Center;
            texts.Margin = new Thickness(2, 0, 8, 0);

            var name = Text(reading.Name, 12.5, Theme.Text, FontWeights.SemiBold);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.MaxWidth = 175;
            texts.Children.Add(name);

            string usage = BatteryUsage.HoverText(reading);
            string sub;
            if (!string.IsNullOrEmpty(usage)) sub = usage;
            else if (reading.Charging) sub = "正在充电";
            else if (reading.BatteryUnavailable) sub = "暂未读到电量";
            else if (reading.FromCache) sub = "上次读数";
            else if (reading.Asleep) sub = "休眠中";
            else sub = reading.Transport;
            var subText = Text(sub, 11, Theme.Muted, FontWeights.Normal);
            subText.Margin = new Thickness(0, 2, 0, 0);
            subText.TextTrimming = TextTrimming.CharacterEllipsis;
            texts.Children.Add(subText);
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);

            var pctPill = new Border();
            pctPill.Background = Theme.CardSurface;
            pctPill.BorderBrush = Theme.PanelBorder;
            pctPill.BorderThickness = new Thickness(1);
            pctPill.CornerRadius = new CornerRadius(8);
            pctPill.Padding = new Thickness(8, 3, 8, 3);
            pctPill.VerticalAlignment = VerticalAlignment.Center;
            string value = reading.Percent.HasValue ? reading.Percent.Value + "%" : (reading.Asleep ? "休眠" : "—");
            var valText = new TextBlock();
            valText.Text = value;
            valText.FontFamily = Theme.NumberFont;
            valText.FontSize = 12.5;
            valText.FontWeight = FontWeights.SemiBold;
            valText.Foreground = reading.Percent.HasValue ? colorBrush : Theme.Muted;
            TextOptions.SetTextFormattingMode(valText, TextFormattingMode.Ideal);
            pctPill.Child = valText;
            Grid.SetColumn(pctPill, 2);
            grid.Children.Add(pctPill);

            row.Child = grid;
            row.MouseEnter += (s, e) => row.Background = Theme.GhostHover;
            row.MouseLeave += (s, e) => row.Background = Theme.CardHigh;
            row.MouseLeftButtonUp += (s, e) => Run(open);
            return row;
        }

        private static UIElement BuildPillAction(int iconKind, string label, Action action, bool primary, bool danger)
        {
            Brush normalBg = primary ? Theme.Accent : (danger ? Theme.DangerBg : Theme.CardHigh);
            Brush hoverBg = primary ? Theme.TabActive : (danger ? Theme.WithAlpha(Theme.DangerColor, 46) : Theme.GhostHover);
            Brush normalFg = primary ? Theme.FabForeground : (danger ? Theme.Danger : Theme.Text);
            Brush hoverFg = primary ? Theme.TabActiveForeground : normalFg;

            var btn = new Border();
            btn.CornerRadius = new CornerRadius(10);
            btn.Padding = new Thickness(6, 7.5, 6, 7.5);
            btn.Background = normalBg;
            btn.Cursor = Cursors.Hand;

            var stack = new StackPanel();
            stack.Orientation = Orientation.Horizontal;
            stack.HorizontalAlignment = HorizontalAlignment.Center;
            stack.VerticalAlignment = VerticalAlignment.Center;

            var iconHost = new Border();
            iconHost.VerticalAlignment = VerticalAlignment.Center;
            iconHost.Child = CreateActionIcon(iconKind, normalFg);
            stack.Children.Add(iconHost);

            var text = Text(label, 12, normalFg, primary ? FontWeights.Medium : FontWeights.Normal);
            text.Margin = new Thickness(5, 0, 0, 0);
            stack.Children.Add(text);

            btn.Child = stack;
            btn.MouseEnter += (s, e) =>
            {
                btn.Background = hoverBg;
                iconHost.Child = CreateActionIcon(iconKind, hoverFg);
                text.Foreground = hoverFg;
            };
            btn.MouseLeave += (s, e) =>
            {
                btn.Background = normalBg;
                iconHost.Child = CreateActionIcon(iconKind, normalFg);
                text.Foreground = normalFg;
            };
            btn.MouseLeftButtonUp += (s, e) => Run(action);
            return btn;
        }

        private static UIElement CreateActionIcon(int kind, Brush stroke)
        {
            if (kind == 0) return VectorIcons.AppWindow(13, stroke, 2.0);
            if (kind == 1) return VectorIcons.Refresh(13, stroke, 2.1);
            return VectorIcons.Close(12, stroke, 2.1);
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

        private static void Run(Action action)
        {
            CloseCurrent();
            if (action != null) action();
        }

        private static void Position(Window menu, int screenX, int screenY)
        {
            try
            {
                Drawing.Rectangle work = Win32Helper.GetMonitorWorkAreaFromPoint(screenX, screenY);
                DpiScale dpi = VisualTreeHelper.GetDpi(menu);
                double scale = dpi.DpiScaleX <= 0 ? 1 : dpi.DpiScaleX;
                double x = screenX / scale;
                double y = screenY / scale;
                double width = menu.ActualWidth;
                double height = menu.ActualHeight;
                double left = work.Left / scale;
                double top = work.Top / scale;
                double right = work.Right / scale;
                double bottom = work.Bottom / scale;

                if (x + width > right - 6) x = right - width - 6;
                if (x < left + 6) x = left + 6;
                if (y + height > bottom - 6) y = y - height - 6;
                else y += 6;
                if (y < top + 6) y = top + 6;

                menu.Left = x;
                menu.Top = y;
            }
            catch { }
        }

        private static void CloseCurrent()
        {
            Window menu = current;
            current = null;
            if (menu == null) return;
            try { menu.Close(); } catch { }
        }
    }
}
