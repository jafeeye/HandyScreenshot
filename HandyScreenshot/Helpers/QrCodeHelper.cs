using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZXing;
using ZXing.Common;

namespace HandyScreenshot.Helpers
{
    public static class QrCodeHelper
    {
        public static Task<string[]> RecognizeAsync(BitmapSource image)
        {
            var snapshot = image.Clone();
            snapshot.Freeze();
            return Task.Run(() =>
            {
                var bitmap = new FormatConvertedBitmap(snapshot, PixelFormats.Bgra32, null, 0);
                var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
                var source = new RGBLuminanceSource(pixels, bitmap.PixelWidth, bitmap.PixelHeight, RGBLuminanceSource.BitmapFormat.BGR32);
                var reader = new BarcodeReaderGeneric
                {
                    AutoRotate = true,
                    Options = new DecodingOptions { TryHarder = true, TryInverted = true, PossibleFormats = new[] { BarcodeFormat.QR_CODE } }
                };
                var results = reader.DecodeMultiple(source);
                if (results == null || results.Length == 0) results = reader.DecodeMultiple(source.invert());
                if (results == null || results.Length == 0)
                {
                    var single = reader.Decode(source);
                    if (single != null) results = new[] { single };
                }
                // Decoded content remains plain text; scanning never launches a URL.
                return (results ?? Array.Empty<Result>()).Select(r => r.Text).Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.Ordinal).ToArray();
            });
        }
    }
}
