using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using Microsoft.Win32;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
    public partial class GifRecorderWindow : Window
    {
        public static GifRecorderWindow? Current { get; private set; }
        private ReadOnlyRect _region;
        private readonly object _regionSync = new object();
        private readonly double _toolbarWidth, _toolbarHeight;
        private ReadOnlyRect _moveStartRegion, _moveBounds;
        private Point _moveStartMouse;
        private bool _dragging;
        private bool _returning;
        private Task? _cleanupTask;
        private readonly GifRecordingSession _session = new GifRecordingSession();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private readonly RecordingFrameWindow _frame;
        private KeyboardHintListener? _keyboard;
        private CancellationTokenSource? _stop;
        private Task? _recording;
        private string? _temporaryPath;
        private bool _closed;
        private bool _running;
        private bool _ready;
        private bool _finishing;

        public GifRecorderWindow(ReadOnlyRect region)
        {
            if (region.Width <= 0 || region.Height <= 0) throw new ArgumentException("請先選取錄影範圍。");
            InitializeComponent();
            _toolbarWidth = Width;
            _toolbarHeight = Height;
            _region = region;
            UpdateRegionText();
            _timer.Tick += (_, _) => RefreshStatus();
            PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
            RecordingWindowHelper.Configure(this);
            _frame = new RecordingFrameWindow(region) { Owner = this };
            _frame.RegionChanged += updated =>
            {
                lock (_regionSync) _region = updated;
                UpdateRegionText();
                PositionControls();
            };
            PositionControls();
            Current = this;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _frame.Show();
            PositionControls();
            RefreshStatus();
            _timer.Start();
        }

        private void PositionControls()
        {
            var monitors = MonitorHelper.GetMonitorInfos();
            var monitor = monitors.FirstOrDefault(m => m.PhysicalScreenRect.Contains(_region.X + _region.Width / 2, _region.Y + _region.Height / 2))
                ?? monitors.First(m => m.IsPrimaryScreen);
            var work = monitor.PhysicalWorkArea;
            var width = (int)Math.Ceiling(_toolbarWidth / monitor.ScaleX);
            var height = (int)Math.Ceiling(_toolbarHeight / monitor.ScaleY);
            var frame = _frame.PhysicalBounds;
            var x = Math.Max(work.X, Math.Min(frame.X + frame.Width - width, work.X + work.Width - width));
            // Dock flush to the outer frame, including its resize handles. At a
            // screen edge use the top, or dock inside a full-screen selection.
            var y = frame.Y + frame.Height;
            if (y + height > work.Y + work.Height) y = frame.Y - height;
            if (y < work.Y) y = Math.Max(work.Y, Math.Min(frame.Y + frame.Height - height, work.Y + work.Height - height));
            SetWindowPos(this.GetHandle(), IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void DragToolbar(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _closed || _finishing) return;
            var mouse = Win32Helper.GetPhysicalMousePosition();
            _moveStartMouse = new Point(mouse.X, mouse.Y);
            _moveStartRegion = _region;
            var screens = MonitorHelper.GetMonitorInfos().Select(m => m.PhysicalScreenRect).ToArray();
            var left = screens.Min(r => r.X);
            var top = screens.Min(r => r.Y);
            _moveBounds = new ReadOnlyRect(left, top, screens.Max(r => r.X + r.Width) - left,
                screens.Max(r => r.Y + r.Height) - top);
            _dragging = Mouse.Capture((IInputElement)sender);
            e.Handled = true;
        }

        private void MoveToolbar(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            if (e.LeftButton != MouseButtonState.Pressed) { StopToolbarDrag(); return; }
            var mouse = Win32Helper.GetPhysicalMousePosition();
            MoveRegion(mouse.X - (int)_moveStartMouse.X, mouse.Y - (int)_moveStartMouse.Y);
            e.Handled = true;
        }

        private void MoveRegion(int dx, int dy)
        {
            var moved = RecordingRegionHelper.Move(_moveStartRegion, dx, dy, _moveBounds);
            _frame.MoveTo(moved.X, moved.Y);
        }

        private void EndToolbarDrag(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            StopToolbarDrag();
            e.Handled = true;
        }

        private void ToolbarLostCapture(object sender, MouseEventArgs e) => _dragging = false;
        private void StopToolbarDrag()
        {
            _dragging = false;
            if (IsMouseCaptureWithin) Mouse.Capture(null);
        }

        private ReadOnlyRect GetRecordingRegion() { lock (_regionSync) return _region; }

        private void UpdateRegionText() => RegionText.Text = $"{_region.Width} × {_region.Height} · 10 FPS";

        private void RefreshStatus()
        {
            if (_closed || _finishing) return;
            var elapsed = TimeSpan.FromMilliseconds(_session.ElapsedMilliseconds).ToString(@"mm\:ss");
            StatusText.Text = _running ? (_session.IsPaused ? "⏸ " : "● ") + elapsed : _ready ? "可儲存 GIF" : "拖曳邊框調整";
            _frame.UpdateState(_running, _running && _session.IsPaused, _session.GetKeyHint());
        }

        private async void Primary_Click(object sender, RoutedEventArgs e)
        {
            if (_running || _finishing) return;
            if (_ready) { SaveRecording(); return; }
            _stop?.Dispose();
            _stop = new CancellationTokenSource();
            _temporaryPath = Path.Combine(Path.GetTempPath(), "HandyScreenshot-" + Guid.NewGuid().ToString("N") + ".gif");
            _frame.SetEditable(false);
            PositionControls();
            _running = true;
            PrimaryButton.Content = "●";
            PrimaryButton.ToolTip = "錄影中";
            PauseButton.Content = "⏸";
            PauseButton.ToolTip = "暫停錄影";
            PrimaryButton.IsEnabled = false;
            PauseButton.IsEnabled = StopButton.IsEnabled = true;
            _session.ShowKeys = KeyHintsButton.IsChecked == true;
            try
            {
                UpdateKeyboardListener();
                _recording = GifRecorder.RecordAsync(_region, _temporaryPath, _stop.Token, _session, GetRecordingRegion);
                RefreshStatus();
                _timer.Start();
                await _recording;
                if (_closed) return;
                _ready = true;
                _running = false;
                _finishing = false;
                _timer.Stop();
                StopKeyboardListener();
                PauseButton.IsEnabled = StopButton.IsEnabled = false;
                RefreshStatus();
                SaveRecording();
            }
            catch (Exception ex)
            {
                if (!_closed) { StatusText.Text = "錄影失敗：" + ex.Message; DeleteTemporaryFile(); }
            }
            finally
            {
                _running = false;
                _finishing = false;
                _timer.Stop();
                _session.Stop();
                StopKeyboardListener();
                if (!_closed)
                {
                    PrimaryButton.Content = _ready ? "▣" : "▶";
                    PrimaryButton.ToolTip = _ready ? "儲存 GIF" : "確認目前範圍並開始錄影";
                    PrimaryButton.IsEnabled = true;
                    PauseButton.IsEnabled = StopButton.IsEnabled = false;
                    _frame.UpdateState(false, false, "");
                    _frame.SetEditable(!_ready);
                    PositionControls();
                }
            }
        }

        private void Pause_Click(object sender, RoutedEventArgs e)
        {
            if (!_running || _finishing) return;
            if (_session.IsPaused) { _session.Resume(); PauseButton.Content = "⏸"; PauseButton.ToolTip = "暫停錄影"; }
            else { _session.Pause(); PauseButton.Content = "▶"; PauseButton.ToolTip = "繼續錄影"; }
            RefreshStatus();
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            if (!_running || _finishing) return;
            _finishing = true;
            StopButton.IsEnabled = PauseButton.IsEnabled = false;
            StatusText.Text = "正在完成 GIF…";
            _timer.Stop();
            StopKeyboardListener();
            _stop?.Cancel();
        }

        private void KeyHints_Changed(object sender, RoutedEventArgs e)
        {
            _session.ShowKeys = KeyHintsButton.IsChecked == true;
            try { UpdateKeyboardListener(); }
            catch (Exception ex)
            {
                KeyHintsButton.IsChecked = false;
                StatusText.Text = "無法顯示按鍵：" + ex.Message;
            }
            if (_frame != null) RefreshStatus();
        }

        private void UpdateKeyboardListener()
        {
            if (!_closed && !_finishing && !_ready && _session.ShowKeys)
                _keyboard ??= new KeyboardHintListener(_session);
            else StopKeyboardListener();
        }
        private void StopKeyboardListener() { _keyboard?.Dispose(); _keyboard = null; }

        private void SaveRecording()
        {
            var dialog = new SaveFileDialog { Filter = "GIF 動畫|*.gif", DefaultExt = ".gif", AddExtension = true, FileName = $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}.gif" };
            if (dialog.ShowDialog(this) != true) { StatusText.Text = "已停止，可按「儲存 GIF」選擇位置。"; return; }
            try { File.Copy(_temporaryPath!, dialog.FileName, true); Close(); }
            catch (Exception ex) { StatusText.Text = "儲存失敗，可重新選擇位置：" + ex.Message; }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
        private async void Back_Click(object sender, RoutedEventArgs e)
        {
            if (_returning || _closed) return;
            _returning = true;
            var region = _region;
            Close(); // Cancel the recording before its completion can open a save dialog.
            if (_cleanupTask != null) await _cleanupTask;
            try
            {
                await Dispatcher.InvokeAsync(() => ScreenshotHelper.StartScreenshot(region), DispatcherPriority.Background);
            }
            catch (Exception ex) { MessageBox.Show("無法返回截圖：" + ex.Message, "返回截圖", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void OnClosing(object? sender, CancelEventArgs e)
        {
            _closed = true;
            StopToolbarDrag();
            _timer.Stop();
            StopKeyboardListener();
            _stop?.Cancel();
            _frame?.Close();
            if (Current == this) Current = null;
        }
        private void OnClosed(object? sender, EventArgs e) => _cleanupTask = CleanupRecordingAsync();

        private async Task CleanupRecordingAsync()
        {
            try { if (_recording != null) await _recording; }
            catch { }
            finally { _stop?.Dispose(); DeleteTemporaryFile(); }
        }
        private void DeleteTemporaryFile()
        {
            try { if (_temporaryPath != null) File.Delete(_temporaryPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
