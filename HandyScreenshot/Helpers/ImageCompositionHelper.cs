using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
    internal static class ImageCompositionHelper
    {
        public static BitmapSource Composite(BitmapSource source, FrameworkElement annotations)
        {
            var bounds = new Rect(0, 0, source.PixelWidth, source.PixelHeight);
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                // Draw directly in pixel coordinates, independent of image DPI or
                // the editor's screen position. Only the annotations are scaled.
                drawing.DrawImage(source, bounds);
                drawing.DrawRectangle(new VisualBrush(annotations)
                {
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(annotations.RenderSize),
                    Stretch = Stretch.Fill
                }, null, bounds);
            }
            var result = new RenderTargetBitmap(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();
            return result;
        }
    }
}
