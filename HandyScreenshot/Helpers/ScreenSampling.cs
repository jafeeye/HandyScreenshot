using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
    public sealed class ScreenSampling
    {
        private readonly BitmapSource _image;
        public ScreenSampling(BitmapSource image)
        {
            _image = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            _image.Freeze();
        }
        public (BitmapSource Preview, Color Color) Sample(int x, int y, int width, int height)
        {
            if (x < 0 || y < 0 || x >= _image.PixelWidth || y >= _image.PixelHeight) throw new ArgumentOutOfRangeException(nameof(x));
            if (width < 1 || height < 1 || width % 2 == 0 || height % 2 == 0) throw new ArgumentException("預覽尺寸必須為正奇數。");
            var left = x - width / 2;
            var top = y - height / 2;
            var clippedLeft = Math.Max(0, left);
            var clippedTop = Math.Max(0, top);
            var clippedWidth = Math.Min(_image.PixelWidth, left + width) - clippedLeft;
            var clippedHeight = Math.Min(_image.PixelHeight, top + height) - clippedTop;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            // Pad outside-screen pixels, keeping the sampled pixel exactly centered.
            var offset = (clippedTop - top) * stride + (clippedLeft - left) * 4;
            _image.CopyPixels(new Int32Rect(clippedLeft, clippedTop, clippedWidth, clippedHeight), pixels, stride, offset);
            var center = (height / 2 * width + width / 2) * 4;
            var color = Color.FromArgb(pixels[center + 3], pixels[center + 2], pixels[center + 1], pixels[center]);
            var preview = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            preview.Freeze();
            return (preview, color);
        }
        public static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        public static string Rgb(Color color) => $"RGB({color.R}, {color.G}, {color.B})";
    }
}
