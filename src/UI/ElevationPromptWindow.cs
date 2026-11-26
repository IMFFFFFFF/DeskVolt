using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace DeskVolt
{
    /// <summary>
    /// FlClash x Windows 11 Fluent elevation prompt shown when running at Low Integrity.
    /// </summary>
    public static class ElevationPromptWindow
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

        public static bool Show(Window owner)
        {
            bool elevate = false;

            var dialog = new Window();
            dialog.Owner = owner;
            dialog.WindowStyle = WindowStyle.None;
            dialog.ResizeMode = ResizeMode.NoResize;
            dialog.AllowsTransparency = true;
            dialog.Background = Brushes.Transparent;
            dialog.ShowInTaskbar = false;
            dialog.SizeToContent = SizeToContent.WidthAndHeight;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var card = new Border();
            card.Width = 432;
            card.Background = Theme.CardSurface;
            card.BorderBrush = Theme.PanelBorder;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(18);
            card.Padding = new Thickness(22);
            card.Effect = DialogShadow;
            TextOptions.SetTextFormattingMode(card, TextFormattingMode.Display);

            var root = new StackPanel();

            var header = new StackPanel();
            header.Orientation = Orientation.Horizontal;
            header.Margin = new Thickness(0, 0, 0, 12);

            var iconBox = new Border();
            iconBox.Width = 34;
            iconBox.Height = 34;
            iconBox.CornerRadius = new CornerRadius(10);
            iconBox.Background = Theme.WarnBg;
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Child = VectorIcons.ShieldAlert(18, Theme.Warn, 1.9);
            header.Children.Add(iconBox);

            var title = new TextBlock();
            title.Text = "需要管理员权限";
            title.FontFamily = Theme.UiFont;
            title.FontSize = 16;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.Text;
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(10, 0, 0, 0);
            header.Children.Add(title);
            root.Children.Add(header);

            var message = new TextBlock();
            message.Text = "当前程序以低权限（Low Integrity）运行，Windows 会阻止系统托盘图标注册。\n\n" +
                           "以管理员身份重新启动后，托盘图标、悬停卡片和后台运行才能正常工作。";
            message.FontFamily = Theme.UiFont;
            message.FontSize = 12.5;
            message.LineHeight = 20;
            message.Foreground = Theme.Secondary;
            message.TextWrapping = TextWrapping.Wrap;
            root.Children.Add(message);

            var note = new TextBlock();
            note.Text = "也可以选择继续以低权限运行，但关闭主窗口会直接退出。";
            note.FontFamily = Theme.UiFont;
            note.FontSize = 11.5;
            note.Foreground = Theme.Muted;
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 10, 0, 0);
            root.Children.Add(note);

            var buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 20, 0, 0);

            var low = MakeButton(owner, "继续低权限", "GhostButton");
            low.Click += (s, e) =>
            {
                elevate = false;
                dialog.Close();
            };
            buttons.Children.Add(low);

            var admin = MakeButton(owner, "以管理员身份重启", "PrimaryButton");
            admin.Margin = new Thickness(8, 0, 0, 0);
            admin.FontWeight = FontWeights.Medium;
            admin.Click += (s, e) =>
            {
                elevate = true;
                dialog.Close();
            };
            buttons.Children.Add(admin);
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
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    elevate = false;
                    dialog.Close();
                }
            };

            dialog.ShowDialog();
            return elevate;
        }

        private static Button MakeButton(Window owner, string text, string styleKey)
        {
            var button = new Button();
            button.Content = text;
            button.MinWidth = 96;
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
