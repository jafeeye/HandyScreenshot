using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Common;
using Microsoft.Win32;

namespace HandyScreenshot.Helpers
{
    public static class ImageSaveService
    {
        public static SaveFileDialog CreateDialog()
        {
            var format = ImageCompressionOptions.Load().Format;
            return new SaveFileDialog
            {
                Filter = "PNG 圖片|*.png|JPEG 圖片|*.jpg;*.jpeg", FilterIndex = format == "jpg" ? 2 : 1,
                DefaultExt = "." + format, AddExtension = true,
                FileName = $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.{format}"
            };
        }

        public static Task SaveAsync(BitmapSource bitmap, string fileName, ImageCompressionOptions? options = null, CancellationToken cancellation = default)
        {
            var snapshot = bitmap.Clone(); snapshot.Freeze();
            var config = options ?? ImageCompressionOptions.Load();
            var target = Path.GetFullPath(fileName);
            var extension = Path.GetExtension(target);
            if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("請使用 .png、.jpg 或 .jpeg 副檔名。");
            return Task.Run(async () =>
            {
                var work = Path.Combine(Path.GetTempPath(), "HandyScreenshot-compress-" + Guid.NewGuid().ToString("N"));
                var staging = Path.Combine(Path.GetDirectoryName(target)!, "." + Path.GetFileName(target) + "." + Guid.NewGuid().ToString("N") + ".tmp");
                Directory.CreateDirectory(work);
                try
                {
                    cancellation.ThrowIfCancellationRequested();
                    var output = Path.Combine(work, "output" + extension);
                    if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        var original = Path.Combine(work, "original.png");
                        Encode(snapshot, new PngBitmapEncoder(), original);
                        if (config.PngEncoder == PngEncoderKind.Lossless) output = original;
                        else
                        {
                            var arguments = new List<string> { "--force", "--quality", "0-" + Math.Clamp(config.PngQuality, 0, 100).ToString(CultureInfo.InvariantCulture),
                                "--speed", Math.Clamp(config.PngSpeed, 1, 10).ToString(CultureInfo.InvariantCulture), "--output", output };
                            if (!config.PngDither) arguments.Add("--nofs");
                            arguments.Add("--"); arguments.Add(original);
                            await RunToolAsync(ImageCompressionOptions.RequireTool(config.PngquantPath, "pngquant"), arguments, cancellation);
                            if (config.PngOnlySmaller && File.Exists(output) && new FileInfo(output).Length >= new FileInfo(original).Length) output = original;
                        }
                    }
                    else
                    {
                        var opaque = FlattenToWhite(snapshot);
                        if (config.JpegEncoder == JpegEncoderKind.Standard)
                            Encode(opaque, new JpegBitmapEncoder { QualityLevel = Math.Clamp(config.JpegQuality, 1, 100) }, output);
                        else if (config.JpegEncoder == JpegEncoderKind.MozJpeg)
                        {
                            var input = Path.Combine(work, "input.bmp");
                            Encode(opaque, new BmpBitmapEncoder(), input);
                            var arguments = new List<string> { "-quality", Math.Clamp(config.JpegQuality, 1, 100).ToString(CultureInfo.InvariantCulture), "-optimize" };
                            arguments.Add(config.JpegProgressive ? "-progressive" : "-baseline");
                            if (config.JpegFullChroma) { arguments.Add("-sample"); arguments.Add("1x1"); }
                            arguments.Add("-outfile"); arguments.Add(output); arguments.Add(input);
                            await RunToolAsync(ImageCompressionOptions.RequireTool(config.MozJpegPath, "mozjpeg"), arguments, cancellation);
                        }
                        else if (config.JpegEncoder == JpegEncoderKind.Jpegli)
                        {
                            var input = Path.Combine(work, "input.png");
                            Encode(opaque, new PngBitmapEncoder(), input);
                            var arguments = new[] { input, output,
                                "--quality=" + Math.Clamp(config.JpegQuality, 1, 100).ToString(CultureInfo.InvariantCulture),
                                "--progressive_level=" + (config.JpegProgressive ? "2" : "0"),
                                "--chroma_subsampling=" + (config.JpegFullChroma ? "444" : "420") };
                            await RunToolAsync(ImageCompressionOptions.RequireTool(config.JpegliPath, "jpegli"), arguments, cancellation);
                        }
                        else throw new NotSupportedException("不支援的 JPEG 編碼器。");
                    }
                    cancellation.ThrowIfCancellationRequested();
                    ValidateImage(output, extension, snapshot.PixelWidth, snapshot.PixelHeight);
                    File.Copy(output, staging);
                    cancellation.ThrowIfCancellationRequested();
                    File.Move(staging, target, true);
                }
                finally
                {
                    TryDelete(staging);
                    try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }, cancellation);
        }

        public static async Task<string> ProbeToolAsync(string path, bool mozjpeg)
        {
            return await RunToolAsync(ImageCompressionOptions.RequireTool(path, mozjpeg ? "mozjpeg" : "pngquant"),
                new[] { mozjpeg ? "-version" : "--version" }, CancellationToken.None);
        }

        public static async Task<string> ProbeJpegliAsync(string path)
        {
            // cjpegli has no --version switch; validate the supported CLI instead.
            var help = await RunToolAsync(ImageCompressionOptions.RequireTool(path, "jpegli"), new[] { "--help" }, CancellationToken.None);
            if (!help.Contains("--quality") || !help.Contains("--chroma_subsampling") || !help.Contains("--progressive_level"))
                throw new InvalidOperationException("所選工具不支援需要的 jpegli 編碼選項。");
            return "cjpegli 已就緒，支援品質、漸進式與色度設定。";
        }

        private static async Task<string> RunToolAsync(string tool, IEnumerable<string> arguments, CancellationToken cancellation)
        {
            var start = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = new Process { StartInfo = start };
            if (!process.Start()) throw new InvalidOperationException("無法啟動壓縮工具。");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { }
                await process.WaitForExitAsync();
                if (cancellation.IsCancellationRequested) throw;
                throw new TimeoutException("圖片壓縮逾時，原檔未被變更。可降低壓縮強度後重試。");
            }
            var diagnostic = (await stderr).Trim();
            var text = (await stdout).Trim();
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"壓縮工具失敗（結束碼 {process.ExitCode}）：" + (diagnostic.Length > 1000 ? diagnostic.Substring(0, 1000) : diagnostic));
            return string.IsNullOrWhiteSpace(text) ? diagnostic : text;
        }

        private static void Encode(BitmapSource bitmap, BitmapEncoder encoder, string file)
        {
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(file); encoder.Save(stream);
        }

        private static BitmapSource FlattenToWhite(BitmapSource bitmap)
        {
            var source = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[checked(bitmap.PixelWidth * bitmap.PixelHeight * 4)];
            source.CopyPixels(pixels, checked(bitmap.PixelWidth * 4), 0);
            var opaque = new byte[checked(bitmap.PixelWidth * bitmap.PixelHeight * 3)];
            for (int i = 0, j = 0; i < pixels.Length; i += 4, j += 3)
            {
                var alpha = pixels[i + 3];
                for (int channel = 0; channel < 3; channel++)
                    opaque[j + channel] = (byte)((pixels[i + channel] * alpha + 255 * (255 - alpha) + 127) / 255);
            }
            return BitmapSource.Create(bitmap.PixelWidth, bitmap.PixelHeight, 96, 96, PixelFormats.Bgr24, null, opaque, bitmap.PixelWidth * 3);
        }

        private static void ValidateImage(string file, string extension, int width, int height)
        {
            using var stream = File.OpenRead(file);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ? decoder is not PngBitmapDecoder : decoder is not JpegBitmapDecoder)
                throw new InvalidDataException("壓縮結果格式不符，原檔未被變更。");
            if (decoder.Frames.Count != 1 || decoder.Frames[0].PixelWidth != width || decoder.Frames[0].PixelHeight != height)
                throw new InvalidDataException("壓縮結果尺寸不符，原檔未被變更。");
        }
        private static void TryDelete(string path) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
