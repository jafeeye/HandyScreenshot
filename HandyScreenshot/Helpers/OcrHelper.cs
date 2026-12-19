using System;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using Tesseract;

namespace HandyScreenshot.Helpers
{
    public static class OcrHelper
    {
        public static Task<string> RecognizeAsync(BitmapSource bitmap)
        {
            // Detach the image from the capture window before using a worker thread.
            var snapshot = bitmap.Clone();
            snapshot.Freeze();
            return Task.Run(() =>
            {
                var dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
                foreach (var language in new[] { "chi_tra", "eng" })
                {
                    if (!File.Exists(Path.Combine(dataPath, language + ".traineddata")))
                        throw new FileNotFoundException("缺少 OCR 語言檔，請將程式與 tessdata 資料夾一起保留。");
                }

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(snapshot));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                using var image = Pix.LoadFromMemory(stream.ToArray());
                using var engine = new TesseractEngine(dataPath, "chi_tra+eng", EngineMode.LstmOnly);
                // Screenshots can contain scattered labels rather than one continuous page.
                using var page = engine.Process(image, PageSegMode.SparseText);
                return Regex.Replace(page.GetText().Trim(), @"(?<=[\u3400-\u9FFF])[ \t]+(?=[\u3400-\u9FFF])", "");
            });
        }
    }
}
