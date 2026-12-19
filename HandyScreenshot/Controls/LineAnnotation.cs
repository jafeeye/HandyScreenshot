using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HandyScreenshot.Controls
{
    public enum LineAnnotationStyle { Straight, OpenArrow, FilledArrow, HollowArrow, DoubleArrow, Dimension }

    public sealed class LineAnnotation : Shape
    {
        public static readonly DependencyProperty StartProperty = DependencyProperty.Register(nameof(Start), typeof(Point), typeof(LineAnnotation),
            new FrameworkPropertyMetadata(new Point(), FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
        public static readonly DependencyProperty EndProperty = DependencyProperty.Register(nameof(End), typeof(Point), typeof(LineAnnotation),
            new FrameworkPropertyMetadata(new Point(), FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
        public Point Start { get => (Point)GetValue(StartProperty); set => SetValue(StartProperty, value); }
        public Point End { get => (Point)GetValue(EndProperty); set => SetValue(EndProperty, value); }
        public LineAnnotationStyle LineStyle { get; }
        public double PixelsPerDipX { get; set; } = 1;
        public double PixelsPerDipY { get; set; } = 1;
        public string DimensionLabel => $"{Math.Sqrt(Math.Pow((End.X - Start.X) * PixelsPerDipX, 2) + Math.Pow((End.Y - Start.Y) * PixelsPerDipY, 2)).ToString("0.#", CultureInfo.InvariantCulture)} px";
        public LineAnnotation(LineAnnotationStyle style) { LineStyle = style; StrokeLineJoin = PenLineJoin.Round; }

        protected override Geometry DefiningGeometry
        {
            get
            {
                var geometry = new StreamGeometry();
                using (var context = geometry.Open())
                {
                    var vector = End - Start; var length = vector.Length;
                    if (length < .01) return Geometry.Empty;
                    vector.Normalize();
                    var normal = new Vector(-vector.Y, vector.X);
                    var doubleHead = LineStyle is LineAnnotationStyle.DoubleArrow or LineAnnotationStyle.Dimension;
                    var headLength = Math.Min(Math.Max(10, StrokeThickness * 3.5), length * (doubleHead ? .45 : .8));
                    var headWidth = headLength * .45;
                    var closed = LineStyle is LineAnnotationStyle.FilledArrow or LineAnnotationStyle.HollowArrow or LineAnnotationStyle.DoubleArrow or LineAnnotationStyle.Dimension;
                    var hasHead = LineStyle != LineAnnotationStyle.Straight;
                    var shaftStart = doubleHead ? Start + vector * headLength : Start;
                    var shaftEnd = hasHead && closed ? End - vector * headLength : End;
                    context.BeginFigure(shaftStart, false, false); context.LineTo(shaftEnd, true, false);
                    void Head(Point tip, Vector direction)
                    {
                        var back = tip - direction * headLength;
                        context.BeginFigure(back + normal * headWidth, closed, closed);
                        context.LineTo(tip, true, false); context.LineTo(back - normal * headWidth, true, false);
                    }
                    if (hasHead) Head(End, vector);
                    if (doubleHead) Head(Start, -vector);
                    if (LineStyle == LineAnnotationStyle.Dimension)
                    {
                        var tick = Math.Max(5, StrokeThickness * 2);
                        foreach (var point in new[] { Start, End })
                        { context.BeginFigure(point - normal * tick, false, false); context.LineTo(point + normal * tick, true, false); }
                    }
                }
                geometry.Freeze();
                return geometry;
            }
        }
        private Geometry DimensionTextGeometry()
        {
                var size = Math.Max(14 / Math.Max(.01, PixelsPerDipY), StrokeThickness * 3.5);
                var text = new FormattedText(DimensionLabel, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, Brushes.Black, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                var angle = Math.Atan2(End.Y - Start.Y, End.X - Start.X) * 180 / Math.PI;
                if (angle > 90) angle -= 180; else if (angle < -90) angle += 180;
                var label = text.BuildGeometry(new Point(-text.Width / 2, -text.Height - 5));
                var transforms = new TransformGroup(); transforms.Children.Add(new RotateTransform(angle));
                transforms.Children.Add(new TranslateTransform((Start.X + End.X) / 2, (Start.Y + End.Y) / 2)); label.Transform = transforms;
                label.Freeze(); return label;
        }
        public bool ContainsDimensionLabel(Point point) => LineStyle == LineAnnotationStyle.Dimension && DimensionTextGeometry().Bounds.Contains(point);
        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            if (LineStyle == LineAnnotationStyle.Dimension && (End - Start).Length >= .01)
                drawing.DrawGeometry(Stroke, null, DimensionTextGeometry());
        }
    }
}
