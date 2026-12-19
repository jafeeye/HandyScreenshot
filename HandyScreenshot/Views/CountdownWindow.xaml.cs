using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
 public partial class CountdownWindow : Window
 {
  public static CountdownWindow? Current { get; private set; }
  private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
  private readonly Stopwatch _elapsed = new();
  private TimeSpan _duration;
  private bool _dragging;
  public static void ShowCountdown(Point anchor)
  {
   if (Current != null) { Current.Show(); Current.Activate(); return; }
   var window = new CountdownWindow(); Current = window; window.Show(); window.UpdateLayout();
   var monitors = MonitorHelper.GetMonitorInfos();
   var monitor = monitors.FirstOrDefault(m => m.PhysicalScreenRect.Contains((int)anchor.X, (int)anchor.Y)) ?? monitors.First(m => m.IsPrimaryScreen);
   var work = monitor.PhysicalWorkArea;
   var width = (int)Math.Ceiling(window.ActualWidth / monitor.ScaleX);
   var height = (int)Math.Ceiling(window.ActualHeight / monitor.ScaleY);
   var x = Math.Clamp((int)anchor.X - width / 2, work.X, Math.Max(work.X, work.X + work.Width - width));
   var y = Math.Clamp((int)anchor.Y - height - 8, work.Y, Math.Max(work.Y, work.Y + work.Height - height));
   SetWindowPos(window.GetHandle(), IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE); window.Activate();
  }
  public static bool OwnsInput(int x, int y)
  {
   var window = Current;
   return window != null && window.IsVisible && (window._dragging || window.IsMouseCaptureWithin || new Rect(window.RenderSize).Contains(window.PointFromScreen(new Point(x, y))));
  }
  private CountdownWindow()
  {
   InitializeComponent(); _timer.Tick += Timer_Tick;
   Closed += (_, _) => { _timer.Stop(); _elapsed.Stop(); if (Current == this) Current = null; };
  }
  private void Start_Click(object sender, RoutedEventArgs e)
  {
   if (_elapsed.IsRunning)
   {
    _elapsed.Stop(); _timer.Stop(); StartButton.Content = "繼續"; StatusText.Text = "已暫停"; return;
   }
   if (SecondsBox.IsEnabled)
   {
    if (!int.TryParse(SecondsBox.Text.Trim(), out var seconds) || seconds < 1 || seconds > 999)
    { StatusText.Text = "請輸入 1 至 999 秒"; SecondsBox.Focus(); SecondsBox.SelectAll(); return; }
    _duration = TimeSpan.FromSeconds(seconds); _elapsed.Reset();
   }
   SecondsBox.IsEnabled = false; StartButton.Content = "暫停"; StatusText.Text = "倒數中…"; _elapsed.Start(); _timer.Start(); UpdateRemaining();
  }
  private void Timer_Tick(object? sender, EventArgs e)
  {
   if (_elapsed.Elapsed >= _duration) { _timer.Stop(); _elapsed.Stop(); RemainingText.Text = "00:00.0"; StatusText.Text = "時間到！"; StartButton.Content = "開始"; SecondsBox.IsEnabled = true; System.Media.SystemSounds.Exclamation.Play(); return; }
   UpdateRemaining();
  }
  private void UpdateRemaining()
  {
   var remaining = TimeSpan.FromSeconds(Math.Max(0, (_duration - _elapsed.Elapsed).TotalSeconds));
   RemainingText.Text = remaining.ToString(@"mm\:ss\.f");
  }
  private void Reset_Click(object sender, RoutedEventArgs e) { _timer.Stop(); _elapsed.Reset(); StartButton.Content = "開始"; SecondsBox.IsEnabled = true; RemainingText.Text = "00:00.0"; StatusText.Text = "輸入秒數後按開始"; }
  private void DragCountdown(object sender, MouseButtonEventArgs e) { if (e.LeftButton != MouseButtonState.Pressed) return; _dragging = true; try { DragMove(); } finally { _dragging = false; } e.Handled = true; }
  private void Close_Click(object sender, RoutedEventArgs e) => Close();
  private void Countdown_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } else if (e.Key == Key.Enter) { Start_Click(sender, e); e.Handled = true; } }
 }
}
