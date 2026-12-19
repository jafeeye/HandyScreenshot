using System;
using System.Threading.Tasks;
using System.Windows;
using HandyScreenshot.Views;

namespace HandyScreenshot.Helpers
{
 internal static class FlowInkLauncher
 {
  internal static FlowInk.MainWindow? Current { get; private set; }
  internal static bool IsRunning => Current!=null;
  private static bool _resumeCapture;
  private static Window? _hiddenToolbar;
  public static Task LaunchAsync(Window owner)
  {
   if(Current!=null){Current.Show();Current.Activate();return Task.CompletedTask;}
   _resumeCapture=ScreenshotHelper.SuspendCapture();
   if(owner is FloatingToolboxWindow&&owner.IsVisible){_hiddenToolbar=owner;owner.Hide();}
   try
   {
    var window=new FlowInk.MainWindow();Current=window;
    window.Closed+=(_,_)=>{if(!ReferenceEquals(Current,window))return;Current=null;RestoreCapture();};
    window.Show();window.Activate();
   }
   catch(Exception ex)
   {
    if(Current!=null){var window=Current;Current=null;window.Close();}
    RestoreCapture();
    MessageBox.Show("無法開啟螢幕標註："+ex.Message,"螢幕標註",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
   return Task.CompletedTask;
  }
  private static void RestoreCapture()
  {
   var resume=_resumeCapture;_resumeCapture=false;
   var toolbar=_hiddenToolbar;_hiddenToolbar=null;
   if(App.IsExiting || Application.Current?.Dispatcher.HasShutdownStarted!=false)return;
   if(resume)ScreenshotHelper.ResumeCapture();
   if(toolbar!=null&&ReferenceEquals(FloatingToolboxWindow.Current,toolbar)){toolbar.Show();toolbar.Activate();}
  }
 }
}
