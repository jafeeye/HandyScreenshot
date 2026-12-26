using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HandyScreenshot.Controls
{
    public sealed class ScreenRuler : FrameworkElement
    {
        public static readonly DependencyProperty IsVerticalProperty = DependencyProperty.Register(
            nameof(IsVertical), typeof(bool), typeof(ScreenRuler),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public bool IsVertical { get => (bool)GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }
        public static readonly DependencyProperty IsReversedProperty = DependencyProperty.Register(nameof(IsReversed), typeof(bool), typeof(ScreenRuler), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public bool IsReversed { get => (bool)GetValue(IsReversedProperty); set => SetValue(IsReversedProperty, value); }
        public double AxisPixelsPerDip { get; set; }
        public bool UseCentimeters { get; set; }
        public double PixelsPerCentimeter => (AxisPixelsPerDip > 0 ? AxisPixelsPerDip : VisualTreeHelper.GetDpi(this).DpiScaleX) * 96 / 2.54;
        public event Action<int?>? PositionChanged;
        private double? _pointer;
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(67, 47, 18));
        private static readonly Brush Paper = new SolidColorBrush(Color.FromRgb(246, 213, 139));

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            drawing.DrawRectangle(Paper, null, new Rect(RenderSize));
            var dpi = VisualTreeHelper.GetDpi(this);
            var scale = AxisPixelsPerDip > 0 ? AxisPixelsPerDip : IsVertical ? dpi.DpiScaleY : dpi.DpiScaleX;
            var length = (IsVertical ? ActualHeight : ActualWidth) * scale;
            // Coordinates are physical pixels. Layout DIPs and bitmap metadata
            // must not affect the distance between the marks.
            var majorStep = 50 * (int)Math.Ceiling(scale);
            var pen = new Pen(Ink, 1 / (IsVertical ? dpi.DpiScaleX : dpi.DpiScaleY));
            var step = UseCentimeters ? PixelsPerCentimeter / 10 : 5;
            for (var index = 0; index * step <= length; index++)
            {
                var pixel = index * step;
                var offset = IsReversed ? (length - pixel - .5) / scale : (pixel + .5) / scale;
                var tickLength = UseCentimeters ? (index % 10 == 0 ? 22 : index % 5 == 0 ? 14 : 8) : pixel % 50 == 0 ? 22 : pixel % 10 == 0 ? 14 : 8;
                var edge = IsVertical ? ActualWidth : ActualHeight;
                drawing.DrawLine(pen, IsVertical ? new Point(IsReversed ? edge : 0, offset) : new Point(offset, IsReversed ? edge : 0),
                    IsVertical ? new Point(IsReversed ? edge - tickLength : tickLength, offset) : new Point(offset, IsReversed ? edge - tickLength : tickLength));
                if (UseCentimeters ? index % 10 != 0 : pixel % majorStep != 0) continue;
                var label = new FormattedText((UseCentimeters ? index / 10.0 : pixel).ToString("0", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, Ink, dpi.PixelsPerDip);
                // Keep end labels inside the ruler instead of clipping the last digit.
                var labelLength = IsVertical ? label.Height : label.Width;
                var position = Math.Clamp(IsReversed ? offset - labelLength - 3 : offset + 3, 0, Math.Max(0, (IsVertical ? ActualHeight : ActualWidth) - labelLength - 3));
                drawing.DrawText(label, IsVertical ? new Point(IsReversed ? ActualWidth - 28 - label.Width : 28, position) : new Point(position, IsReversed ? ActualHeight - 26 - label.Height : 26));
            }
            if (_pointer is double pointer)
            {
                var marker = new Pen(Brushes.IndianRed, 1 / (IsVertical ? dpi.DpiScaleY : dpi.DpiScaleX));
                if (IsVertical) drawing.DrawLine(marker, new Point(0, pointer), new Point(ActualWidth, pointer));
                else drawing.DrawLine(marker, new Point(pointer, 0), new Point(pointer, ActualHeight));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var point = e.GetPosition(this);
            _pointer = IsVertical ? point.Y : point.X;
            var dpi = VisualTreeHelper.GetDpi(this);
            PositionChanged?.Invoke(PixelAt(_pointer.Value));
            InvalidateVisual();
        }
        public int PixelAt(double coordinate)
        {
            var dpi=VisualTreeHelper.GetDpi(this); var scale=AxisPixelsPerDip > 0 ? AxisPixelsPerDip : IsVertical ? dpi.DpiScaleY : dpi.DpiScaleX;
            var length=(IsVertical ? ActualHeight : ActualWidth)*scale;
            return (int)Math.Clamp(Math.Floor(IsReversed ? length-coordinate*scale : coordinate*scale),0,Math.Floor(length));
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _pointer = null;
            PositionChanged?.Invoke(null);
            InvalidateVisual();
        }
    }
}
