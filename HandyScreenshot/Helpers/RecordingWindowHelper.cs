using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace HandyScreenshot.Helpers
{
    internal static class RecordingWindowHelper
    {
        [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr window, int index, int value);
        public static void Configure(Window window, bool clickThrough = false)
        {
            var handle = window.GetHandle();
            SetWindowDisplayAffinity(handle, 0x11);
            if (clickThrough) SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x20 | 0x08000000);
        }

        public static void SetClickThrough(Window window, bool enabled)
        {
            var handle = window.GetHandle();
            var style = GetWindowLong(handle, -20);
            SetWindowLong(handle, -20, enabled ? style | 0x20 : style & ~0x20);
        }
    }
}
