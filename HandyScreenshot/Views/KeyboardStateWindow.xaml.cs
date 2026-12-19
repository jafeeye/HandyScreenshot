using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;
namespace HandyScreenshot.Views
{
 public partial class KeyboardStateWindow : Window
 {
  public static KeyboardStateWindow? Current { get; private set; }
  private KeyboardHintListener? _listener;
  private bool _closed,_dragging;
  private readonly DispatcherTimer _release=new(){Interval=TimeSpan.FromMilliseconds(900)};
  public static void Toggle(Point anchor)
  {
   if(Current!=null){Current.Close();return;}
   var window=new KeyboardStateWindow();
   try{
    window.Show();window.UpdateLayout();
    var monitors=MonitorHelper.GetMonitorInfos();var monitor=monitors.FirstOrDefault(m=>m.PhysicalScreenRect.Contains((int)anchor.X,(int)anchor.Y))??monitors.First(m=>m.IsPrimaryScreen);
    var work=monitor.PhysicalWorkArea;var width=(int)Math.Ceiling(window.ActualWidth/monitor.ScaleX);var height=(int)Math.Ceiling(window.ActualHeight/monitor.ScaleY);
    SetWindowPos(window.GetHandle(),IntPtr.Zero,Math.Clamp((int)anchor.X,work.X,Math.Max(work.X,work.X+work.Width-width)),Math.Clamp((int)anchor.Y-height-8,work.Y,Math.Max(work.Y,work.Y+work.Height-height)),width,height,SWP_NOZORDER|SWP_NOACTIVATE);
    window._listener=new KeyboardHintListener(window.QueueState);Current=window;
   }catch(Exception ex){window.Close();MessageBox.Show("無法開啟鍵盤狀態："+ex.Message,"鍵盤按鍵狀態");}
  }
  private KeyboardStateWindow()
  {
   InitializeComponent();_release.Tick+=(_,_)=>{_release.Stop();KeysText.Text="等待按鍵…";KeysText.Opacity=1;};
   Closed+=(_,_)=>{_closed=true;_release.Stop();_listener?.Dispose();_listener=null;if(Current==this)Current=null;};
  }
  private void QueueState(string text,bool down)
  {
   if(_closed||Dispatcher.HasShutdownStarted)return;
   Dispatcher.BeginInvoke(new Action(()=>{if(_closed)return;_release.Stop();if(down){KeysText.Text=text;KeysText.Opacity=1;StateText.Text="按住中";}else{KeysText.Opacity=.5;StateText.Text="已放開";_release.Start();}}));
  }
  public static bool OwnsInput(int x,int y)
  {var w=Current;return w!=null&&w.IsVisible&&(w._dragging||new Rect(w.RenderSize).Contains(w.PointFromScreen(new Point(x,y))));}
  private void DragPanel(object s,MouseButtonEventArgs e){if(e.OriginalSource is System.Windows.Controls.Button)return;_dragging=true;try{DragMove();}finally{_dragging=false;}e.Handled=true;}
  private void Close_Click(object s,RoutedEventArgs e)=>Close();
 }
}
