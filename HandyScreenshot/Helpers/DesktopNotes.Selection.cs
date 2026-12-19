using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace HandyScreenshot.Helpers
{
 internal static partial class DesktopNotes
 {
  private static bool readingSelection;
  [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
  private static string? ReadSelection(IntPtr foreground)
  {
   try
   {
    var element = AutomationElement.FocusedElement;
    GetWindowThreadProcessId(foreground, out uint pid);
    if (foreground != GetForegroundWindow() || element == null || element.Current.IsPassword || element.Current.ProcessId != pid) return null;
    if (!element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) return null;
    var text = string.Join(Environment.NewLine, ((TextPattern)pattern).GetSelection().Select(r => r.GetText(-1)).Where(s => s.Length > 0));
    return string.IsNullOrWhiteSpace(text) ? null : text;
   }
   catch { return null; }
  }
  internal static async void HandleCaptureHotkey()
  {
   if (readingSelection || App.IsExiting) return;
   readingSelection = true;
   try
   {
    var foreground = GetForegroundWindow();
    var probe = Task.Run(() => ReadSelection(foreground));
    var completed = await Task.WhenAny(probe, Task.Delay(600));
    if (App.IsExiting) return;
    var text = completed == probe && foreground == GetForegroundWindow() ? await probe : null;
    if (text != null) Open(text);
    else ScreenshotHelper.StartScreenshot();
   }
   finally { readingSelection = false; }
  }
  internal static async void HandleTextCaptureHotkey()
  {
   if (readingSelection || App.IsExiting) return;
   readingSelection = true;
   try
   {
    var foreground = GetForegroundWindow();
    var probe = Task.Run(() => ReadSelection(foreground));
    var completed = await Task.WhenAny(probe, Task.Delay(600));
    if (App.IsExiting) return;
    var text = completed == probe && foreground == GetForegroundWindow() ? await probe : null;
    if (text != null) Open(text);
   }
   finally { readingSelection = false; }
  }
 }
}

