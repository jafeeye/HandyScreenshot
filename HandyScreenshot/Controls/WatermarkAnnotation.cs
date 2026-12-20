using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace HandyScreenshot.Controls
{
    public enum WatermarkLayout { Center, Repeat, RepeatDense, BottomRight, InfoBottomRight }
    public sealed class WatermarkAnnotation : FrameworkElement
    {
        public string Text { get; }
        public double Angle { get; }
        public double FontSize { get; }
        public WatermarkLayout Layout { get; }
        public WatermarkAnnotation(string text, double angle, double fontSize, double opacity, WatermarkLayout layout = WatermarkLayout.Center)
        {
            Text = text; Angle = layout is WatermarkLayout.BottomRight or WatermarkLayout.InfoBottomRight ? 0 : angle; FontSize = fontSize; Opacity = opacity; Layout = layout;
            IsHitTestVisible = false;
        }
        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            if (string.IsNullOrWhiteSpace(Text) || ActualWidth <= 0 || ActualHeight <= 0) return;
            var formatted = new FormattedText(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                FontSize, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var geometry = formatted.BuildGeometry(new Point());
            var bounds = geometry.Bounds;
            var edge = new Pen(Brushes.Black, .8);
            drawing.PushClip(new RectangleGeometry(new Rect(RenderSize)));
            if (Layout is WatermarkLayout.BottomRight or WatermarkLayout.InfoBottomRight)
            {
                var margin = Math.Min(FontSize * .5, Math.Min(ActualWidth, ActualHeight) * .06);
                var fit = Math.Min(1, Math.Min((ActualWidth - margin * 2) / Math.Max(1, bounds.Width), (ActualHeight - margin * 2) / Math.Max(1, bounds.Height)));
                drawing.PushTransform(new TranslateTransform(ActualWidth - margin - bounds.Width * fit, ActualHeight - margin - bounds.Height * fit));
                drawing.PushTransform(new ScaleTransform(fit, fit));
                drawing.PushTransform(new TranslateTransform(-bounds.Left, -bounds.Top));
                drawing.DrawGeometry(Brushes.White, edge, geometry);
                drawing.Pop(); drawing.Pop(); drawing.Pop(); drawing.Pop(); return;
            }
            var radians = Angle * Math.PI / 180;
            var rotatedWidth = bounds.Width * Math.Abs(Math.Cos(radians)) + bounds.Height * Math.Abs(Math.Sin(radians));
            var rotatedHeight = bounds.Width * Math.Abs(Math.Sin(radians)) + bounds.Height * Math.Abs(Math.Cos(radians));
            var scale = Math.Min(1, Math.Min(ActualWidth * .9 / Math.Max(1, rotatedWidth), ActualHeight * .9 / Math.Max(1, rotatedHeight)));
            if (Layout is WatermarkLayout.Repeat or WatermarkLayout.RepeatDense)
            {
                var fit = Math.Min(1, ActualWidth * .65 / Math.Max(1, rotatedWidth));
                var gap = FontSize * (Layout == WatermarkLayout.RepeatDense ? 1 : 3);
                var stepX = Math.Max(1, rotatedWidth * fit + gap);
                var stepY = Math.Max(1, rotatedHeight * fit + gap);
                for (var row = 0; row * stepY < ActualHeight + stepY / 2; row++)
                    for (var x = stepX / 2 - (row % 2) * stepX / 2; x < ActualWidth + stepX / 2; x += stepX)
                    {
                        drawing.PushTransform(new TranslateTransform(x, stepY / 2 + row * stepY));
                        drawing.PushTransform(new RotateTransform(Angle));
                        drawing.PushTransform(new ScaleTransform(fit, fit));
                        drawing.PushTransform(new TranslateTransform(-bounds.Left - bounds.Width / 2, -bounds.Top - bounds.Height / 2));
                        drawing.DrawGeometry(Brushes.White, edge, geometry);
                        drawing.Pop(); drawing.Pop(); drawing.Pop(); drawing.Pop();
                    }
                drawing.Pop(); return;
            }
            drawing.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
            drawing.PushTransform(new RotateTransform(Angle));
            drawing.PushTransform(new ScaleTransform(scale, scale));
            drawing.PushTransform(new TranslateTransform(-bounds.Left - bounds.Width / 2, -bounds.Top - bounds.Height / 2));
            // White lettering with a fine dark edge stays readable on both light and dark images.
            drawing.DrawGeometry(Brushes.White, edge, geometry);
            drawing.Pop(); drawing.Pop(); drawing.Pop(); drawing.Pop(); drawing.Pop();
        }
    }
}
