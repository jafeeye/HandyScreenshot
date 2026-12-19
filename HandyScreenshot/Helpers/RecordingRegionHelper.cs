using System;
using HandyScreenshot.Common;

namespace HandyScreenshot.Helpers
{
    [Flags]
    internal enum RecordingEdges { Left = 1, Top = 2, Right = 4, Bottom = 8 }

    internal static class RecordingRegionHelper
    {
        public static ReadOnlyRect Move(ReadOnlyRect start, int dx, int dy, ReadOnlyRect bounds)
        {
            var x = Math.Clamp(start.X + dx, bounds.X, Math.Max(bounds.X, bounds.X + bounds.Width - start.Width));
            var y = Math.Clamp(start.Y + dy, bounds.Y, Math.Max(bounds.Y, bounds.Y + bounds.Height - start.Height));
            return new ReadOnlyRect(x, y, start.Width, start.Height);
        }

        public static ReadOnlyRect Resize(ReadOnlyRect start, int dx, int dy, RecordingEdges edges, ReadOnlyRect bounds)
        {
            var left = start.X;
            var top = start.Y;
            var right = start.X + start.Width;
            var bottom = start.Y + start.Height;
            var minWidth = Math.Min(16, start.Width);
            var minHeight = Math.Min(16, start.Height);
            if (edges.HasFlag(RecordingEdges.Left)) left = Math.Clamp(left + dx, bounds.X, right - minWidth);
            if (edges.HasFlag(RecordingEdges.Right)) right = Math.Clamp(right + dx, left + minWidth, bounds.X + bounds.Width);
            if (edges.HasFlag(RecordingEdges.Top)) top = Math.Clamp(top + dy, bounds.Y, bottom - minHeight);
            if (edges.HasFlag(RecordingEdges.Bottom)) bottom = Math.Clamp(bottom + dy, top + minHeight, bounds.Y + bounds.Height);
            return new ReadOnlyRect(left, top, right - left, bottom - top);
        }
    }
}
