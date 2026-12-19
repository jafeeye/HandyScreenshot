using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using HandyScreenshot.Controls;
using Microsoft.Win32;

namespace HandyScreenshot.Helpers
{
 public static class TextConversionTool
 {
  private static AutomationElement? _externalFocus;
  private static volatile bool _tracking;
  private static Task _subscription = Task.CompletedTask;
  public static bool IsMenuOpen { get; private set; }
  [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
  public static void Initialize()
  {
   if (_tracking) return; _tracking = true;
   // UI Automation may call back into the UI thread. Never subscribe/remove on that thread.
   _subscription = Task.Run(() => {
    try { if (!_tracking) return; Remember(AutomationElement.FocusedElement); Automation.AddAutomationFocusChangedEventHandler(FocusChanged); } catch { }
   });
  }
  public static void Shutdown()
  {
   if (!_tracking) return; _tracking = false; _externalFocus = null;
   _subscription.ContinueWith(_ => { try { Automation.RemoveAutomationFocusChangedEventHandler(FocusChanged); } catch { } }, TaskScheduler.Default);
  }
  private static void FocusChanged(object sender, AutomationFocusChangedEventArgs e) { if (_tracking && sender is AutomationElement element) Remember(element); }
  private static void Remember(AutomationElement element) { try { if (element.Current.ProcessId != Process.GetCurrentProcess().Id) _externalFocus = element; } catch { } }
  private static (string Text, Func<string, Task> Apply)? ReadSelection()
  {
    var element = _externalFocus;
    if (element != null && !element.Current.IsPassword && element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) {
     var ranges = ((TextPattern)pattern).GetSelection();
     if (ranges.Length != 1) return null;
     var range = ranges[0].Clone(); var text = range.GetText(-1);
     if (string.IsNullOrEmpty(text) || (range.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is bool readOnly && readOnly)) return null;
     var processId = element.Current.ProcessId; var root = element;
     for (var parent = TreeWalker.ControlViewWalker.GetParent(root); parent != null && parent.Current.ProcessId == processId; parent = TreeWalker.ControlViewWalker.GetParent(root)) root = parent;
     var handle = new IntPtr(root.Current.NativeWindowHandle);
     return (text, async converted => {
      if (range.GetText(-1) != text) throw new InvalidOperationException("原文字已變更，請重新選取。");
      var resume = ScreenshotHelper.SuspendCapture();
      try {
       if (handle == IntPtr.Zero || !SetForegroundWindow(handle)) throw new InvalidOperationException("無法切回原文字視窗，請重新選取。");
       element.SetFocus(); range.Select(); await Task.Delay(100);
       GetWindowThreadProcessId(GetForegroundWindow(), out var foregroundProcess);
       if (foregroundProcess != (uint)processId || !AutomationElement.FocusedElement.Equals(element)) throw new InvalidOperationException("文字焦點已改變，請重新選取。");
       var current = ((TextPattern)element.GetCurrentPattern(TextPattern.Pattern)).GetSelection();
       if (current.Length != 1 || !current[0].Compare(range) || current[0].GetText(-1) != text) throw new InvalidOperationException("選取範圍已改變，請重新選取。");
       Clipboard.SetText(converted); System.Windows.Forms.SendKeys.SendWait("^v"); await Task.Delay(200);
      } finally { if (resume) ScreenshotHelper.ResumeCapture(); }
     });
    }
   return null;
  }
  public static void ShowMenu(Button button, AnnotationCanvas? canvas)
  {
   var annotation = canvas?.GetTextConversionTarget();
   (string Text, Func<string, Task> Apply)? target;
   try {
    if (annotation.HasValue) { var captured = annotation.Value; target = (captured.Text, result => { captured.Apply(result); return Task.CompletedTask; }); }
    else target = ReadSelection();
   }
   catch (Exception ex) { MessageBox.Show("無法讀取文字：" + ex.Message, "簡繁轉換"); return; }
   var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
   for (int i = 0; i < 4; i++) {
    var kind = (ChineseConversion)i;
    var item = new MenuItem { Header = ChineseTextConversion.Labels[i] };
    item.Click += async (_, _) => {
     menu.IsOpen = false;
     try {
      if (!target.HasValue || string.IsNullOrEmpty(target.Value.Text)) { MessageBox.Show("請先選取文字標註，或其他程式中可以編輯的文字，再選擇轉換方式。", "簡繁轉換"); return; }
      var result = ChineseTextConversion.Convert(target.Value.Text, kind);
      await target.Value.Apply(result);
     } catch (Exception ex) { MessageBox.Show("轉換失敗：" + ex.Message, "簡繁轉換"); }
    };
    menu.Items.Add(item);
   }
   menu.Closed += (_, _) => IsMenuOpen = false;
   button.ContextMenu = menu; IsMenuOpen = true; menu.IsOpen = true;
  }
 }
}
