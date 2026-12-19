using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
    public partial class RecordingFrameWindow : Window
    {
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr destination, IntPtr source1, IntPtr source2, int mode);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr region);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        private int _borderX, _borderY, _physicalWidth, _physicalHeight;
        private ReadOnlyRect _region;
        private ReadOnlyRect _dragRegion;
        private ReadOnlyRect _desktopBounds;
        private Point _dragStart;
        private bool _editable = true;
        private string _lastHint = "";
        public event Action<ReadOnlyRect>? RegionChanged;
        public ReadOnlyRect PhysicalBounds => new ReadOnlyRect(_region.X - _borderX, _region.Y - _borderY,
            _physicalWidth, _physicalHeight);

        public void MoveTo(int x, int y)
        {
            SetRegion(new ReadOnlyRect(x, y, _region.Width, _region.Height));
            RegionChanged?.Invoke(_region);
        }

        public RecordingFrameWindow(ReadOnlyRect region)
        {
            InitializeComponent();
            RecordingWindowHelper.Configure(this, true);
            SetEditable(true);
            SetRegion(region);
            Loaded += (_, _) => ApplyWindowRegion();
        }

        public void SetEditable(bool editable)
        {
            _editable = editable;
            ResizeHandles.Visibility = editable ? Visibility.Visible : Visibility.Collapsed;
            RecordingWindowHelper.SetClickThrough(this, !editable);
            if (_region.Width > 0) SetRegion(_region);
        }

        private void SetRegion(ReadOnlyRect region)
        {
            _region = region;
            var monitor = MonitorHelper.GetMonitorInfos().FirstOrDefault(m => m.PhysicalScreenRect.Contains(region.X + region.Width / 2, region.Y + region.Height / 2));
            var scaleX = monitor?.ScaleX ?? 1;
            var scaleY = monitor?.ScaleY ?? 1;
            var padding = _editable ? 8 : 2;
            _borderX = (int)Math.Ceiling(padding / scaleX);
            _borderY = (int)Math.Ceiling(padding / scaleY);
            _physicalWidth = region.Width + _borderX * 2;
            _physicalHeight = region.Height + _borderY * 2;
            Width = _physicalWidth * scaleX;
            Height = _physicalHeight * scaleY;
            // The blue frame's inner edge is the exact capture rectangle. Resize
            // targets sit outside it and never consume pixels from the recording.
            FrameBorder.Margin = new Thickness(Math.Max(0, _borderX * scaleX - 2),
                Math.Max(0, _borderY * scaleY - 2), Math.Max(0, _borderX * scaleX - 2),
                Math.Max(0, _borderY * scaleY - 2));
            SetWindowPos(this.GetHandle(), IntPtr.Zero, region.X - _borderX, region.Y - _borderY,
                _physicalWidth, _physicalHeight, SWP_NOZORDER | SWP_NOACTIVATE);
            ApplyWindowRegion();
        }

        private void Resize_Started(object sender, DragStartedEventArgs e)
        {
            if (!_editable) return;
            var mouse = Win32Helper.GetPhysicalMousePosition();
            _dragStart = new Point(mouse.X, mouse.Y);
            _dragRegion = _region;
            var screens = MonitorHelper.GetMonitorInfos().Select(m => m.PhysicalScreenRect).ToArray();
            var left = screens.Min(r => r.X);
            var top = screens.Min(r => r.Y);
            _desktopBounds = new ReadOnlyRect(left, top, screens.Max(r => r.X + r.Width) - left,
                screens.Max(r => r.Y + r.Height) - top);
        }

        private void Resize_Delta(object sender, DragDeltaEventArgs e)
        {
            if (!_editable || sender is not Thumb thumb || !Enum.TryParse(thumb.Tag as string, out RecordingEdges edges)) return;
            var mouse = Win32Helper.GetPhysicalMousePosition();
            var region = RecordingRegionHelper.Resize(_dragRegion, mouse.X - (int)_dragStart.X,
                mouse.Y - (int)_dragStart.Y, edges, _desktopBounds);
            if (region.Equals(_region)) return;
            SetRegion(region);
            RegionChanged?.Invoke(region);
        }

        public void UpdateState(bool recording, bool paused, string hint)
        {
            FrameBorder.BorderBrush = paused ? Brushes.Gold : recording ? Brushes.OrangeRed : new SolidColorBrush(Color.FromRgb(45, 140, 255));
            HintText.Text = hint;
            HintBadge.Visibility = string.IsNullOrEmpty(hint) ? Visibility.Collapsed : Visibility.Visible;
            if (_lastHint != hint) { _lastHint = hint; ApplyWindowRegion(); }
        }

        private void ApplyWindowRegion()
        {
            // A native hollow region keeps the desktop interactive without a WPF
            // layered window, which cannot be excluded reliably from screen capture.
            UpdateLayout();
            var outer = CreateRectRgn(0, 0, _physicalWidth, _physicalHeight);
            var inner = CreateRectRgn(_borderX, _borderY, _physicalWidth - _borderX, _physicalHeight - _borderY);
            try
            {
                CombineRgn(outer, outer, inner, 4); // RGN_DIFF
                if (HintBadge.Visibility == Visibility.Visible && HintBadge.ActualWidth > 0)
                {
                    var point = HintBadge.TranslatePoint(new Point(), this);
                    var transform = PresentationSource.FromVisual(this)!.CompositionTarget.TransformToDevice;
                    var topLeft = transform.Transform(point);
                    var bottomRight = transform.Transform(new Point(point.X + HintBadge.ActualWidth, point.Y + HintBadge.ActualHeight));
                    var badge = CreateRectRgn((int)Math.Floor(topLeft.X), (int)Math.Floor(topLeft.Y), (int)Math.Ceiling(bottomRight.X), (int)Math.Ceiling(bottomRight.Y));
                    try { CombineRgn(outer, outer, badge, 2); } // RGN_OR
                    finally { DeleteObject(badge); }
                }
                if (SetWindowRgn(this.GetHandle(), outer, true) != 0) outer = IntPtr.Zero;
            }
            finally { DeleteObject(inner); if (outer != IntPtr.Zero) DeleteObject(outer); }
        }
    }
}
