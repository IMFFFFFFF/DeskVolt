using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace DeskVolt
{
    public enum CloseChoice
    {
        Cancel,
        Tray,
        Exit
    }

    /// <summary>
    /// FlClash x Windows 11 Fluent close confirmation dialog with Flyout entrance animation.
    /// </summary>
    public static class CloseConfirmWindow
    {
        private static readonly DropShadowEffect DialogShadow = CreateShadow();

        private static DropShadowEffect CreateShadow()
        {
            var shadow = new DropShadowEffect();
            shadow.BlurRadius = 28;
            shadow.ShadowDepth = 8;
            shadow.Opacity = 0.28;
            shadow.Color = Colors.Black;
            shadow.Freeze();
            return shadow;
        }

        public static CloseChoice Show(Window owner, out bool remember)
        {
            CloseChoice result = CloseChoice.Cancel;
            bool rememberChoice = false;

            var card = new Border();
            card.Width = 412;
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(18);
            card.Padding = new Thickness(22);
            card.Effect = DialogShadow;
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);

            var root = new StackPanel();

            var title = new TextBlock();
            title.Text = "关闭 DeskVolt";
            title.FontFamily = Theme.UiFont;
            title.FontSize = 16;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.Text;
            root.Children.Add(title);

            var message = new TextBlock();
            message.Text = "最小化到托盘继续监测，或直接退出？";
            message.FontFamily = Theme.UiFont;
            message.FontSize = 12.5;
            message.Foreground = Theme.Secondary;
            message.TextWrapping = TextWrapping.Wrap;
            message.Margin = new Thickness(0, 7, 0, 0);
            root.Children.Add(message);

            var rememberBox = new CheckBox();
            rememberBox.Content = "记住我的选择，下次不再询问";
            rememberBox.FontFamily = Theme.UiFont;
            rememberBox.FontSize = 12;
            rememberBox.Foreground = Theme.Text;
            rememberBox.Margin = new Thickness(0, 15, 0, 0);
            root.Children.Add(rememberBox);

            var buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 20, 0, 0);

            var cancel = MakeButton(owner, "取消", "GhostButton");
            cancel.Click += (s, e) =>
            {
                result = CloseChoice.Cancel;
                rememberChoice = false;
                CloseDialog(owner);
            };
            buttons.Children.Add(cancel);

            var exit = MakeButton(owner, "退出程序", "GhostButton");
            exit.Foreground = Theme.Danger;
            exit.Margin = new Thickness(8, 0, 0, 0);
            exit.Click += (s, e) =>
            {
                result = CloseChoice.Exit;
                rememberChoice = rememberBox.IsChecked == true;
                CloseDialog(owner);
            };
            buttons.Children.Add(exit);

            var tray = MakeButton(owner, "关闭到托盘", "PrimaryButton");
            tray.Margin = new Thickness(8, 0, 0, 0);
            tray.FontWeight = FontWeights.Medium;
            tray.Click += (s, e) =>
            {
                result = CloseChoice.Tray;
                rememberChoice = rememberBox.IsChecked == true;
                CloseDialog(owner);
            };
            buttons.Children.Add(tray);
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

            var dialog = new Window();
            dialog.Owner = owner;
            dialog.WindowStyle = WindowStyle.None;
            dialog.ResizeMode = ResizeMode.NoResize;
            dialog.AllowsTransparency = true;
            dialog.Background = Brushes.Transparent;
            dialog.ShowInTaskbar = false;
            dialog.SizeToContent = SizeToContent.WidthAndHeight;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.Content = host;
            dialog.Opacity = 0;
            dialog.Loaded += (s, e) => FluentMotion.AnimateFlyoutIn(dialog, slide, scale, 12);
            dialog.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    result = CloseChoice.Cancel;
                    dialog.Close();
                }
            };

            owner.Tag = dialog;
            dialog.ShowDialog();
            owner.Tag = null;

            remember = rememberChoice;
            return result;
        }

        private static void CloseDialog(Window owner)
        {
            Window dialog = owner.Tag as Window;
            if (dialog != null) dialog.Close();
        }

        private static Button MakeButton(Window owner, string text, string styleKey)
        {
            var button = new Button();
            button.Content = text;
            button.MinWidth = 86;
            button.Padding = new Thickness(14, 6.5, 14, 6.5);
            button.FontFamily = Theme.UiFont;
            button.FontSize = 12;
            try
            {
                Style style = owner.TryFindResource(styleKey) as Style;
                if (style != null) button.Style = style;
            }
            catch { }
            return button;
        }
    }
}
