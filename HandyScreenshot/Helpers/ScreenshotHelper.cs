using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using HandyScreenshot.Common;
using HandyScreenshot.Detection;
using HandyScreenshot.ViewModels;
using HandyScreenshot.Views;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Helpers
{
    public static class ScreenshotHelper
    {
        private static readonly List<MainWindow> CaptureWindows = new();
        private static readonly Dictionary<IntPtr, MainWindow> ReusableCaptureWindows = new();
        private static readonly List<RectDetector> ActiveDetectors = new();
        private static IDisposable? _captureSubscription;
        private static CaptureEscapeListener? _escapeListener;
        private static bool _capturing;
        private static int _captureGeneration;
        internal static string? ExplorerCaptureFolder { get; private set; }
        private static Action? _captureEnded;
        internal static void StartExplorerCapture(string folder,Action ended)
        {
            EndCapture();ExplorerCaptureFolder=Path.GetFullPath(folder);_captureEnded=ended;
            _ = StartScreenshotCoreAsync(null);
        }
        private static bool _captureSuspended;
        private static CursorSnapshot? _cursorSnapshot;
        private static bool _refreshingBackgrounds;
        [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int flags);
        [DllImport("dwmapi.dll")] private static extern int DwmFlush();
        internal static BitmapSource ApplyCursor(BitmapSource source,ReadOnlyRect area) => CaptureAppearance.Current.ShowCursor && _cursorSnapshot != null ? _cursorSnapshot.Composite(source,area) : source;
        internal static void RefreshCursorVisibility()
        {
            foreach(var window in CaptureWindows)window.RefreshCaptureBackground();
        }
        internal static void ApplyToolbarLayout(){foreach(var window in CaptureWindows)window.ApplyCaptureToolbarLayout();}
        internal static async Task RefreshCaptureBackgroundsAsync()
        {
            if(!_capturing||_captureSuspended||_refreshingBackgrounds)return;
            _refreshingBackgrounds=true;
            var utilities=Application.Current.Windows.Cast<Window>().Where(w=>w.IsVisible&&(w is FloatingToolboxWindow || w is ClockWindow || w is CountdownWindow || w is KeyboardStateWindow || w is RulerWindow)).ToArray();
            var resume=SuspendCapture();
            try
            {
                foreach(var window in utilities)window.Hide();
                await Task.Delay(50);
                DwmFlush();
                var snapshots=CaptureWindows.Select(w=>(Window:w,Image:CaptureScreen(((MainWindowViewModel)w.DataContext).MonitorInfo.PhysicalScreenRect))).ToArray();
                foreach(var snapshot in snapshots)snapshot.Window.RefreshCaptureBackground(snapshot.Image);
            }
            finally
            {
                if(resume)ResumeCapture();
                foreach(var window in utilities)if(window.IsLoaded)window.Show();
                _refreshingBackgrounds=false;
            }
        }
        private static readonly List<MainWindow> SuspendedWindows = new();
        internal static (MonitorInfo Monitor, BitmapSource Image)[] GetCaptureSources() => CaptureWindows
            .Select(window => (MainWindowViewModel)window.DataContext)
            .Select(vm => (vm.MonitorInfo, vm.Background)).ToArray();

        public static bool SuspendCapture()
        {
            if (!_capturing || _captureSuspended) return false;
            _captureSuspended = true;
            SuspendedWindows.Clear();
            foreach (var window in CaptureWindows.Where(w => w.IsVisible))
            {
                SuspendedWindows.Add(window);
                window.Hide();
            }
            return true;
        }

        public static void ResumeCapture()
        {
            if (App.IsExiting) return;
            if (!_captureSuspended) return;
            _captureSuspended = false;
            foreach (var window in SuspendedWindows.ToArray())
                if (CaptureWindows.Contains(window) && window.IsLoaded) window.Show();
            SuspendedWindows.Clear();
        }

        public static void StartScreenshot() => _ = StartScreenshotCoreAsync(null);
        public static void StartScreenshot(ReadOnlyRect region) => _ = StartScreenshotCoreAsync(region);

        private static async Task StartScreenshotCoreAsync(ReadOnlyRect? initialRegion)
        {
            if (App.IsExiting) return;
            if (GifRecorderWindow.Current != null) { GifRecorderWindow.Current.Activate(); return; }
            if (_capturing) return;
            var generation = Interlocked.Increment(ref _captureGeneration);
            MemoryProbe.Record("capture-start", CaptureWindows.Count);
            _capturing = true;
            try
            {
                try { _escapeListener = new CaptureEscapeListener(EndCapture); }
                catch { _escapeListener = null; }
                _cursorSnapshot?.Dispose(); _cursorSnapshot=CursorSnapshot.Capture();
                if(DesktopIcons.TryGetHidden(out var iconsHidden))CaptureAppearance.Current.DesktopIconsHidden=iconsHidden;
                var monitorInfos = App.MemoryProbeEnabled && App.ProbePrimaryMonitorOnly
                    ? MonitorHelper.GetMonitorInfos().Where(m => m.IsPrimaryScreen).ToArray()
                    : MonitorHelper.GetMonitorInfos().ToArray();
                if (monitorInfos.Length == 0) throw new InvalidOperationException("找不到可擷取的螢幕。");
                var activeMonitorHandles = monitorInfos.Select(m => m.Handle).ToHashSet();
                foreach (var staleHandle in ReusableCaptureWindows.Keys.Where(handle => !activeMonitorHandles.Contains(handle)).ToArray())
                {
                    var staleWindow = ReusableCaptureWindows[staleHandle];
                    ReusableCaptureWindows.Remove(staleHandle);
                    staleWindow.Close();
                    staleWindow.ReleaseCaptureImages();
                }

                var detector = new RectDetector();
                ActiveDetectors.Add(detector);
                var fullRect = monitorInfos.Select(item => item.PhysicalScreenRect).Aggregate((acc, item) => acc.Union(item));
                // Build the fast Win32 fallback before any overlay is shown.
                // The first mouse move must be able to detect a window even
                // while the optional UI Automation scan is still starting.
                detector.PrepareWindowSnapshot(fullRect);
                var floating = FloatingToolboxWindow.Current;
                var restoreFloating = floating?.IsVisible == true;
                if (restoreFloating) floating!.Hide();

                Dictionary<IntPtr, BitmapSource> backgrounds;
                try
                {
                    // GDI capture and WIC bitmap creation are independent of WPF controls.
                    // Run them off the dispatcher so the hotkey can return to the message pump.
                    backgrounds = await Task.Run(() =>
                    {
                        DwmFlush();
                        return monitorInfos.ToDictionary(monitor => monitor.Handle,
                            monitor => CaptureScreen(monitor.PhysicalScreenRect));
                    });
                }
                finally { if (restoreFloating && floating!.IsLoaded) floating.Show(); }

                if (generation != Volatile.Read(ref _captureGeneration) || !_capturing) return;
                MemoryProbe.Record("backgrounds-captured", CaptureWindows.Count, monitorInfos.Sum(m => (long)m.PhysicalScreenRect.Width * m.PhysicalScreenRect.Height * 4));
                var mouseEventSource = CreateMouseEventSource();
                foreach (var monitorInfo in monitorInfos)
                {
                    var vm = new MainWindowViewModel(mouseEventSource, backgrounds[monitorInfo.Handle], monitorInfo, detector);
                    MainWindow window;
                    if (ReusableCaptureWindows.Remove(monitorInfo.Handle, out var reusable))
                    {
                        window = reusable;
                        window.BeginCapture(vm);
                    }
                    else
                    {
                        window = new MainWindow { DataContext = vm };
                        window.Loaded += WindowOnLoaded;
                    }
                    SetWindowRect(window, monitorInfo.PhysicalScreenRect);
                    window.Show();
                    CaptureWindows.Add(window);
                    vm.State.ResetToFullScreenSelection();
                    vm.Initialize();
                    if (initialRegion is ReadOnlyRect selected) vm.State.SelectRegion(selected);
                    MemoryProbe.Record("capture-overlay-ready", CaptureWindows.Count);
                    // Let WPF paint the first monitor before constructing another overlay.
                    await Task.Yield();
                    if (generation != Volatile.Read(ref _captureGeneration) || !_capturing) return;
                }

                if (restoreFloating) floating!.Activate();
                if (ClockWindow.Current?.IsVisible == true) ClockWindow.Current.Activate();
                MemoryProbe.Record("capture-windows-shown", CaptureWindows.Count,
                    gdiObjects: GetGuiResourceCount(0), userObjects: GetGuiResourceCount(1));

                // Start optional UI Automation only after selection is on screen.
                // Do this from a pool thread instead of Dispatcher.Background: the
                // mouse hook can continuously fill the dispatcher queue while the
                // user moves the cursor, which otherwise prevented object detection.
                _ = Task.Run(() =>
                {
                    if (generation == Volatile.Read(ref _captureGeneration) && _capturing)
                        detector.BeginSnapshot(fullRect);
                });
            }
            catch (Exception ex)
            {
                if (generation == Volatile.Read(ref _captureGeneration))
                {
                    EndCapture();
                    if (!App.IsExiting) MessageBox.Show("無法開始截圖：" + ex.Message, "截圖", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        public static void EndCapture()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Interlocked.Increment(ref _captureGeneration);
                _captureSubscription?.Dispose();
                _captureSubscription = null;
                _escapeListener?.Dispose();
                _escapeListener = null;
                foreach (var detector in ActiveDetectors) detector.Dispose();
                ActiveDetectors.Clear();
                foreach (var window in CaptureWindows.ToArray())
                {
                    var monitorHandle = (window.DataContext as MainWindowViewModel)?.MonitorInfo.Handle ?? IntPtr.Zero;
                    if (window.CanReuseCaptureWindow && monitorHandle != IntPtr.Zero)
                    {
                        window.ReleaseCaptureImages(reusable: true);
                        window.Hide();
                        ReusableCaptureWindows[monitorHandle] = window;
                    }
                    else
                    {
                        window.Close();
                        window.ReleaseCaptureImages();
                    }
                }
                CaptureWindows.Clear();
                // Each MainWindowViewModel subscribes to the shared mouse stream.
                // These subscriptions used to survive until application exit,
                // retaining every closed capture window and its bitmap state.
                while (SharedProperties.Disposables.Count > 0)
                    SharedProperties.Disposables.Pop().Dispose();
                SuspendedWindows.Clear();
                _captureSuspended = false;
                _capturing = false;
                _cursorSnapshot?.Dispose();_cursorSnapshot=null;
                MemoryProbe.Record("capture-ended", CaptureWindows.Count, gdiObjects: GetGuiResourceCount(0), userObjects: GetGuiResourceCount(1));
                Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (App.MemoryProbeEnabled)
                    {
                        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                        GC.WaitForPendingFinalizers();
                        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                        MemoryProbe.Record("capture-after-full-gc", CaptureWindows.Count, gdiObjects: GetGuiResourceCount(0), userObjects: GetGuiResourceCount(1));
                    }
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                ExplorerCaptureFolder=null;
                var ended=_captureEnded;_captureEnded=null;if(!App.IsExiting)ended?.Invoke();
            });
        }

        private static int GetGuiResourceCount(int flags)
        {
            using var process = Process.GetCurrentProcess();
            return GetGuiResources(process.Handle, flags);
        }

        internal static void CloseReusableCaptureWindows()
        {
            foreach (var window in ReusableCaptureWindows.Values.ToArray())
            {
                window.Close();
                window.ReleaseCaptureImages();
            }
            ReusableCaptureWindows.Clear();
        }

        public static void BeginEditing(MainWindow activeWindow)
        {
            foreach (var window in CaptureWindows)
            {
                if (window != activeWindow) window.Hide();
            }
        }

        public static void SaveBitmap(BitmapSource bitmap, string fileName)
        {
            BitmapEncoder encoder = Path.GetExtension(fileName).Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                ? new JpegBitmapEncoder { QualityLevel = 95 }
                : new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(fileName);
            encoder.Save(stream);
        }

        private static IObservable<(MouseMessage message, int x, int y)> CreateMouseEventSource()
        {
            var hotSource = Observable.Create<(MouseMessage message, int x, int y)>(o =>
                    Win32Helper.SubscribeMouseHook((message, info) =>
                    {
                        var p = Win32Helper.GetPhysicalMousePosition();
                        o.OnNext((message, p.X, p.Y));
                    }))
                .ObserveOn(new SynchronizationContextScheduler(
                    new System.Windows.Threading.DispatcherSynchronizationContext(Application.Current.Dispatcher), false))
                .Where(input => !_captureSuspended && !CaptureWindows.Any(window => window.OwnsEditorInput(input.Item2, input.Item3)))
                .Publish();

            var disposable = hotSource.Connect();
            _captureSubscription = disposable;

            return hotSource;
        }

        // For DEBUG
        private static void WindowOnLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window &&
                window.DataContext is MainWindowViewModel vm)
            {
                var source = PresentationSource.FromVisual(window);
                if (source?.CompositionTarget != null)
                {
                    var dpiX = 96.0 * source.CompositionTarget.TransformToDevice.M11;
                    var dpiY = 96.0 * source.CompositionTarget.TransformToDevice.M22;
                    vm.DpiString = $"{dpiX}, {dpiY}";

                    //(vm.ScaleX, vm.ScaleY) = MonitorHelper.GetScaleFactorFromWindow(new WindowInteropHelper(window).EnsureHandle());
                }
            }
        }

        private static void SetWindowRect(Window window, ReadOnlyRect rect)
        {
            SetWindowPos(
                window.GetHandle(),
                (IntPtr)HWND_TOPMOST,
                rect.X,
                rect.Y,
                rect.Width,
                rect.Height,
                SWP_NOZORDER);
        }

        public static BitmapSource CaptureScreen(ReadOnlyRect rect)
        {
            var hdcSrc = GetAllMonitorsDC();

            var width = rect.Width;
            var height = rect.Height;
            var hdcDest = CreateCompatibleDC(hdcSrc);
            var hBitmap = CreateCompatibleBitmap(hdcSrc, width, height);
            var previous = SelectObject(hdcDest, hBitmap);
            try
            {
                if (!BitBlt(hdcDest, 0, 0, width, height, hdcSrc, rect.X, rect.Y,
                    TernaryRasterOperations.SRCCOPY | TernaryRasterOperations.CAPTUREBLT))
                    throw new InvalidOperationException("無法擷取螢幕內容。");

                // Avoid the old Image -> PNG stream -> BitmapImage round-trip.
                // It was both CPU-heavy and temporarily duplicated the full screen bitmap.
                var source = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap, IntPtr.Zero, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                if (previous != IntPtr.Zero) SelectObject(hdcDest, previous);
                DeleteObject(hBitmap);
                DeleteDC(hdcDest);
                DeleteDC(hdcSrc);
            }
        }

        public static BitmapSource ToBitmapSource(this Image image)
        {
            using var memoryStream = new MemoryStream();
            image.Save(memoryStream, ImageFormat.Png);
            memoryStream.Seek(0, SeekOrigin.Begin);

            var bitmapImage = new BitmapImage();
            bitmapImage.BeginInit();
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = memoryStream;
            bitmapImage.EndInit();
            bitmapImage.Freeze();

            return bitmapImage;
        }

        public static IntPtr GetAllMonitorsDC()
        {
            return CreateDC("DISPLAY", null, null, IntPtr.Zero);
        }
    }
}
