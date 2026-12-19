using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HandyScreenshot.Helpers
{
 internal static class DesktopIcons
 {
  private static bool? _originalVisible, _lastApplied;
  private delegate bool EnumWindowCallback(IntPtr window,IntPtr parameter);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindow(string className,string? title);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
  [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback,IntPtr parameter);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr window,StringBuilder text,int count);
  [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window,int command);
  private static IntPtr FindIcons()
  {
   IntPtr FindList(IntPtr root) { if(root==IntPtr.Zero)return IntPtr.Zero;var view=FindWindowEx(root,IntPtr.Zero,"SHELLDLL_DefView",null); return view==IntPtr.Zero ? IntPtr.Zero : FindWindowEx(view,IntPtr.Zero,"SysListView32",null); }
   var icons=FindList(FindWindow("Progman",null));
   if(icons!=IntPtr.Zero)return icons;
   EnumWindows((window,_)=>{
    var name=new StringBuilder(256);GetClassName(window,name,name.Capacity);
    if(name.ToString() is "WorkerW" or "Progman") icons=FindList(window);
    return icons==IntPtr.Zero;
   },IntPtr.Zero);
   return icons;
  }
  public static bool TryGetHidden(out bool hidden)
  {
   var icons=FindIcons();hidden=icons!=IntPtr.Zero&&!IsWindowVisible(icons);return icons!=IntPtr.Zero;
  }
  public static void SetHidden(bool hidden)
  {
   var icons=FindIcons();if(icons==IntPtr.Zero)throw new InvalidOperationException("找不到 Windows 桌面圖示，請確認檔案總管正在執行。");
   _originalVisible ??= IsWindowVisible(icons);
   ShowWindow(icons,hidden ? 0 : 5);
   var visible=IsWindowVisible(icons);
   if(visible==hidden)throw new InvalidOperationException("無法變更桌面圖示的顯示狀態。");
   _lastApplied=visible;CaptureAppearance.Current.DesktopIconsHidden=!visible;
  }
  public static void RestoreOriginalVisibility()
  {
   var icons=FindIcons();
   if(icons!=IntPtr.Zero&&_originalVisible.HasValue&&_lastApplied.HasValue&&IsWindowVisible(icons)==_lastApplied.Value)
    ShowWindow(icons,_originalVisible.Value ? 5 : 0);
   if(TryGetHidden(out var hidden))CaptureAppearance.Current.DesktopIconsHidden=hidden;
   _originalVisible=null;_lastApplied=null;
  }
 }
}
