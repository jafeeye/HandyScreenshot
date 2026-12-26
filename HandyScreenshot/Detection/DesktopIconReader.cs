using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HandyScreenshot.Common;

namespace HandyScreenshot.Detection
{
    internal static class DesktopIconReader
    {
        [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern IntPtr VirtualAllocEx(IntPtr process, IntPtr address, UIntPtr size, uint allocation, uint protection);
        [DllImport("kernel32.dll")] private static extern bool VirtualFreeEx(IntPtr process, IntPtr address, UIntPtr size, uint type);
        [DllImport("kernel32.dll")] private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, ref Rect value, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, out Rect value, UIntPtr size, out UIntPtr read);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        // LVM_GETITEMRECT contains a pointer: the RECT must live in Explorer's
        // address space. Only this temporary 16-byte buffer is allocated there.
        internal static IReadOnlyList<ReadOnlyRect> Read(IntPtr listView)
        {
            var result = new List<ReadOnlyRect>();
            GetWindowThreadProcessId(listView, out var pid);
            var process = OpenProcess(0x0008 | 0x0010 | 0x0020, false, pid);
            if (process == IntPtr.Zero) return result;
            var size = (UIntPtr)16;
            var buffer = IntPtr.Zero;
            try
            {
                buffer = VirtualAllocEx(process, IntPtr.Zero, size, 0x3000, 4);
                if (buffer == IntPtr.Zero) return result;
                var origin = new Point();
                if (!ClientToScreen(listView, ref origin)) return result;
                var count = Math.Min(4096, SendMessage(listView, 0x1004, IntPtr.Zero, IntPtr.Zero).ToInt32());
                for (var index = 0; index < count; index++)
                {
                    var rect = new Rect(); // LVIR_BOUNDS = 0
                    if (!WriteProcessMemory(process, buffer, ref rect, size, out _)) break;
                    if (SendMessage(listView, 0x100E, (IntPtr)index, buffer) == IntPtr.Zero) continue;
                    if (!ReadProcessMemory(process, buffer, out rect, size, out var read) || read != size) continue;
                    if (rect.Right > rect.Left && rect.Bottom > rect.Top)
                        result.Add(new ReadOnlyRect(origin.X + rect.Left, origin.Y + rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
                }
            }
            finally
            {
                if (buffer != IntPtr.Zero) VirtualFreeEx(process, buffer, UIntPtr.Zero, 0x8000);
                CloseHandle(process);
            }
            return result;
        }
    }
}
