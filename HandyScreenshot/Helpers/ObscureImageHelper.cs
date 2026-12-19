using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
    public static class ObscureImageHelper
    {
        public static BitmapSource Create(BitmapSource source, int strength, bool blur)
        {
            strength = Math.Clamp(strength, 2, 50);
            var w = source.PixelWidth; var h = source.PixelHeight; var stride = w * 4;
            var pixels = new byte[stride * h];
            new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);
            if (blur)
            {
                var temporary = new byte[pixels.Length]; var result = new byte[pixels.Length];
                // Two separable box passes keep large captures practical without per-pixel neighborhoods.
                for (var y = 0; y < h; y++) for (var c = 0; c < 4; c++)
                {
                    var sum = 0; for (var x = 0; x <= Math.Min(strength, w - 1); x++) sum += pixels[y * stride + x * 4 + c];
                    for (var x = 0; x < w; x++)
                    {
                        temporary[y * stride + x * 4 + c] = (byte)(sum / (Math.Min(w - 1, x + strength) - Math.Max(0, x - strength) + 1));
                        if (x - strength >= 0) sum -= pixels[y * stride + (x - strength) * 4 + c];
                        if (x + strength + 1 < w) sum += pixels[y * stride + (x + strength + 1) * 4 + c];
                    }
                }
                for (var x = 0; x < w; x++) for (var c = 0; c < 4; c++)
                {
                    var sum = 0; for (var y = 0; y <= Math.Min(strength, h - 1); y++) sum += temporary[y * stride + x * 4 + c];
                    for (var y = 0; y < h; y++)
                    {
                        result[y * stride + x * 4 + c] = (byte)(sum / (Math.Min(h - 1, y + strength) - Math.Max(0, y - strength) + 1));
                        if (y - strength >= 0) sum -= temporary[(y - strength) * stride + x * 4 + c];
                        if (y + strength + 1 < h) sum += temporary[(y + strength + 1) * stride + x * 4 + c];
                    }
                }
                pixels = result;
            }
            else
            {
                for (var y = 0; y < h; y += strength) for (var x = 0; x < w; x += strength)
                {
                    var right = Math.Min(w, x + strength); var bottom = Math.Min(h, y + strength);
                    var sum = new int[4];
                    for (var row = y; row < bottom; row++) for (var col = x; col < right; col++) for (var c = 0; c < 4; c++) sum[c] += pixels[row * stride + col * 4 + c];
                    var count = (right - x) * (bottom - y);
                    for (var row = y; row < bottom; row++) for (var col = x; col < right; col++) for (var c = 0; c < 4; c++) pixels[row * stride + col * 4 + c] = (byte)(sum[c] / count);
                }
            }
            var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, stride); image.Freeze(); return image;
        }
    }
}
