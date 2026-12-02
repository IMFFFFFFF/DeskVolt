using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DeskVolt
{
    /// <summary>
    /// Windows 11 Fluent Design / WinUI 3 motion primitives and crisp pure-vector
    /// icon builders. All KeySpline and Geometry instances are frozen for zero-GC reuse.
    /// </summary>
    public static class FluentMotion
    {
        public static readonly KeySpline Decelerate = CreateSpline(0.1, 0.9, 0.2, 1.0);
        public static readonly KeySpline FastOutSlowIn = CreateSpline(0.8, 0.0, 0.2, 1.0);
        public static readonly KeySpline SoftOut = CreateSpline(0.16, 1.0, 0.3, 1.0);
        public static readonly CubicEase EaseOut = CreateEase(EasingMode.EaseOut);

        private static KeySpline CreateSpline(double x1, double y1, double x2, double y2)
        {
            var spline = new KeySpline(x1, y1, x2, y2);
            spline.Freeze();
            return spline;
        }

        private static CubicEase CreateEase(EasingMode mode)
        {
            var ease = new CubicEase();
            ease.EasingMode = mode;
            ease.Freeze();
            return ease;
        }

        public static DoubleAnimationUsingKeyFrames SplineAnim(double? from, double to, double durationMs, KeySpline spline, double delayMs)
        {
            var anim = new DoubleAnimationUsingKeyFrames();
            if (delayMs > 0) anim.BeginTime = TimeSpan.FromMilliseconds(delayMs);
            if (from.HasValue)
            {
                anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(from.Value, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            }
            anim.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)), spline));
            return anim;
        }

        public static void AnimateDecelerate(IAnimatable target, DependencyProperty property, double? from, double to, double durationMs, double delayMs)
        {
            if (target == null) return;
            target.BeginAnimation(property, SplineAnim(from, to, durationMs, Decelerate, delayMs));
        }

        public static void AnimateFastOutSlowIn(IAnimatable target, DependencyProperty property, double? from, double to, double durationMs)
        {
            if (target == null) return;
            target.BeginAnimation(property, SplineAnim(from, to, durationMs, FastOutSlowIn, 0));
        }

        /// <summary>
        /// Windows 11 NavigationView iconic vertical accent pill glide with subtle
        /// mid-flight stretch-and-settle.
        /// </summary>
        public static void AnimateNavIndicator(TranslateTransform translate, ScaleTransform scale, double targetY, bool animate)
        {
            if (translate == null) return;
            if (!animate)
            {
                translate.BeginAnimation(TranslateTransform.YProperty, null);
                translate.Y = targetY;
                if (scale != null)
                {
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    scale.ScaleY = 1.0;
                }
                return;
            }

            double currentY = translate.Y;
            double delta = Math.Abs(targetY - currentY);
            translate.BeginAnimation(TranslateTransform.YProperty,
                SplineAnim(null, targetY, 230, FastOutSlowIn, 0));

            if (scale != null && delta > 4)
            {
                var stretch = new DoubleAnimationUsingKeyFrames();
                stretch.KeyFrames.Add(new SplineDoubleKeyFrame(1.55, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(95)), FastOutSlowIn));
                stretch.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(245)), Decelerate));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, stretch);
            }
        }

        /// <summary>
        /// Windows 11 Entrance / Drill-In page transition: gentle upward glide + subtle scale + fade.
        /// </summary>
        public static void AnimatePageEntrance(UIElement host, TranslateTransform slide, ScaleTransform scale)
        {
            if (host == null) return;
            AnimateDecelerate(host, UIElement.OpacityProperty, 0.0, 1.0, 190, 0);
            if (slide != null) AnimateDecelerate(slide, TranslateTransform.YProperty, 16.0, 0.0, 250, 0);
            if (scale != null)
            {
                AnimateDecelerate(scale, ScaleTransform.ScaleXProperty, 0.988, 1.0, 250, 0);
                AnimateDecelerate(scale, ScaleTransform.ScaleYProperty, 0.988, 1.0, 250, 0);
            }
        }

        /// <summary>
        /// Windows 11 Fluent flyout pop-in for tray hover cards, menus, and dialogs.
        /// </summary>
        public static void AnimateFlyoutIn(Window window, TranslateTransform slide, ScaleTransform scale, double startOffsetY)
        {
            if (window != null) AnimateDecelerate(window, Window.OpacityProperty, 0.0, 1.0, 150, 0);
            if (slide != null) AnimateDecelerate(slide, TranslateTransform.YProperty, startOffsetY, 0.0, 200, 0);
            if (scale != null)
            {
                AnimateDecelerate(scale, ScaleTransform.ScaleXProperty, 0.965, 1.0, 200, 0);
                AnimateDecelerate(scale, ScaleTransform.ScaleYProperty, 0.965, 1.0, 200, 0);
            }
        }

        /// <summary>
        /// Win11 segmented control sliding pill thumb.
        /// </summary>
        public static void AnimateSegmentThumb(Border thumb, TranslateTransform translate, double targetX, double targetWidth, bool animate)
        {
            if (thumb == null || translate == null || targetWidth <= 0) return;
            if (!animate || thumb.Width <= 0 || double.IsNaN(thumb.Width))
            {
                translate.BeginAnimation(TranslateTransform.XProperty, null);
                thumb.BeginAnimation(FrameworkElement.WidthProperty, null);
                translate.X = targetX;
                thumb.Width = targetWidth;
                return;
            }
            translate.BeginAnimation(TranslateTransform.XProperty, SplineAnim(null, targetX, 210, FastOutSlowIn, 0));
            thumb.BeginAnimation(FrameworkElement.WidthProperty, SplineAnim(null, targetWidth, 210, FastOutSlowIn, 0));
        }

        public static void AnimatePulse(ScaleTransform scale, double peakScale)
        {
            if (scale == null) return;
            var anim = new DoubleAnimationUsingKeyFrames();
            anim.KeyFrames.Add(new SplineDoubleKeyFrame(peakScale, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)), FastOutSlowIn));
            anim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), Decelerate));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }
    }

    /// <summary>
    /// Frozen pure-vector 24x24 icon paths (zero Segoe MDL2 ClearType color fringing).
    /// </summary>
    public static class VectorIcons
    {
        private static readonly Geometry BoltGeo = Parse("M 13.6,2 L 4.8,13.4 L 11.2,13.4 L 9.8,22 L 19.2,10.2 L 12.6,10.2 Z");
        private static readonly Geometry MouseGeo = Parse("M 7,8.5 A 5,5 0 0 1 17,8.5 V 15.5 A 5,5 0 0 1 7,15.5 Z M 12,7 V 10.5");
        private static readonly Geometry HeadsetGeo = Parse("M 4,15 V 12 A 8,8 0 0 1 20,12 V 15 M 4,14 H 6.5 A 1.5,1.5 0 0 1 8,15.5 V 18.5 A 1.5,1.5 0 0 1 6.5,20 H 5.5 A 1.5,1.5 0 0 1 4,18.5 Z M 20,14 H 17.5 A 1.5,1.5 0 0 0 16,15.5 V 18.5 A 1.5,1.5 0 0 0 17.5,20 H 18.5 A 1.5,1.5 0 0 0 20,18.5 Z");
        private static readonly Geometry KeyboardGeo = Parse("M 3,7.5 A 2,2 0 0 1 5,5.5 H 19 A 2,2 0 0 1 21,7.5 V 16.5 A 2,2 0 0 1 19,18.5 H 5 A 2,2 0 0 1 3,16.5 Z M 7,10 H 7.5 M 11.75,10 H 12.25 M 16.5,10 H 17 M 8.5,14.5 H 15.5");
        private static readonly Geometry GamepadGeo = Parse("M 6,7.5 H 18 A 3.8,3.8 0 0 1 21.8,11.3 V 14.5 A 2.8,2.8 0 0 1 16.8,16.4 L 15,14.5 H 9 L 7.2,16.4 A 2.8,2.8 0 0 1 2.2,14.5 V 11.3 A 3.8,3.8 0 0 1 6,7.5 Z M 6.5,11 H 9.5 M 8,9.5 V 12.5 M 15.2,10.5 H 15.3 M 17.5,12 H 17.6");
        private static readonly Geometry SpeakerGeo = Parse("M 6,5 A 2,2 0 0 1 8,3 H 16 A 2,2 0 0 1 18,5 V 19 A 2,2 0 0 1 16,21 H 8 A 2,2 0 0 1 6,19 Z M 12,7.5 A 1,1 0 1 0 12,9.5 A 1,1 0 1 0 12,7.5 M 12,12.5 A 2.8,2.8 0 1 0 12,18.1 A 2.8,2.8 0 1 0 12,12.5");
        private static readonly Geometry DeviceGeo = Parse("M 7.5,5.5 A 2,2 0 0 1 9.5,3.5 H 14.5 A 2,2 0 0 1 16.5,5.5 V 18.5 A 2,2 0 0 1 14.5,20.5 H 9.5 A 2,2 0 0 1 7.5,18.5 Z M 11.5,17 H 12.5");
        private static readonly Geometry ChevronRightGeo = Parse("M 9.5,6.5 L 15,12 L 9.5,17.5");
        private static readonly Geometry RefreshGeo = Parse("M 19.5,12 A 7.5,7.5 0 1 1 18.14,7.70 M 18.5,3.5 V 8.0 H 14.0");
        private static readonly Geometry CheckGeo = Parse("M 5.5,12.5 L 10,17 L 18.5,7.5");
        private static readonly Geometry WindowGeo = Parse("M 4,6 A 2,2 0 0 1 6,4 H 18 A 2,2 0 0 1 20,6 V 18 A 2,2 0 0 1 18,20 H 6 A 2,2 0 0 1 4,18 Z M 4,9.5 H 20");
        private static readonly Geometry CloseGeo = Parse("M 6.5,6.5 L 17.5,17.5 M 17.5,6.5 L 6.5,17.5");
        private static readonly Geometry ShieldAlertGeo = Parse("M 12,3 L 19.5,6 V 11.5 C 19.5,16.2 16.3,19.8 12,21.2 C 7.7,19.8 4.5,16.2 4.5,11.5 V 6 Z M 12,8.5 V 13 M 12,16.2 H 12.06");
        private static readonly Geometry PlugGeo = Parse("M 6,8 A 2,2 0 0 1 8,6 H 16 A 2,2 0 0 1 18,8 V 16 A 2,2 0 0 1 16,18 H 8 A 2,2 0 0 1 6,16 Z M 10,12 H 14");
        private static readonly Geometry TaskbarDockGeo = Parse("M 3,6 A 2,2 0 0 1 5,4 H 19 A 2,2 0 0 1 21,6 V 18 A 2,2 0 0 1 19,20 H 5 A 2,2 0 0 1 3,18 Z M 3,15 H 21");
        private static readonly Geometry EyeOffGeo = Parse("M 3,3 L 21,21 M 10.6,10.6 A 2.5,2.5 0 0 0 13.4,13.4 M 9.9,5.2 A 10.2,10.2 0 0 1 12,5 C 17,5 20.5,9.3 21.5,12 C 21,13.3 20,14.9 18.6,16.1 M 6.4,6.4 C 4.5,7.8 3.2,9.8 2.5,12 C 3.5,14.7 7,19 12,19 C 13.8,19 15.4,18.4 16.8,17.5");

        private static Geometry Parse(string data)
        {
            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        public static UIElement ForDevice(DeviceKind kind, double size, Brush stroke, double thickness)
        {
            Geometry geo;
            switch (kind)
            {
                case DeviceKind.Mouse: geo = MouseGeo; break;
                case DeviceKind.Headset: geo = HeadsetGeo; break;
                case DeviceKind.Keyboard: geo = KeyboardGeo; break;
                case DeviceKind.Controller: geo = GamepadGeo; break;
                case DeviceKind.Speaker: geo = SpeakerGeo; break;
                default: geo = DeviceGeo; break;
            }
            return StrokeIcon(geo, size, stroke, thickness);
        }

        public static UIElement Bolt(double size, Brush fill)
        {
            var path = new Path();
            path.Data = BoltGeo;
            path.Fill = fill;
            path.SnapsToDevicePixels = false;
            return Wrap(path, size);
        }

        public static UIElement ChevronRight(double size, Brush stroke, double thickness) { return StrokeIcon(ChevronRightGeo, size, stroke, thickness); }
        public static UIElement Refresh(double size, Brush stroke, double thickness) { return StrokeIcon(RefreshGeo, size, stroke, thickness); }
        public static UIElement Check(double size, Brush stroke, double thickness) { return StrokeIcon(CheckGeo, size, stroke, thickness); }
        public static UIElement AppWindow(double size, Brush stroke, double thickness) { return StrokeIcon(WindowGeo, size, stroke, thickness); }
        public static UIElement Close(double size, Brush stroke, double thickness) { return StrokeIcon(CloseGeo, size, stroke, thickness); }
        public static UIElement ShieldAlert(double size, Brush stroke, double thickness) { return StrokeIcon(ShieldAlertGeo, size, stroke, thickness); }
        public static UIElement InterfaceNode(double size, Brush stroke, double thickness) { return StrokeIcon(PlugGeo, size, stroke, thickness); }
        public static UIElement TaskbarDock(double size, Brush stroke, double thickness) { return StrokeIcon(TaskbarDockGeo, size, stroke, thickness); }
        public static UIElement EyeOff(double size, Brush stroke, double thickness) { return StrokeIcon(EyeOffGeo, size, stroke, thickness); }

        public static Path StrokePath(Geometry geo, Brush stroke, double thickness)
        {
            var path = new Path();
            path.Data = geo;
            path.Stroke = stroke;
            path.StrokeThickness = thickness;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.SnapsToDevicePixels = false;
            return path;
        }

        private static UIElement StrokeIcon(Geometry geo, double size, Brush stroke, double thickness)
        {
            return Wrap(StrokePath(geo, stroke, thickness), size);
        }

        private static UIElement Wrap(Path path, double size)
        {
            var canvas = new Canvas();
            canvas.Width = 24;
            canvas.Height = 24;
            canvas.Children.Add(path);

            var box = new Viewbox();
            box.Width = size;
            box.Height = size;
            box.HorizontalAlignment = HorizontalAlignment.Center;
            box.VerticalAlignment = VerticalAlignment.Center;
            box.Child = canvas;
            return box;
        }
    }
}
