using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using HandyScreenshot.Common;

namespace HandyScreenshot.Helpers
{
    public static class GifRecorder
    {
        public static Task RecordAsync(ReadOnlyRect region, string path, CancellationToken stop, GifRecordingSession? session = null,
            Func<ReadOnlyRect>? regionProvider = null)
        {
            if (region.Width <= 0 || region.Height <= 0)
                throw new ArgumentException("請先選取有效的錄影範圍。", nameof(region));
            var state = session ?? new GifRecordingSession();
            state.Start();
            return Task.Run(() =>
            {
                using var writer = new GifWriter(path, region.Width, region.Height);
                // Position can follow the frame while recording; the GIF canvas size stays fixed.
                ReadOnlyRect CurrentRegion()
                {
                    var current = regionProvider?.Invoke() ?? region;
                    return new ReadOnlyRect(current.X, current.Y, region.Width, region.Height);
                }
                var pending = CaptureFrame(CurrentRegion(), state);
                var capturedAt = state.ElapsedMilliseconds;
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        if (state.IsPaused) { stop.WaitHandle.WaitOne(25); continue; }
                        var wait = (int)Math.Max(0, 100 - (state.ElapsedMilliseconds - capturedAt));
                        if (stop.WaitHandle.WaitOne(wait)) break;
                        if (state.IsPaused) continue;
                        var next = CaptureFrame(CurrentRegion(), state);
                        var nextAt = state.ElapsedMilliseconds;
                        try { writer.AddFrame(pending, (int)Math.Min(int.MaxValue, nextAt - capturedAt)); }
                        catch { next.Dispose(); throw; }
                        pending.Dispose();
                        pending = next;
                        capturedAt = nextAt;
                    }
                    writer.AddFrame(pending, (int)Math.Clamp(state.ElapsedMilliseconds - capturedAt, 10, int.MaxValue));
                }
                finally { pending.Dispose(); state.Stop(); }
            });
        }

        private static Bitmap CaptureFrame(ReadOnlyRect region, GifRecordingSession session)
        {
            var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format24bppRgb);
            try
            {
                using var graphics = Graphics.FromImage(bitmap);
                graphics.CopyFromScreen(region.X, region.Y, 0, 0, bitmap.Size, CopyPixelOperation.SourceCopy);
                DrawKeyHint(graphics, bitmap.Size, session.GetKeyHint());
                return bitmap;
            }
            catch { bitmap.Dispose(); throw; }
        }

        private static void DrawKeyHint(Graphics graphics, Size size, string text)
        {
            if (string.IsNullOrEmpty(text) || size.Width < 40 || size.Height < 30) return;
            using var initialFont = new Font("Segoe UI", Math.Min(18, size.Height / 5f), FontStyle.Bold, GraphicsUnit.Pixel);
            var measured = graphics.MeasureString(text, initialFont);
            var factor = Math.Min(1, (size.Width - 16) / Math.Max(1, measured.Width));
            using var font = new Font("Segoe UI", Math.Max(1, initialFont.Size * factor), FontStyle.Bold, GraphicsUnit.Pixel);
            measured = graphics.MeasureString(text, font);
            var x = Math.Max(0, (size.Width - measured.Width - 12) / 2);
            var y = Math.Max(0, size.Height - measured.Height - 18);
            using var background = new SolidBrush(Color.FromArgb(220, 20, 22, 28));
            graphics.FillRectangle(background, x, y, measured.Width + 12, measured.Height + 8);
            graphics.DrawString(text, font, Brushes.White, x + 6, y + 4);
        }
    }
}
