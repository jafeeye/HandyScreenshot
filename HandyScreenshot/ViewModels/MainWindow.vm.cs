using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Common;
using HandyScreenshot.Detection;
using HandyScreenshot.Helpers;
using HandyScreenshot.Mvvm;

namespace HandyScreenshot.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        private static readonly byte[] SampleBytes = new byte[4];

        private readonly RectDetector _detector;
        private string _dpiString = string.Empty;

        public string DpiString
        {
            get => _dpiString;
            set => SetProperty(ref _dpiString, value);
        }

        public Func<int, int, Color> ColorGetter { get; }

        private BitmapSource _background = null!;
        private BitmapSource _rawBackground = null!;
        public BitmapSource Background => _background;
        internal void RefreshBackground(BitmapSource? raw = null)
        {
            if(raw!=null)_rawBackground=raw;
            _background=ScreenshotHelper.ApplyCursor(_rawBackground,MonitorInfo.PhysicalScreenRect);
            OnPropertyChanged(nameof(Background));
        }

        public MonitorInfo MonitorInfo { get; }

        public ICommand CloseCommand { get; } = new RelayCommand(ScreenshotHelper.EndCapture);

        public ScreenshotState State { get; }

        public MainWindowViewModel(
            IObservable<(MouseMessage message, int x, int y)> mouseEventSource,
            BitmapSource background,
            MonitorInfo monitorInfo,
            RectDetector detector)
        {
            State = new ScreenshotState(DetectRectFromPhysicalPoint);
            MonitorInfo = monitorInfo;
            RefreshBackground(background);
            _detector = detector;

            var disposable = mouseEventSource
                .Subscribe(i => State.PushState(i.message, i.x, i.y));

            ColorGetter = GetColorByCoordinate;

            SharedProperties.Disposables.Push(disposable);
        }

        public void Initialize()
        {
            var initPoint = Win32Helper.GetPhysicalMousePosition();
            State.PushState(MouseMessage.MouseMove, initPoint.X, initPoint.Y);
        }

        private Color GetColorByCoordinate(int x, int y)
        {
            if (x < 0 || x >= Background.PixelWidth ||
                y < 0 || y >= Background.PixelHeight) return Colors.Transparent;

            Background.CopyPixels(new Int32Rect(x, y, 1, 1), SampleBytes, 4, 0);

            return Color.FromArgb(SampleBytes[3], SampleBytes[2], SampleBytes[1], SampleBytes[0]);
        }

        private ReadOnlyRect DetectRectFromPhysicalPoint(int physicalX, int physicalY)
        {
            // All monitor overlays receive the shared mouse stream. Only the
            // overlay whose physical monitor contains the cursor may update its
            // selection; otherwise a window from a neighboring monitor can win.
            if (!MonitorInfo.PhysicalScreenRect.Contains(physicalX, physicalY))
                return ReadOnlyRect.Zero;
            var rect = _detector.GetByPhysicalPoint(physicalX, physicalY);
            var centerX = rect.IsEmpty ? int.MinValue : rect.X + rect.Width / 2;
            var centerY = rect.IsEmpty ? int.MinValue : rect.Y + rect.Height / 2;
            return !rect.IsEmpty && rect.Width > 2 && rect.Height > 2 &&
                MonitorInfo.PhysicalScreenRect.Contains(centerX, centerY) &&
                MonitorInfo.PhysicalScreenRect.IntersectsWith(rect)
                ? rect
                : ReadOnlyRect.Zero;
        }
    }
}
