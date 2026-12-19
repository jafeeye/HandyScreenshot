using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
 public partial class ClockWindow : Window
 {
  public static ClockWindow? Current { get; private set; }
  private static readonly TimeZoneInfo ClockZone = TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time");
  private bool _dragging, _renderingSubscribed;
  public static void ShowClock(Point anchor)
  {
   if (Current != null) { Current.Show(); Current.Activate(); return; }
   var window=new ClockWindow(); Current=window; window.Show(); window.UpdateLayout();
   var monitors=MonitorHelper.GetMonitorInfos();
   var monitor=monitors.FirstOrDefault(m=>m.PhysicalScreenRect.Contains((int)anchor.X,(int)anchor.Y)) ?? monitors.First(m=>m.IsPrimaryScreen);
   var work=monitor.PhysicalWorkArea; var width=(int)Math.Ceiling(window.ActualWidth/monitor.ScaleX); var height=(int)Math.Ceiling(window.ActualHeight/monitor.ScaleY);
   var x=Math.Clamp((int)anchor.X,work.X,Math.Max(work.X,work.X+work.Width-width));
   var y=Math.Clamp((int)anchor.Y-height-8,work.Y,Math.Max(work.Y,work.Y+work.Height-height));
   SetWindowPos(window.GetHandle(),IntPtr.Zero,x,y,width,height,SWP_NOZORDER|SWP_NOACTIVATE); window.Activate();
  }
  public static bool OwnsInput(int x,int y)
  {
   var window=Current;
   return window!=null && window.IsVisible && (window._dragging || window.PrecisionBox.IsDropDownOpen || window.IsMouseCaptureWithin || new Rect(window.RenderSize).Contains(window.PointFromScreen(new Point(x,y))));
  }
  private ClockWindow()
  {
   InitializeComponent(); RefreshTime();
   IsVisibleChanged+=(_,_)=>SetRendering(IsVisible);
   Closed+=(_,_)=>{SetRendering(false);if(Current==this)Current=null;};
  }
  private void SetRendering(bool enabled)
  {
   if(enabled==_renderingSubscribed)return;
   _renderingSubscribed=enabled;
   if(enabled){RefreshTime();CompositionTarget.Rendering+=OnFrame;}
   else CompositionTarget.Rendering-=OnFrame;
  }
  private void OnFrame(object? s,EventArgs e)=>RefreshTime();
  private void RefreshTime()
  {
   if(TimeText==null || DateText==null || PrecisionBox==null)return;
   // Read the actual clock on each frame instead of accumulating timer ticks.
   var now=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,ClockZone);
   TimeText.Text=now.ToString(PrecisionBox.SelectedIndex==1 ? "HH:mm:ss.fff" : "HH:mm:ss",CultureInfo.InvariantCulture);
   DateText.Text=now.ToString("yyyy-MM-dd dddd",CultureInfo.GetCultureInfo("zh-TW"));
  }
  private void Precision_Changed(object s,SelectionChangedEventArgs e)=>RefreshTime();
  private void DragClock(object s,MouseButtonEventArgs e)
  {
   for(var element=e.OriginalSource as DependencyObject;element!=null && element!=s;element=element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
    if(element is ComboBox || element is Button)return;
   if(e.LeftButton!=MouseButtonState.Pressed)return;
   _dragging=true;try{DragMove();}finally{_dragging=false;}e.Handled=true;
  }
  private void Close_Click(object s,RoutedEventArgs e)=>Close();
  private void Clock_KeyDown(object s,KeyEventArgs e)
  {
   if(PrecisionBox.IsDropDownOpen)return;
   if(e.Key==Key.Escape){Close();e.Handled=true;}
  }
 }
}
