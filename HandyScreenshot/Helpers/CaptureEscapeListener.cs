using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Helpers
{
    internal sealed class CaptureEscapeListener : IDisposable
    {
        private readonly HookProc _callback;
        private readonly Action _escape;
        private IntPtr _hook;
        private int _handled;

        public CaptureEscapeListener(Action escape)
        {
            _escape = escape;
            _callback = OnKeyboard;
            _hook = SetWindowsHookEx(HookType.WH_KEYBOARD_LL, _callback,
                Process.GetCurrentProcess().MainModule!.BaseAddress, 0);
            if (_hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        private IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && message.ToInt64() == 0x100 && Marshal.ReadInt32(data) == 0x1B && Interlocked.Exchange(ref _handled, 1) == 0)
            {
                try { System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Input, _escape); }
                catch { }
            }
            if (message.ToInt64() == 0x101 && Marshal.ReadInt32(data) == 0x1B) Interlocked.Exchange(ref _handled, 0);
            return CallNextHookEx(_hook, code, message, data);
        }

        public void Dispose()
        {
            if (_hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
            GC.KeepAlive(_callback);
        }
    }
}
