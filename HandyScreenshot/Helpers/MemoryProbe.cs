using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace HandyScreenshot.Helpers;

internal static class MemoryProbe
{
    internal static readonly string LogPath = Path.Combine(Path.GetTempPath(), "HandyScreenshot-memory.csv");
    internal static void Record(string stage, int captureWindows = 0, long bitmapBytes = 0, long gdiObjects = -1, long userObjects = -1)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var renderMode = System.Windows.Media.RenderOptions.ProcessRenderMode.ToString();
            var line = $"{DateTime.Now:O},{process.Id},{renderMode},{stage},{process.WorkingSet64},{process.PrivateMemorySize64},{GC.GetTotalMemory(false)},{GC.GetGCMemoryInfo().HeapSizeBytes},{process.HandleCount},{Application.Current.Windows.Count},{captureWindows},{bitmapBytes},{gdiObjects},{userObjects}{Environment.NewLine}";
            if (!File.Exists(LogPath)) File.AppendAllText(LogPath, "time,pid,renderMode,stage,workingSet,privateBytes,gcLiveBytes,gcHeapBytes,handles,wpfWindows,captureWindows,estimatedCaptureBitmapBytes,gdiObjects,userObjects" + Environment.NewLine);
            File.AppendAllText(LogPath, line);
        }
        catch { /* diagnostics must not interrupt capture */ }
    }
}
