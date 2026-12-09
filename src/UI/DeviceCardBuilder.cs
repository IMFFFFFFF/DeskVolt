using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DeskVolt
{
    public sealed partial class UiController
    {
        private void RenderCards(List<DeviceReading> readings)
        {
            cardsDirty = false;
            cardPanel.Children.Clear();
            int index = 0;

            foreach (DeviceReading reading in readings)
            {
                TranslateTransform lift;
                ScaleTransform pressScale;
                Border card = BuildCard(reading, out lift, out pressScale);
                cardPanel.Children.Add(card);
                card.Opacity = 0;
                lift.Y = 14;

                double delayMs = Math.Min(index * 36.0, 220.0);
                FluentMotion.AnimateDecelerate(card, UIElement.OpacityProperty, 0.0, 1.0, 220, delayMs);
                FluentMotion.AnimateDecelerate(lift, TranslateTransform.YProperty, 14.0, 0.0, 260, delayMs);
                index++;
            }

            bool empty = readings.Count == 0;
            if (!showingDevices && !showingSettings)
            {
                emptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                cardScroll.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            }
            UpdateCardLayout();
            cardScroll.Dispatcher.BeginInvoke(new Action(UpdateCardLayout), System.Windows.Threading.DispatcherPriority.Loaded);
            cardScroll.Dispatcher.BeginInvoke(new Action(UpdateCardLayout), System.Windows.Threading.DispatcherPriority.Render);
        }

        private void UpdateCardLayout()
        {
            if (adjustingCards || cardPanel == null || cardScroll == null) return;
            int count = cardPanel.Children.Count;
            if (count == 0) return;

            double available = cardScroll.ViewportWidth;
            if (double.IsNaN(available) || available <= 0) available = cardScroll.ActualWidth;
            if (double.IsNaN(available) || available <= 0) available = contentHost != null ? contentHost.ActualWidth - 10 : 0;
            if (double.IsNaN(available) || available <= 0) return;
            if (cardScroll.ComputedVerticalScrollBarVisibility == Visibility.Visible)
                available -= 12;

            const double gap = 12;
            const double minCardWidth = 285;
            const double maxCardWidth = 460;
            int maxColumns = Math.Min(3, count);
            int columns = 1;
            for (int candidate = maxColumns; candidate >= 1; candidate--)
            {
                double width = (available - gap * (candidate - 1)) / candidate;
                if (width >= minCardWidth) { columns = candidate; break; }
            }

            double cardWidth = Math.Floor((available - gap * (columns - 1)) / columns);
            if (cardWidth > maxCardWidth) cardWidth = maxCardWidth;
            if (cardWidth < 1) return;

            adjustingCards = true;
            try
            {
                int idx = 0;
                foreach (UIElement child in cardPanel.Children)
                {
                    var card = child as Border;
                    if (card != null)
                    {
                        card.Width = cardWidth;
                        bool lastInRow = (idx % columns) == (columns - 1);
                        card.Margin = new Thickness(0, 0, lastInRow ? 0 : gap, gap);
                        idx++;
                    }
                }
                cardPanel.HorizontalAlignment = HorizontalAlignment.Left;
            }
            finally { adjustingCards = false; }
        }

        private Border BuildCard(DeviceReading reading, out TranslateTransform liftTransform, out ScaleTransform scaleTransform)
        {
            bool disconnected = reading.Disconnected;
            bool mutedVisual = disconnected || reading.Asleep || reading.BatteryUnavailable || reading.FromCache;
            bool lowBattery = !mutedVisual && !reading.Charging && reading.Percent.HasValue && reading.Percent.Value <= 15;
            Color accent = mutedVisual ? Theme.MutedColor : Theme.LevelColor(reading.Percent, reading.Charging);
            Brush accentBrush = mutedVisual ? Theme.Muted : Theme.LevelBrush(reading.Percent, reading.Charging);

            liftTransform = new TranslateTransform(0, 0);
            scaleTransform = new ScaleTransform(1, 1);
            var group = new TransformGroup();
            group.Children.Add(scaleTransform);
            group.Children.Add(liftTransform);

            var card = new Border();
            card.Width = 340;
            card.Height = 204;
            card.CornerRadius = new CornerRadius(16);
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.CardBorder;
            card.BorderThickness = new Thickness(1);
            card.Margin = new Thickness(0, 0, 12, 12);
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = group;
            card.ToolTip = BuildCardTooltip(reading);
            ToolTipService.SetInitialShowDelay(card, 320);
            ToolTipService.SetShowDuration(card, 60000);

            TranslateTransform hoverLift = liftTransform;
            ScaleTransform hoverScale = scaleTransform;
            Brush hoverBorder = Theme.WithAlpha(accent, 115);

            card.MouseEnter += (s, e) =>
            {
                card.Background = Theme.CardHoverBackground;
                card.BorderBrush = hoverBorder;
                FluentMotion.AnimateDecelerate(hoverLift, TranslateTransform.YProperty, null, -2.0, 160, 0);
            };
            card.MouseLeave += (s, e) =>
            {
                card.Background = Theme.CardSurface;
                card.BorderBrush = Theme.CardBorder;
                FluentMotion.AnimateDecelerate(hoverLift, TranslateTransform.YProperty, null, 0.0, 190, 0);
                FluentMotion.AnimateDecelerate(hoverScale, ScaleTransform.ScaleXProperty, null, 1.0, 140, 0);
                FluentMotion.AnimateDecelerate(hoverScale, ScaleTransform.ScaleYProperty, null, 1.0, 140, 0);
            };

            var root = new Grid();
            root.Margin = new Thickness(17, 14, 17, 12);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header: Pure vector device icon + Name + Status badge
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBorder = new Border();
            iconBorder.Width = 36;
            iconBorder.Height = 36;
            iconBorder.CornerRadius = new CornerRadius(11);
            iconBorder.Background = mutedVisual ? Theme.CardHigh : Theme.WithAlpha(accent, ThemeManager.IsDark ? (byte)34 : (byte)24);
            iconBorder.HorizontalAlignment = HorizontalAlignment.Left;
            iconBorder.Child = VectorIcons.ForDevice(reading.Kind, 18, mutedVisual ? Theme.Muted : accentBrush, 1.85);
            header.Children.Add(iconBorder);

            var titleStack = new StackPanel();
            titleStack.Margin = new Thickness(10, 0, 8, 0);
            titleStack.VerticalAlignment = VerticalAlignment.Center;
            var name = new TextBlock();
            name.Text = reading.Name;
            name.FontSize = 14;
            name.FontWeight = FontWeights.SemiBold;
            name.Foreground = Theme.Text;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.Cursor = Cursors.Hand;
            name.ToolTip = reading.Name + "（点击可修改型号名称）";
            name.MouseLeftButtonUp += (s, e) => { e.Handled = true; PromptRenameDevice(reading); };
            var sub = new TextBlock();
            sub.Text = reading.Vendor + " · " + reading.Transport;
            sub.FontSize = 11.5;
            sub.Foreground = Theme.Muted;
            sub.Margin = new Thickness(0, 2, 0, 0);
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            titleStack.Children.Add(name);
            titleStack.Children.Add(sub);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            if (disconnected)
            {
                var delete = new Button();
                Style ghost = window.TryFindResource("GhostButton") as Style;
                if (ghost != null) delete.Style = ghost;
                delete.Content = "删除";
                delete.FontSize = 11;
                delete.Padding = new Thickness(10, 4, 10, 4);
                delete.Foreground = Theme.Muted;
                delete.VerticalAlignment = VerticalAlignment.Center;
                delete.ToolTip = "从历史设备中删除这张卡片";
                delete.Click += (s, e) => DeleteHistoryCard(reading);
                Grid.SetColumn(delete, 2);
                header.Children.Add(delete);
            }
            else
            {
                var statusPill = new Border();
                statusPill.CornerRadius = new CornerRadius(9);
                statusPill.Padding = new Thickness(9, 3, 9, 3);
                statusPill.VerticalAlignment = VerticalAlignment.Center;
                Brush pillBg, pillFg;
                if (reading.Charging) { pillBg = Theme.Pill; pillFg = Theme.PillForeground; }
                else if (lowBattery) { pillBg = Theme.DangerBg; pillFg = Theme.Danger; }
                else if (!mutedVisual && reading.Percent.HasValue && reading.Percent.Value <= 35) { pillBg = Theme.WarnBg; pillFg = Theme.Warn; }
                else { pillBg = Theme.CardHigh; pillFg = mutedVisual ? Theme.Muted : Theme.Secondary; }
                statusPill.Background = pillBg;
                var statusLabel = new TextBlock();
                statusLabel.Text = StatusText(reading);
                statusLabel.FontSize = 11;
                statusLabel.FontWeight = (reading.Charging || lowBattery) ? FontWeights.Medium : FontWeights.Normal;
                statusLabel.Foreground = pillFg;
                statusPill.Child = statusLabel;
                Grid.SetColumn(statusPill, 2);
                header.Children.Add(statusPill);
            }
            root.Children.Add(header);

            // Meter body
            var meterBox = new Border();
            meterBox.CornerRadius = new CornerRadius(12);
            meterBox.Background = Theme.CardHigh;
            meterBox.Padding = new Thickness(14, 9, 14, 9);
            meterBox.Margin = new Thickness(0, 10, 0, 8);
            meterBox.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetRow(meterBox, 1);

            var meterStack = new StackPanel();
            meterStack.VerticalAlignment = VerticalAlignment.Center;
            var topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var numRow = new StackPanel();
            numRow.Orientation = Orientation.Horizontal;
            numRow.VerticalAlignment = VerticalAlignment.Bottom;
            var number = new TextBlock();
            number.Text = reading.Percent.HasValue ? reading.Percent.Value.ToString(CultureInfo.InvariantCulture) : "—";
            number.FontFamily = Theme.NumberFont;
            number.FontSize = 31;
            number.FontWeight = FontWeights.SemiBold;
            number.Foreground = accentBrush;
            number.LineHeight = 33;
            TextOptions.SetTextFormattingMode(number, TextFormattingMode.Ideal);
            numRow.Children.Add(number);
            if (reading.Percent.HasValue)
            {
                var unit = new TextBlock();
                unit.Text = "%";
                unit.FontFamily = Theme.NumberFont;
                unit.FontSize = 13.5;
                unit.FontWeight = FontWeights.Medium;
                unit.Foreground = Theme.Muted;
                unit.VerticalAlignment = VerticalAlignment.Bottom;
                unit.Margin = new Thickness(2, 0, 0, 4);
                TextOptions.SetTextFormattingMode(unit, TextFormattingMode.Ideal);
                numRow.Children.Add(unit);
            }
            topRow.Children.Add(numRow);

            string usageLineText = BatteryUsage.CardLineText(reading);
            string chargeSummary = (!reading.BatteryUnavailable && !reading.Disconnected) ? ChargeHistory.Summary(reading) : "";
            string chargeInline = string.IsNullOrEmpty(chargeSummary) ? "" : chargeSummary.Replace("\n", " · ");

            string primaryRight = "";
            string subLine = "";
            Brush subLineBrush = Theme.Muted;

            if (!string.IsNullOrEmpty(usageLineText))
            {
                primaryRight = usageLineText;
                if (!string.IsNullOrEmpty(chargeInline)) { subLine = chargeInline; subLineBrush = Theme.Secondary; }
            }
            else if (reading.Charging || (reading.Full && !mutedVisual))
            {
                primaryRight = chargeInline;
            }
            else if (reading.Disconnected || reading.FromCache || reading.Asleep || reading.BatteryUnavailable || !reading.Percent.HasValue)
            {
                primaryRight = reading.Disconnected ? "上次记录" : (reading.FromCache ? "上次读数" : "");
                subLine = HintText(reading);
            }

            if (!string.IsNullOrEmpty(primaryRight))
            {
                var mainNote = new TextBlock();
                mainNote.Text = primaryRight;
                mainNote.FontSize = 12.5;
                mainNote.FontWeight = FontWeights.Normal;
                mainNote.Foreground = mutedVisual ? Theme.Secondary : Theme.Text;
                mainNote.HorizontalAlignment = HorizontalAlignment.Right;
                mainNote.VerticalAlignment = VerticalAlignment.Bottom;
                mainNote.TextTrimming = TextTrimming.CharacterEllipsis;
                mainNote.Margin = new Thickness(10, 0, 0, 5);
                Grid.SetColumn(mainNote, 1);
                topRow.Children.Add(mainNote);
            }
            meterStack.Children.Add(topRow);

            // True-rounded capsule progress bar with Win11 Decelerate fill
            var barTrack = new Border();
            barTrack.Height = 7;
            barTrack.CornerRadius = new CornerRadius(3.5);
            barTrack.Background = Theme.Track;
            barTrack.Margin = new Thickness(0, 9, 0, 0);
            barTrack.ClipToBounds = true;

            if (reading.Percent.HasValue)
            {
                double ratio = Math.Max(0.0, Math.Min(1.0, reading.Percent.Value / 100.0));
                var barFill = new Border();
                barFill.Height = 7;
                barFill.Width = 7;
                barFill.CornerRadius = new CornerRadius(3.5);
                barFill.Background = accentBrush;
                barFill.Opacity = mutedVisual ? 0.45 : 1.0;
                barFill.HorizontalAlignment = HorizontalAlignment.Left;
                barTrack.Child = barFill;

                bool animated = false;
                barTrack.SizeChanged += (s, e) =>
                {
                    double trackW = e.NewSize.Width;
                    if (trackW <= 0) return;
                    double targetW = ratio <= 0 ? 0 : Math.Max(7.0, trackW * ratio);
                    if (!animated)
                    {
                        animated = true;
                        FluentMotion.AnimateDecelerate(barFill, FrameworkElement.WidthProperty, Math.Min(7.0, targetW), targetW, 380, 0);
                    }
                    else
                    {
                        barFill.BeginAnimation(FrameworkElement.WidthProperty, null);
                        barFill.Width = targetW;
                    }
                };
            }
            meterStack.Children.Add(barTrack);

            if (!string.IsNullOrEmpty(subLine))
            {
                var subNote = new TextBlock();
                subNote.Text = subLine;
                subNote.FontSize = 11.5;
                subNote.Foreground = subLineBrush;
                subNote.TextTrimming = TextTrimming.CharacterEllipsis;
                subNote.Margin = new Thickness(0, 7, 0, 0);
                meterStack.Children.Add(subNote);
            }

            meterBox.Child = meterStack;
            root.Children.Add(meterBox);

            // Footer: protocol · time + "充电记录 >" with chevron slide micro-interaction
            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(footer, 2);

            var updated = new TextBlock();
            string timeText = reading.Disconnected
                ? "上次 " + LastSeenText(reading)
                : (reading.FromCache ? "上次 " : "") + reading.Updated.ToString("HH:mm");
            updated.Text = reading.Protocol + " · " + timeText;
            updated.FontSize = 11.5;
            updated.Foreground = Theme.Muted;
            updated.TextTrimming = TextTrimming.CharacterEllipsis;
            updated.VerticalAlignment = VerticalAlignment.Center;
            updated.Margin = new Thickness(0, 0, 8, 0);
            footer.Children.Add(updated);

            var footerActions = new StackPanel();
            footerActions.Orientation = Orientation.Horizontal;
            footerActions.VerticalAlignment = VerticalAlignment.Center;

            if (!disconnected && taskbarMode != 0 && !string.IsNullOrEmpty(reading.Id))
            {
                var tbBtn = new Border();
                tbBtn.CornerRadius = new CornerRadius(7);
                tbBtn.BorderThickness = new Thickness(1);
                tbBtn.Padding = new Thickness(7, 2.5, 7, 2.5);
                tbBtn.Margin = new Thickness(0, 0, 6, 0);
                tbBtn.Cursor = Cursors.Hand;
                tbBtn.VerticalAlignment = VerticalAlignment.Center;

                var tbRow = new StackPanel();
                tbRow.Orientation = Orientation.Horizontal;
                tbRow.VerticalAlignment = VerticalAlignment.Center;

                var tbIconHost = new Border();
                tbIconHost.VerticalAlignment = VerticalAlignment.Center;
                tbIconHost.Margin = new Thickness(0, 0, 4, 0);
                tbRow.Children.Add(tbIconHost);

                var tbLabel = new TextBlock();
                tbLabel.FontSize = 11;
                tbLabel.FontWeight = FontWeights.Medium;
                tbLabel.VerticalAlignment = VerticalAlignment.Center;
                tbRow.Children.Add(tbLabel);

                tbBtn.Child = tbRow;

                bool tbHovering = false;
                Action<bool, bool> applyTbState = (isHidden, hovered) =>
                {
                    if (isHidden)
                    {
                        tbBtn.Background = hovered ? Theme.RowHover : Theme.CardHigh;
                        tbBtn.BorderBrush = hovered ? Theme.PanelBorder : Theme.CardBorder;
                        Brush fg = hovered ? Theme.Secondary : Theme.Muted;
                        tbLabel.Text = "已隐藏";
                        tbLabel.Foreground = fg;
                        tbIconHost.Child = VectorIcons.EyeOff(11, fg, 2.0);
                        tbBtn.ToolTip = "已从任务栏隐藏，点击恢复显示";
                    }
                    else
                    {
                        tbBtn.Background = hovered
                            ? Theme.WithAlpha(Theme.AccentColor, ThemeManager.IsDark ? (byte)54 : (byte)36)
                            : Theme.Pill;
                        tbBtn.BorderBrush = Theme.WithAlpha(Theme.AccentColor, ThemeManager.IsDark ? (byte)112 : (byte)86);
                        tbLabel.Text = "任务栏";
                        tbLabel.Foreground = Theme.PillForeground;
                        tbIconHost.Child = VectorIcons.TaskbarDock(11, Theme.PillForeground, 2.0);
                        tbBtn.ToolTip = "当前在任务栏显示，点击隐藏";
                    }
                };

                applyTbState(TaskbarVisibility.IsHidden(reading.Id), false);
                tbBtn.MouseEnter += (s, e) => { tbHovering = true; applyTbState(TaskbarVisibility.IsHidden(reading.Id), true); };
                tbBtn.MouseLeave += (s, e) => { tbHovering = false; applyTbState(TaskbarVisibility.IsHidden(reading.Id), false); };
                tbBtn.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    bool nextHidden = !TaskbarVisibility.IsHidden(reading.Id);
                    TaskbarVisibility.SetHidden(reading.Id, nextHidden, !demoMode);
                    applyTbState(nextHidden, tbHovering);
                    if (taskbarWidget != null) taskbarWidget.Update(lastConnectedReadings);
                    ShowToast(nextHidden ? "已从任务栏隐藏：" + reading.Name : "已在任务栏显示：" + reading.Name);
                };

                footerActions.Children.Add(tbBtn);
            }

            var chargeBtn = new Border();
            chargeBtn.CornerRadius = new CornerRadius(8);
            chargeBtn.Background = Brushes.Transparent;
            chargeBtn.Padding = new Thickness(8, 3, 6, 3);
            chargeBtn.Cursor = Cursors.Hand;
            chargeBtn.VerticalAlignment = VerticalAlignment.Center;

            var chargeRow = new StackPanel();
            chargeRow.Orientation = Orientation.Horizontal;
            chargeRow.VerticalAlignment = VerticalAlignment.Center;

            var chargeRecords = new TextBlock();
            chargeRecords.Text = "充电记录";
            chargeRecords.FontSize = 11.5;
            chargeRecords.Foreground = Theme.Secondary;
            chargeRecords.VerticalAlignment = VerticalAlignment.Center;
            chargeRow.Children.Add(chargeRecords);

            var chevronSlide = new TranslateTransform(0, 0);
            var chevronHost = new Border();
            chevronHost.VerticalAlignment = VerticalAlignment.Center;
            chevronHost.Margin = new Thickness(3, 0.5, 0, 0);
            chevronHost.RenderTransform = chevronSlide;
            chevronHost.Child = VectorIcons.ChevronRight(11, Theme.Muted, 2.0);
            chargeRow.Children.Add(chevronHost);

            chargeBtn.Child = chargeRow;
            chargeBtn.MouseEnter += (s, e) =>
            {
                chargeBtn.Background = Theme.CardHigh;
                chargeRecords.Foreground = Theme.Text;
                FluentMotion.AnimateDecelerate(chevronSlide, TranslateTransform.XProperty, null, 2.5, 160, 0);
            };
            chargeBtn.MouseLeave += (s, e) =>
            {
                chargeBtn.Background = Brushes.Transparent;
                chargeRecords.Foreground = Theme.Secondary;
                FluentMotion.AnimateDecelerate(chevronSlide, TranslateTransform.XProperty, null, 0.0, 160, 0);
            };
            chargeBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; ShowChargeRecords(reading); };
            footerActions.Children.Add(chargeBtn);
            Grid.SetColumn(footerActions, 1);
            footer.Children.Add(footerActions);
            root.Children.Add(footer);

            card.Child = root;
            return card;
        }

        private void ShowChargeRecords(DeviceReading reading)
        {
            var dialog = new Window();
            dialog.Owner = window;
            dialog.WindowStyle = WindowStyle.None;
            dialog.ResizeMode = ResizeMode.NoResize;
            dialog.AllowsTransparency = true;
            dialog.Background = Brushes.Transparent;
            dialog.ShowInTaskbar = false;
            dialog.SizeToContent = SizeToContent.WidthAndHeight;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var card = new Border();
            card.Width = 480;
            card.MaxHeight = 460;
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(18);
            card.Padding = new Thickness(22, 20, 22, 18);
            card.Effect = DialogShadow;
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var titleStack = new StackPanel();
            var title = new TextBlock();
            title.Text = "充电记录";
            title.FontFamily = Theme.UiFont;
            title.FontSize = 16;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.Text;
            titleStack.Children.Add(title);

            var sub = new TextBlock();
            sub.Text = reading.Name + " · " + reading.Protocol;
            sub.FontFamily = Theme.UiFont;
            sub.FontSize = 12;
            sub.Foreground = Theme.Muted;
            sub.Margin = new Thickness(0, 3, 0, 0);
            titleStack.Children.Add(sub);
            root.Children.Add(titleStack);

            var bodyBox = new Border();
            bodyBox.Background = Theme.CardHigh;
            bodyBox.CornerRadius = new CornerRadius(12);
            bodyBox.Margin = new Thickness(0, 14, 0, 16);
            bodyBox.Padding = new Thickness(14, 12, 14, 12);
            Grid.SetRow(bodyBox, 1);

            var text = new TextBox();
            text.Text = ChargeHistory.Details(reading);
            text.IsReadOnly = true;
            text.TextWrapping = TextWrapping.Wrap;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            text.MaxHeight = 290;
            text.FontFamily = Theme.UiFont;
            text.FontSize = 12.5;
            text.Foreground = Theme.Text;
            text.Background = Brushes.Transparent;
            text.BorderThickness = new Thickness(0);
            bodyBox.Child = text;
            root.Children.Add(bodyBox);

            var closeBtn = new Button();
            Style primary = window.TryFindResource("PrimaryButton") as Style;
            if (primary != null) closeBtn.Style = primary;
            closeBtn.Content = "关闭";
            closeBtn.MinWidth = 86;
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Click += (s, e) => dialog.Close();
            Grid.SetRow(closeBtn, 2);
            root.Children.Add(closeBtn);

            card.Child = root;

            var slide = new TranslateTransform(0, 12);
            var scale = new ScaleTransform(0.965, 0.965);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(slide);

            var host = new Grid();
            host.Margin = new Thickness(16);
            host.RenderTransformOrigin = new Point(0.5, 0.5);
            host.RenderTransform = tg;
            host.Children.Add(card);

            dialog.Content = host;
            dialog.Opacity = 0;
            dialog.Loaded += (s, e) => FluentMotion.AnimateFlyoutIn(dialog, slide, scale, 12);
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; dialog.Close(); }
            };
            dialog.ShowDialog();
        }

        private void PromptRenameDevice(DeviceReading reading)
        {
            if (reading == null) return;
            var dialog = new Window();
            dialog.Owner = window;
            dialog.WindowStyle = WindowStyle.None;
            dialog.ResizeMode = ResizeMode.NoResize;
            dialog.AllowsTransparency = true;
            dialog.Background = Brushes.Transparent;
            dialog.ShowInTaskbar = false;
            dialog.SizeToContent = SizeToContent.WidthAndHeight;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var card = new Border();
            card.Width = 408;
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(18);
            card.Padding = new Thickness(22);
            card.Effect = DialogShadow;
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);

            var root = new StackPanel();
            var title = new TextBlock();
            title.Text = "修改设备型号名称";
            title.FontFamily = Theme.UiFont;
            title.FontSize = 16;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.Text;
            root.Children.Add(title);

            var sub = new TextBlock();
            sub.Text = "自定义显示名称（留空恢复默认）";
            sub.FontFamily = Theme.UiFont;
            sub.FontSize = 12;
            sub.Foreground = Theme.Secondary;
            sub.Margin = new Thickness(0, 6, 0, 0);
            root.Children.Add(sub);

            var inputBox = new Border();
            inputBox.Background = Theme.Input;
            inputBox.BorderBrush = Theme.InputBorder;
            inputBox.BorderThickness = new Thickness(1);
            inputBox.CornerRadius = new CornerRadius(9);
            inputBox.Padding = new Thickness(10, 7, 10, 7);
            inputBox.Margin = new Thickness(0, 14, 0, 0);

            var input = new TextBox();
            input.Text = reading.Name ?? "";
            input.FontFamily = Theme.UiFont;
            input.FontSize = 13;
            input.Foreground = Theme.Text;
            input.Background = Brushes.Transparent;
            input.BorderThickness = new Thickness(0);
            input.CaretBrush = Theme.Text;
            input.Loaded += (s, e) => { input.Focus(); input.SelectAll(); };
            inputBox.Child = input;
            root.Children.Add(inputBox);

            var buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 18, 0, 0);

            Style ghost = window.TryFindResource("GhostButton") as Style;
            Style primary = window.TryFindResource("PrimaryButton") as Style;

            var resetBtn = new Button();
            if (ghost != null) resetBtn.Style = ghost;
            resetBtn.Content = "恢复默认";
            resetBtn.Padding = new Thickness(13, 6.5, 13, 6.5);
            resetBtn.FontSize = 12;
            resetBtn.Click += (s, e) =>
            {
                L10n.SetCustomName(reading.Vid, reading.Pid, reading.Id, "");
                dialog.Close();
                Scan();
                ShowToast("已恢复默认设备名称");
            };
            buttons.Children.Add(resetBtn);

            var cancelBtn = new Button();
            if (ghost != null) cancelBtn.Style = ghost;
            cancelBtn.Content = "取消";
            cancelBtn.Padding = new Thickness(14, 6.5, 14, 6.5);
            cancelBtn.FontSize = 12;
            cancelBtn.Margin = new Thickness(8, 0, 0, 0);
            cancelBtn.Click += (s, e) => dialog.Close();
            buttons.Children.Add(cancelBtn);

            Action saveAction = () =>
            {
                string next = (input.Text ?? "").Trim();
                L10n.SetCustomName(reading.Vid, reading.Pid, reading.Id, next);
                dialog.Close();
                if (!string.IsNullOrEmpty(next))
                {
                    reading.Name = next;
                    if (!demoMode) DeviceHistory.Merge(lastConnectedReadings);
                    RenderCards(lastReadings);
                    if (tray != null) tray.Update(lastConnectedReadings);
                    if (taskbarWidget != null) taskbarWidget.Update(lastConnectedReadings);
                    ShowToast("已修改名称为：" + next);
                }
                else { Scan(); ShowToast("已恢复默认设备名称"); }
            };

            var saveBtn = new Button();
            if (primary != null) saveBtn.Style = primary;
            saveBtn.Content = "保存";
            saveBtn.Padding = new Thickness(16, 6.5, 16, 6.5);
            saveBtn.FontSize = 12;
            saveBtn.Margin = new Thickness(8, 0, 0, 0);
            saveBtn.Click += (s, e) => saveAction();
            buttons.Children.Add(saveBtn);

            root.Children.Add(buttons);
            card.Child = root;

            var slide = new TranslateTransform(0, 12);
            var scale = new ScaleTransform(0.965, 0.965);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(slide);

            var host = new Grid();
            host.Margin = new Thickness(16);
            host.RenderTransformOrigin = new Point(0.5, 0.5);
            host.RenderTransform = tg;
            host.Children.Add(card);
            dialog.Content = host;
            dialog.Opacity = 0;
            dialog.Loaded += (s, e) => FluentMotion.AnimateFlyoutIn(dialog, slide, scale, 12);
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; dialog.Close(); }
                else if (e.Key == Key.Enter) { e.Handled = true; saveAction(); }
            };
            dialog.ShowDialog();
        }

        private void DeleteHistoryCard(DeviceReading reading)
        {
            if (reading == null || !reading.Disconnected) return;
            DeviceHistory.Remove(reading.Id);
            lastReadings.RemoveAll(r => string.Equals(r.Id, reading.Id, StringComparison.OrdinalIgnoreCase));
            RenderCards(lastReadings);
            UpdateSummary();
            ShowToast("已从历史设备中删除 " + reading.Name);
        }

        private static string LastSeenText(DeviceReading reading)
        {
            return reading.Updated.Date == DateTime.Today
                ? reading.Updated.ToString("HH:mm")
                : reading.Updated.ToString("MM-dd HH:mm");
        }

        private static string StatusText(DeviceReading reading)
        {
            if (reading.Disconnected) return "未连接";
            if (reading.BatteryUnavailable) return "暂未读到电量";
            if (reading.Asleep) return "休眠中";
            if (reading.FromCache) return "上次读数";
            if (reading.Charging) return "充电中";
            if (reading.Full) return "已充满";
            if (!reading.Percent.HasValue) return "未读到电量";
            if (reading.Percent.Value <= 15) return "低电量";
            return "使用中";
        }

        private static string HintText(DeviceReading reading)
        {
            if (reading.BatteryUnavailable)
                return reading.FromCache && reading.Percent.HasValue
                    ? "上次 " + reading.Percent.Value + "% · " + reading.Updated.ToString("HH:mm")
                    : "等待电量回复";
            if (reading.Disconnected)
                return "最后连接 " + reading.Updated.ToString("MM-dd HH:mm");
            if (reading.Asleep)
                return reading.Percent.HasValue
                    ? "上次 " + reading.Percent.Value + "% · " + reading.Updated.ToString("HH:mm")
                    : "设备未唤醒";
            if (reading.FromCache)
                return reading.Percent.HasValue
                    ? "系统缓存 · " + reading.Updated.ToString("HH:mm")
                    : "系统缓存";
            if (!reading.Percent.HasValue) return "无电量字段";
            return "";
        }

        private static string BuildCardTooltip(DeviceReading reading)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(reading.Name);
            sb.AppendLine(reading.Vendor + " · " + reading.Transport);
            sb.AppendLine("协议：" + reading.Protocol);
            string state = "状态：" + StatusText(reading);
            if (reading.Percent.HasValue)
            {
                if (reading.Disconnected)
                    state += "（最后连接 " + reading.Updated.ToString("yyyy-MM-dd HH:mm") + "，上次电量 " + reading.Percent.Value + "%）";
                else if (reading.FromCache)
                    state += "（上次读数 " + reading.Percent.Value + "%，" + reading.Updated.ToString("HH:mm") + "）";
                else
                    state += "（" + reading.Percent.Value + "%）";
            }
            sb.AppendLine(state);
            if (reading.VoltageMv.HasValue) sb.AppendLine("电压：" + reading.VoltageMv.Value + " mV");
            if (!string.IsNullOrEmpty(reading.Note)) sb.AppendLine("说明：" + reading.Note);
            string usageTip = BatteryUsage.TooltipLine(reading);
            if (!string.IsNullOrEmpty(usageTip)) sb.AppendLine(usageTip);
            sb.AppendLine((reading.Disconnected ? "最后连接：" : reading.FromCache ? "上次更新：" : "更新：") + reading.Updated.ToString("yyyy-MM-dd HH:mm:ss"));
            if (reading.Vid != 0)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "VID:PID {0:X4}:{1:X4}", reading.Vid, reading.Pid));
            return sb.ToString().TrimEnd();
        }

        private void RenderInventory(List<InventoryRow> rows)
        {
            inventoryDirty = false;
            inventoryPanel.Children.Clear();
            List<InventoryRow> source = rows ?? new List<InventoryRow>();
            IEnumerable<InventoryRow> query = source;
            if (inventoryOnlySupported) query = query.Where(r => r != null && r.IsSupported);
            if (!string.IsNullOrEmpty(inventoryFilter)) query = query.Where(r => MatchesFilter(r, inventoryFilter));
            List<InventoryRow> filtered = query.ToList();

            inventoryCount.Text = (!inventoryOnlySupported && string.IsNullOrEmpty(inventoryFilter))
                ? "· " + source.Count + " 个接口"
                : "· 显示 " + filtered.Count + " / " + source.Count;

            if (filtered.Count == 0)
            {
                var empty = new TextBlock();
                empty.Text = source.Count == 0
                    ? "没有发现外设接口。请确认接收器已插好或蓝牙已连接。"
                    : (inventoryOnlySupported && string.IsNullOrEmpty(inventoryFilter)
                        ? "当前没有已识别电量的外设接口。"
                        : "没有匹配「" + inventoryFilter + "」的设备或接口。");
                empty.Foreground = Theme.Muted;
                empty.FontSize = 12;
                empty.Margin = new Thickness(12, 30, 0, 0);
                inventoryPanel.Children.Add(empty);
                return;
            }

            foreach (InventoryRow row in filtered)
                inventoryPanel.Children.Add(BuildInventoryRow(row));
        }

        private static bool MatchesFilter(InventoryRow row, string query)
        {
            if (row == null) return false;
            return ContainsIgnoreCase(row.Name, query) ||
                   ContainsIgnoreCase(row.VidPid, query) ||
                   ContainsIgnoreCase(row.Kind, query) ||
                   ContainsIgnoreCase(row.Status, query) ||
                   ContainsIgnoreCase(row.Usage, query);
        }

        private static bool ContainsIgnoreCase(string text, string query)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private Border BuildInventoryRow(InventoryRow row)
        {
            var border = new Border();
            border.Height = 42;
            border.CornerRadius = new CornerRadius(9);
            border.Padding = new Thickness(8, 0, 8, 0);
            border.Margin = new Thickness(0, 1.5, 0, 1.5);
            border.Background = row.IsSupported ? Theme.RowSupported : Brushes.Transparent;
            border.Cursor = Cursors.Hand;
            border.ToolTip = row.Detail;
            ToolTipService.SetInitialShowDelay(border, 400);
            ToolTipService.SetShowDuration(border, 60000);
            border.MouseEnter += (s, e) => border.Background = Theme.RowHover;
            border.MouseLeave += (s, e) => border.Background = row.IsSupported ? Theme.RowSupported : Brushes.Transparent;
            border.MouseLeftButtonUp += (s, e) => CopyText(row.Detail, "已复制该设备的诊断信息");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.65, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.95, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.4, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.9, GridUnitType.Star) });

            var nameGrid = new Grid();
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            UIElement icon = VectorIcons.InterfaceNode(13, row.IsSupported ? Theme.Accent : Theme.Muted, 1.9);
            nameGrid.Children.Add(icon);
            var name = new TextBlock();
            name.Text = row.Name;
            name.FontSize = 12.5;
            name.FontWeight = row.IsSupported ? FontWeights.Medium : FontWeights.Normal;
            name.Foreground = row.IsSupported ? Theme.Text : Theme.Secondary;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(name, 1);
            nameGrid.Children.Add(name);
            grid.Children.Add(nameGrid);

            AddCell(grid, row.Kind, 1, 12, Theme.Secondary);
            AddCell(grid, row.VidPid, 2, 12, Theme.Secondary);
            AddCell(grid, row.Usage, 3, 11.5, Theme.Muted);
            AddCell(grid, row.Interface, 4, 11.5, Theme.Muted);
            AddCell(grid, row.Reports, 5, 11, Theme.Muted);
            AddCell(grid, row.Status, 6, 11.5, row.IsSupported ? Theme.Accent : Theme.Muted);

            border.Child = grid;
            return border;
        }

        private static void AddCell(Grid grid, string text, int column, double fontSize, Brush color)
        {
            var block = new TextBlock();
            block.Text = text;
            block.FontSize = fontSize;
            block.Foreground = color;
            block.TextTrimming = TextTrimming.CharacterEllipsis;
            block.VerticalAlignment = VerticalAlignment.Center;
            block.Margin = new Thickness(4, 0, 8, 0);
            Grid.SetColumn(block, column);
            grid.Children.Add(block);
        }

        private ScanResult BuildDemoResult()
        {
            var result = new ScanResult();
            result.Seconds = 0.58;
            result.HidCount = 9;
            result.BluetoothCount = 2;

            result.Readings.Add(DemoReading("Logitech G PRO X Superlight 2", "Logitech 罗技", DeviceKind.Mouse, "2.4G 接收器", "Logitech HID++ 2.0", 14, false, false, false));
            result.Readings.Add(DemoReading("SteelSeries Arctis Nova 7", "SteelSeries 赛睿", DeviceKind.Headset, "2.4G 接收器", "SteelSeries HID", 28, false, false, false));
            result.Readings.Add(DemoReading("Razer Viper V3 Pro", "Razer 雷蛇", DeviceKind.Mouse, "2.4G 接收器", "Razer HID", 52, true, false, false));
            result.Readings.Add(DemoReading("ATK X1 V2", "ATK", DeviceKind.Mouse, "2.4G 接收器", "ATK / VXE 私有协议", 76, false, false, false));
            result.Readings.Add(DemoReading("Corsair HS80 RGB Wireless", "Corsair 海盗船", DeviceKind.Headset, "2.4G 接收器", "Corsair Slipstream", 84, false, false, false));
            result.Readings.Add(DemoReading("Sony WH-1000XM5", "蓝牙", DeviceKind.Headset, "蓝牙", "Windows 蓝牙电量", 92, false, false, false));

            AddDemoInventory(result, "Logitech G PRO X Superlight 2", "鼠标", "046D:C54D", "FF00/0002", "2", "IN 20 · OUT 20 · F 0", "电量 14% · Logitech HID++ 2.0", true);
            AddDemoInventory(result, "SteelSeries Arctis Nova 7", "耳机", "1038:2202", "FFC0/0001", "3", "IN 64 · OUT 64 · F 0", "电量 28% · SteelSeries HID", true);
            AddDemoInventory(result, "Razer Viper V3 Pro", "鼠标", "1532:00C1", "FF00/0002", "2", "IN 64 · OUT 64 · F 91", "电量 52% · Razer HID", true);
            AddDemoInventory(result, "ATK X1 V2", "鼠标", "373B:11D9", "FF02/0002", "2", "IN 17 · OUT 17 · F 0", "电量 76% · ATK / VXE 私有协议", true);
            AddDemoInventory(result, "Corsair HS80 RGB Wireless", "耳机", "1B1C:0A69", "FF42/0001", "3", "IN 64 · OUT 64 · F 0", "电量 84% · Corsair Slipstream", true);
            AddDemoInventory(result, "Sony WH-1000XM5", "耳机", "蓝牙", "BLE / 经典蓝牙", "—", "—", "电量 92% · Windows 蓝牙电量", true);
            AddDemoInventory(result, "Xbox Wireless Controller", "手柄", "XInput", "XInput 手柄", "—", "—", "电量 65% · Windows XInput", true);
            AddDemoInventory(result, "ROG OMNI Receiver", "设备", "0B05:1ACE", "FF00/0001", "2", "IN 64 · OUT 64 · F 65", "—", false);

            return result;
        }

        private static DeviceReading DemoReading(string name, string vendor, DeviceKind kind, string transport, string protocol, int percent, bool charging, bool full, bool asleep)
        {
            var reading = new DeviceReading();
            reading.Id = "demo:" + name;
            reading.Name = name; reading.Vendor = vendor; reading.Kind = kind;
            reading.Transport = transport; reading.Protocol = protocol;
            reading.Percent = percent; reading.Charging = charging; reading.Full = full; reading.Asleep = asleep;
            reading.Updated = DateTime.Now; reading.IsDemo = true;
            return reading;
        }

        private static void AddDemoInventory(ScanResult result, string name, string kind, string vidPid, string usage, string iface, string reports, string status, bool supported)
        {
            var row = new InventoryRow();
            row.Name = name; row.Kind = kind; row.VidPid = vidPid; row.Usage = usage;
            row.Interface = iface; row.Reports = reports; row.Status = status; row.IsSupported = supported;
            row.Detail = name + Environment.NewLine + "VID:PID  " + vidPid + Environment.NewLine + "用途页  " + usage + Environment.NewLine + "状态    " + status;
            result.Inventory.Add(row);
        }
    }
}
