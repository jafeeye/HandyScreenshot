using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using HandyScreenshot.ViewModels;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
 public partial class FloatingToolboxWindow : Window
 {
  public static FloatingToolboxWindow? Current { get; private set; }
  private bool _closed, _busy, _dragging;
  private ReadOnlyRect _region;
  private FloatingToolboxWindow(ReadOnlyRect region)
  {
   _region=region; InitializeComponent();
   Closed += (_, _) => { _closed=true; if (Current==this) Current=null; };
  }
  public static void ShowToolbox(MainWindow source, Point anchor)
  {
   ShowToolbox(source.ToolboxRegion, anchor);
  }
  public static void ShowStandalone()
  {
   if (App.IsExiting) return;
   var point=Win32Helper.GetPhysicalMousePosition();
   var anchor=new Point(point.X,point.Y);
   var monitors=MonitorHelper.GetMonitorInfos();
   var monitor=monitors.FirstOrDefault(m=>m.PhysicalScreenRect.Contains(point.X,point.Y)) ?? monitors.First(m=>m.IsPrimaryScreen);
   ShowToolbox(CaptureWindow?.ToolboxRegion ?? monitor.PhysicalScreenRect,anchor);
  }
  private static void ShowToolbox(ReadOnlyRect region, Point anchor)
  {
   if (Current != null) { Current._region=region; if (!Current._busy) { Current.Show(); Current.Activate(); } return; }
   var window=new FloatingToolboxWindow(region); Current=window;
   window.Show(); window.UpdateLayout();
   var monitor=MonitorHelper.GetMonitorInfos().FirstOrDefault(m=>m.PhysicalScreenRect.Contains((int)anchor.X,(int)anchor.Y)) ?? MonitorHelper.GetMonitorInfos().First(m=>m.IsPrimaryScreen);
   var work=monitor.PhysicalWorkArea; var width=(int)Math.Ceiling(window.ActualWidth/monitor.ScaleX); var height=(int)Math.Ceiling(window.ActualHeight/monitor.ScaleY);
   var x=Math.Clamp((int)anchor.X,work.X,Math.Max(work.X,work.X+work.Width-width));
   var y=Math.Clamp((int)anchor.Y-height-8,work.Y,Math.Max(work.Y,work.Y+work.Height-height));
   SetWindowPos(window.GetHandle(),IntPtr.Zero,x,y,width,height,SWP_NOZORDER|SWP_NOACTIVATE); window.Activate();
  }
  public static bool OwnsInput(int x,int y)
  {
   var window=Current; return window!=null && window.IsVisible && (window._dragging || window.IsMouseCaptureWithin || new Rect(window.RenderSize).Contains(window.PointFromScreen(new Point(x,y))));
  }
  private static MainWindow? CaptureWindow => Application.Current.Windows.OfType<MainWindow>().FirstOrDefault(w=>w.IsVisible && w.DataContext is MainWindowViewModel vm && vm.State.Mode==ScreenshotMode.Fixed && w.IsToolboxSelectionOwner);
  private MonitorInfo CurrentMonitor()
  {
   var point=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
   return MonitorHelper.GetMonitorInfos().FirstOrDefault(m=>m.PhysicalScreenRect.Contains((int)point.X,(int)point.Y)) ?? MonitorHelper.GetMonitorInfos().First(m=>m.IsPrimaryScreen);
  }
  private void DragToolbar(object s,MouseButtonEventArgs e)
  {
   if(e.LeftButton!=MouseButtonState.Pressed) return;
   _dragging=true; try { DragMove(); } finally { _dragging=false; } e.Handled=true;
  }
  private void Ruler_Click(object s,RoutedEventArgs e)
  {
   var host=CaptureWindow; var region=host?.ToolboxRegion ?? _region;
   RulerWindow.ShowRuler(region);
  }
  private void RestoreToolbar()
  {
   _busy=false; if(_closed) return; Show(); Activate();
  }
  private void QrCode_Click(object s,RoutedEventArgs e)
  {
   if(_busy) return; _busy=true; var host=CaptureWindow; var resume=false; Hide();
   try
   {
    var image=host!=null ? host.GetToolboxImage() : ScreenshotHelper.CaptureScreen(CurrentMonitor().PhysicalScreenRect);
    resume=ScreenshotHelper.SuspendCapture();
    var window=new QrCodeWindow(image);
    window.Closed+=(_,_)=>{ if(resume) ScreenshotHelper.ResumeCapture(); RestoreToolbar(); };
    window.Show();
   }
   catch(Exception ex) { if(resume) ScreenshotHelper.ResumeCapture(); RestoreToolbar(); ShowError(ex); }
  }
  private void Magnifier_Click(object s,RoutedEventArgs e) => StartInspector(false);
  private void ColorPicker_Click(object s,RoutedEventArgs e) => StartInspector(true);
  private void Clock_Click(object s,RoutedEventArgs e) => ClockWindow.ShowClock(PointToScreen(new Point()));
  private void Countdown_Click(object s,RoutedEventArgs e) => CountdownWindow.ShowCountdown(PointToScreen(new Point(ActualWidth / 2, 0)));
  private void TextConversion_Click(object s,RoutedEventArgs e) => TextConversionTool.ShowMenu((System.Windows.Controls.Button)s, CaptureWindow?.AnnotationBoard);
  private async void ScreenAnnotation_Click(object s,RoutedEventArgs e)=>await FlowInkLauncher.LaunchAsync(this);
  private void Whiteboard_Click(object s,RoutedEventArgs e)=>WhiteboardWindow.ShowWhiteboard();
  private void PaperNote_Click(object sender, RoutedEventArgs e) => DesktopNotes.Open();
  private void KeyboardState_Click(object s,RoutedEventArgs e)=>KeyboardStateWindow.Toggle(PointToScreen(new Point()));
  private void StartInspector(bool colorPicker)
  {
   if(_busy) return; _busy=true; Hide();
   try { ScreenInspectorSession.Start(this,colorPicker,RestoreToolbar); }
   catch(Exception ex) { RestoreToolbar(); ShowError(ex); }
  }
  private void ShowError(Exception exception) => MessageBox.Show(this,"無法開啟小工具："+exception.Message,"工具箱",MessageBoxButton.OK,MessageBoxImage.Warning);
  private void Dock_Click(object s,RoutedEventArgs e)
  {
   CaptureWindow?.RestoreToolboxRow(); Close();
  }
  private void Close_Click(object s,RoutedEventArgs e) => Close();
  private void OnPreviewKeyDown(object s,KeyEventArgs e) { if(e.Key==Key.Escape) { Close(); e.Handled=true; } }
 }
}
