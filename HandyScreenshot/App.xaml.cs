using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using HandyScreenshot.Properties;
using HandyScreenshot.Views;

namespace HandyScreenshot
{
    public partial class App
    {
        private static readonly HotkeyBinding DefaultBinding =
            new(ModifierKeys.Control | ModifierKeys.Shift, Key.A);
        private static readonly HotkeyBinding DefaultTextCaptureBinding =
            new(ModifierKeys.Control | ModifierKeys.Shift, Key.N);

        private NotifyIcon? _trayIcon;
        private ToolStripMenuItem? _captureItem;
        private ToolStripMenuItem? _toolboxItem;
        private IDisposable? _hotKeyRegistration;
        private HotkeyBinding _activeBinding;
        private HotkeyBinding? _activeToolboxBinding;
        private HotkeyBinding _activeTextCaptureBinding;
        private SettingsWindow? _settingsWindow;
        public static bool IsExiting { get; private set; }
        internal static bool ProbePrimaryMonitorOnly { get; private set; }
        internal static bool MemoryProbeEnabled { get; private set; }
        private static bool ProbeLongRun { get; set; }
        private int _probeCycles;
        private System.Windows.Threading.DispatcherTimer? _probeTimer;
        private bool _probeCaptureOpen;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ProbePrimaryMonitorOnly = Array.IndexOf(e.Args, "--memory-probe-primary") >= 0;
            MemoryProbeEnabled = Array.IndexOf(e.Args, "--memory-probe-primary") >= 0 || Array.IndexOf(e.Args, "--memory-probe-cycle") >= 0 || Array.IndexOf(e.Args, "--memory-probe-long") >= 0;
            ProbeLongRun = Array.IndexOf(e.Args, "--memory-probe-long") >= 0;
            if (Settings.Default.SoftwareRendering || Array.IndexOf(e.Args, "--memory-probe-software") >= 0)
                RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            CreateTrayIcon();
            MemoryProbe.Record("startup-tray");
            TextConversionTool.Initialize();
            DesktopNotes.InitializeShortcuts();

            var savedBinding = HotkeyBinding.TryParse(Settings.Default.ScreenshotHotkey, out var parsed)
                ? parsed
                : DefaultBinding;
            try
            {
                var toolbox = HotkeyBinding.TryParse(Settings.Default.ToolboxHotkey, out var parsedToolbox) ? (HotkeyBinding?)parsedToolbox : null;
                var textCapture = HotkeyBinding.TryParse(Settings.Default.TextCaptureHotkey, out var parsedTextCapture) ? parsedTextCapture : DefaultTextCaptureBinding;
                if (toolbox.HasValue && toolbox.Value.Equals(savedBinding)) toolbox = null;
                if (textCapture.Equals(savedBinding) || (toolbox.HasValue && textCapture.Equals(toolbox.Value))) textCapture = DefaultTextCaptureBinding;
                try { RegisterBinding(savedBinding, toolbox, textCapture); }
                catch (Win32Exception) when (toolbox.HasValue)
                {
                    RegisterBinding(savedBinding, null, textCapture);
                    _trayIcon?.ShowBalloonTip(5000, "工具箱列快速鍵未啟用", "快速鍵可能已被其他程式占用，仍可從系統匣選單開啟工具箱列。", ToolTipIcon.Warning);
                }
            }
            catch (Win32Exception)
            {
                if (!savedBinding.Equals(DefaultBinding))
                {
                    try { RegisterBinding(DefaultBinding, null, DefaultTextCaptureBinding); }
                    catch (Win32Exception) { ShowHotkeyWarning(); }
                }
                else
                {
                    ShowHotkeyWarning();
                }
            }

            if (Array.IndexOf(e.Args, "--paper-todo") >= 0) DesktopNotes.Open();
            else ScreenshotHelper.StartScreenshot();
            if (MemoryProbeEnabled && (Array.IndexOf(e.Args, "--memory-probe-cycle") >= 0 || ProbePrimaryMonitorOnly || ProbeLongRun))
            {
                _probeTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                _probeTimer.Tick += ProbeTimer_Tick;
                _probeTimer.Start();
            }
        }


        private void ProbeTimer_Tick(object? sender, EventArgs e)
        {
            if (_probeCaptureOpen)
            {
                ScreenshotHelper.EndCapture();
                _probeCaptureOpen = false;
                _probeCycles++;
                var maxCycles = ProbeLongRun ? 8 : 2;
                if (_probeCycles >= maxCycles)
                {
                    _probeTimer?.Stop();
                    _probeTimer = null;
                    return;
                }

                // Leave a short idle interval between captures so the
                // post-GC sample is recorded before the next allocation.
                _probeTimer!.Interval = TimeSpan.FromSeconds(3);
                return;
            }

            ScreenshotHelper.StartScreenshot();
            _probeCaptureOpen = true;
            _probeTimer!.Interval = TimeSpan.FromSeconds(2);
        }

        private void CreateTrayIcon()
        {
            var menu = new ContextMenuStrip();
            _captureItem = new ToolStripMenuItem("開始截圖", null,
                (_, _) => Dispatcher.BeginInvoke(new Action(ScreenshotHelper.StartScreenshot)));
            menu.Items.Add(_captureItem);
            _toolboxItem = new ToolStripMenuItem("工具箱列", null,
                (_, _) => Dispatcher.BeginInvoke(new Action(FloatingToolboxWindow.ShowStandalone)));
            menu.Items.Add(_toolboxItem);
            menu.Items.Add("便籤管理", null, (_, _) => Dispatcher.BeginInvoke(new Action(DesktopNotes.ShowMenu)));
            menu.Items.Add("設定", null, (_, _) => Dispatcher.BeginInvoke(new Action(OpenSettings)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("結束程式", null, (_, _) => RequestExit());

            _trayIcon = new NotifyIcon
            {
                Text = "HandyScreenshot",
                Icon = SystemIcons.Application,
                Visible = true,
                ContextMenuStrip = menu
            };
            _trayIcon.MouseClick += (_, e) =>
            {
                if (e.Button != MouseButtons.Left || IsExiting)
                    return;

                // NotifyIcon only opens ContextMenuStrip automatically for the
                // context-menu mouse button. Show the same menu for a left click.
                var location = System.Windows.Forms.Cursor.Position;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!IsExiting)
                        menu.Show(location);
                }));
            };
            _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(ScreenshotHelper.StartScreenshot));
        }

        private void OpenSettings() => OpenSettings(null);
        public void RequestExit()
        {
            if (IsExiting) return;
            IsExiting = true;
            DesktopNotes.Close();
            // Let the tray menu finish its click before disposing its native resources.
            Dispatcher.BeginInvoke(new Action(Shutdown));
        }

        public void OpenSettings(System.Windows.Window? owner, string? section = null)
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.SelectSection(section);
                _settingsWindow.Activate();
                return;
            }

            var current = _hotKeyRegistration == null ? DefaultBinding : _activeBinding;
            var window = new SettingsWindow(current, toolboxBinding: _activeToolboxBinding, textCaptureBinding: _activeTextCaptureBinding);
            if (owner != null) { window.Owner = owner; window.Topmost = owner.Topmost; }
            window.SelectSection(section);
            _settingsWindow = window;
            var resumeCapture = ScreenshotHelper.SuspendCapture();
            var explorer = ExplorerIntegration.Current;
            if (explorer != null) explorer.IsSettingsOpen = true;
            try
            {
                if (window.ShowDialog() != true) return;

                var chosen = window.SelectedBinding;
                if (_hotKeyRegistration == null || !_activeBinding.Equals(chosen) || !Nullable.Equals(_activeToolboxBinding, window.SelectedToolboxBinding) || !_activeTextCaptureBinding.Equals(window.SelectedTextCaptureBinding))
                {
                    try
                    {
                        // Keep the existing shortcut until the replacement is registered.
                        RegisterBinding(chosen, window.SelectedToolboxBinding, window.SelectedTextCaptureBinding);
                    }
                    catch (Win32Exception exception)
                    {
                        System.Windows.MessageBox.Show(
                            $"無法套用快速鍵，可能已被其他程式占用；已保留原本的快速鍵。\n{exception.Message}",
                            "快捷鍵設定", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                Settings.Default.ScreenshotHotkey = chosen.ToString();
                Settings.Default.ToolboxHotkey = window.SelectedToolboxBinding?.ToString() ?? "";
                Settings.Default.TextCaptureHotkey = window.SelectedTextCaptureBinding.ToString();
                window.SelectedCompression.ApplyToSettings();
                window.SelectedToolbarLayout.ApplyToSettings();
                Settings.Default.SoftwareRendering = window.SelectedSoftwareRendering;
                Settings.Default.Save();
                ScreenshotHelper.ApplyToolbarLayout();
                ExplorerIntegration.ApplyStorageOptions(window.SelectedStorage);
            }
            catch (Exception ex) { System.Windows.MessageBox.Show("設定儲存失敗：" + ex.Message, "設定", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally
            {
                if (explorer != null) explorer.IsSettingsOpen = false;
                if (resumeCapture) ScreenshotHelper.ResumeCapture();
                _settingsWindow = null;
            }
        }

        public void NotifySaved(string path) => _trayIcon?.ShowBalloonTip(3000, "截圖已儲存", path, ToolTipIcon.Info);

        private void RegisterBinding(HotkeyBinding binding, HotkeyBinding? toolbox = null, HotkeyBinding? textCapture = null)
        {
            textCapture ??= DefaultTextCaptureBinding;
            if ((toolbox.HasValue && (toolbox.Value.Equals(binding) || toolbox.Value.Equals(textCapture.Value))) || textCapture.Value.Equals(binding)) throw new ArgumentException("快速鍵不能重複。");
            var previous = _activeBinding;
            var previousToolbox = _activeToolboxBinding;
            var previousTextCapture = _activeTextCaptureBinding;
            var hadPrevious = _hotKeyRegistration != null;
            _hotKeyRegistration?.Dispose();
            _hotKeyRegistration = null;
            IDisposable Register(HotkeyBinding capture, HotkeyBinding? tools, HotkeyBinding text) => GlobalHotKey.Start(register => {
                register(capture.Modifiers, capture.Key, ScreenshotHelper.StartScreenshot);
                register(text.Modifiers, text.Key, DesktopNotes.HandleTextCaptureHotkey);
                if (tools.HasValue) register(tools.Value.Modifiers, tools.Value.Key, FloatingToolboxWindow.ShowStandalone);
            });
            try { _hotKeyRegistration = Register(binding, toolbox, textCapture.Value); }
            catch
            {
                if (hadPrevious) _hotKeyRegistration = Register(previous, previousToolbox, previousTextCapture);
                throw;
            }
            _activeBinding = binding;
            _activeToolboxBinding = toolbox;
            _activeTextCaptureBinding = textCapture.Value;
            if (_captureItem != null) _captureItem.Text = $"開始截圖  {binding}";
            if (_toolboxItem != null) _toolboxItem.Text = toolbox.HasValue ? $"工具箱列  {toolbox.Value}" : "工具箱列";
        }

        private void ShowHotkeyWarning()
        {
            _trayIcon?.ShowBalloonTip(5000, "截圖快捷鍵未啟用",
                "快捷鍵已被其他程式占用，請從「設定」選擇新組合。",
                ToolTipIcon.Warning);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            IsExiting = true;
            DesktopNotes.Close();
            TextConversionTool.Shutdown();
            ScreenshotHelper.EndCapture();
            ScreenshotHelper.CloseReusableCaptureWindows();
            DesktopIcons.RestoreOriginalVisibility();
            _hotKeyRegistration?.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            while (SharedProperties.Disposables.Count > 0)
                SharedProperties.Disposables.Pop().Dispose();
            base.OnExit(e);
        }
    }
}
