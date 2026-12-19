using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Helpers
{
    internal sealed class KeyboardHintListener : IDisposable
    {
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        private readonly HookProc _callback;
        private readonly Action<string, bool> _display;
        private readonly List<int> _pressed = new List<int>();
        private IntPtr _hook;

        public KeyboardHintListener(GifRecordingSession session) : this((text, down) => { if (down) session.SetKeyHint(text, true); else session.ReleaseKeyHint(); }) { }
        public KeyboardHintListener(Action<string, bool> display)
        {
            _display = display;
            foreach (var key in new[] { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C })
                if (Down(key)) _pressed.Add(key);
            _callback = OnKeyboard;
            _hook = SetWindowsHookEx(HookType.WH_KEYBOARD_LL, _callback, Process.GetCurrentProcess().MainModule!.BaseAddress, 0);
            if (_hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        private IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
        {
            // Keep key-down and key-up state locally: asynchronous OS key state is
            // not updated until after a low-level keyboard callback returns.
            var kind = message.ToInt64();
            if (code >= 0 && (kind == 0x100 || kind == 0x104 || kind == 0x101 || kind == 0x105))
            {
                try
                {
                    var key = Marshal.ReadInt32(data);
                    if (kind == 0x100 || kind == 0x104)
                    {
                        if (!_pressed.Contains(key)) _pressed.Add(key);
                    }
                    else _pressed.Remove(key);
                    if (_pressed.Count == 0) _display("", false);
                    else
                    {
                        var mainKey = _pressed.LastOrDefault(k => !IsModifier(k));
                        if (mainKey == 0) mainKey = _pressed.Last();
                        _display(FormatShortcut(mainKey,
                            Pressed(0x11, 0xA2, 0xA3), Pressed(0x12, 0xA4, 0xA5),
                            Pressed(0x10, 0xA0, 0xA1), Pressed(0x5B, 0x5C)), true);
                    }
                }
                catch { /* A display hint must never interfere with keyboard delivery. */ }
            }
            return CallNextHookEx(_hook, code, message, data);
        }

        private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
        private bool Pressed(params int[] keys) => keys.Any(k => _pressed.Contains(k));
        private static bool IsModifier(int key) => key == 0x10 || key == 0x11 || key == 0x12 || key == 0x5B || key == 0x5C || (key >= 0xA0 && key <= 0xA5);
        internal static string FormatShortcut(int key, bool ctrl, bool alt, bool shift, bool win)
        {
            var parts = new List<string>();
            if (ctrl || key == 0x11 || key == 0xA2 || key == 0xA3) parts.Add("Ctrl");
            if (alt || key == 0x12 || key == 0xA4 || key == 0xA5) parts.Add("Alt");
            if (shift || key == 0x10 || key == 0xA0 || key == 0xA1) parts.Add("Shift");
            if (win || key == 0x5B || key == 0x5C) parts.Add("Win");
            if (key != 0x10 && key != 0x11 && key != 0x12 && key != 0x5B && key != 0x5C && (key < 0xA0 || key > 0xA5))
            {
                var name = KeyInterop.KeyFromVirtualKey(key).ToString();
                if (key >= 0x30 && key <= 0x39) name = ((char)key).ToString();
                if (name == "Return") name = "Enter";
                if (name == "Back") name = "Backspace";
                if (name == "Capital") name = "Caps Lock";
                parts.Add(name);
            }
            return string.Join(" + ", parts);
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
