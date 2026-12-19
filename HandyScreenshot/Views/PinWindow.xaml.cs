using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
    public partial class PinWindow : Window
    {
        // UI-thread-only list preserves the order in which pictures were selected.
        private static readonly List<PinWindow> SelectedWindows = new List<PinWindow>();
        private readonly int _sourcePixelWidth;
        private readonly int _sourcePixelHeight;
        private BitmapSource? _originalImage;
        private bool _saving;
        private DispatcherOperation? _dpiResize;
        private Size _pendingPixelSize;

        public PinWindow(BitmapSource originalImage, double left, double top, double scaleX, double scaleY)
        {
            InitializeComponent();
            _sourcePixelWidth = Math.Max(1, originalImage.PixelWidth);
            _sourcePixelHeight = Math.Max(1, originalImage.PixelHeight);

            // Keep and display the original-resolution image. WPF's Image scales
            // it for presentation; the bitmap itself is never downsampled.
            _originalImage = originalImage;
            PinnedImage.Source = _originalImage;
            PinnedImage.Stretch = Stretch.Fill;
            SetPixelSize(_sourcePixelWidth, _sourcePixelHeight, new DpiScale(1 / scaleX, 1 / scaleY));
            Loaded += (_, e) => ResetSize();
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
            Closed += (_, e) =>
            {
                SelectedWindows.Remove(this);
                PinnedImage.Source = null;
                _originalImage = null;
            };

            // Capture coordinates are physical pixels; WPF Left/Top use scaled DIPs.
            // Position the hidden HWND before Show so the pin never flashes elsewhere.
            SetWindowPos(this.GetHandle(), IntPtr.Zero,
                (int)Math.Round(left), (int)Math.Round(top), 0, 0,
                SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        // Both the frame and the content are sized in physical pixels. A one-DIP
        // border at 125% DPI otherwise offsets the bitmap by a quarter pixel.
        private void SetPixelSize(double pixelWidth, double pixelHeight, DpiScale dpi)
        {
            // The blue outline is drawn over the image in the visual tree. Do not
            // reserve border pixels in layout: fractional DPI rounding can expose
            // a one-pixel background strip along the image edge.
            ImageFrame.BorderThickness = new Thickness(0);
            FrameOutline.BorderThickness = new Thickness(
                1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY,
                1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY);
            Width = Math.Max(1, Math.Round(pixelWidth)) / dpi.DpiScaleX;
            Height = Math.Max(1, Math.Round(pixelHeight)) / dpi.DpiScaleY;
        }

        private void ResetSize()
        {
            PinnedImage.Source = _originalImage;
            PinnedImage.Stretch = Stretch.Fill;
            SetPixelSize(_sourcePixelWidth, _sourcePixelHeight, VisualTreeHelper.GetDpi(this));
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            var pixels = _dpiResize?.Status == DispatcherOperationStatus.Pending
                ? _pendingPixelSize
                : new Size(Math.Max(1, Width * oldDpi.DpiScaleX),
                    Math.Max(1, Height * oldDpi.DpiScaleY));
            base.OnDpiChanged(oldDpi, newDpi);
            if (!IsLoaded) return; // Loaded initializes the size on the destination monitor.

            // Apply after WPF has processed the suggested DPI rectangle. Preserve
            // the physical image size, including any user zoom, across monitors.
            _dpiResize?.Abort();
            _pendingPixelSize = pixels;
            _dpiResize = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (IsLoaded) SetPixelSize(pixels.Width, pixels.Height, VisualTreeHelper.GetDpi(this));
            }));
        }
        private void Image_MouseLeftButtonDown(object s, MouseButtonEventArgs e) { if (e.ClickCount == 2) Close(); else DragMove(); }
        private void Image_MouseWheel(object s, MouseWheelEventArgs e)
        {
            var factor = e.Delta > 0 ? 1.1 : .9;
            var dpi = VisualTreeHelper.GetDpi(this);
            var width = Width * dpi.DpiScaleX;
            var height = Height * dpi.DpiScaleY;
            factor = Math.Max(factor, Math.Max(1 / width, 1 / height));
            SetPixelSize(width * factor, height * factor, dpi);
            e.Handled = true;
        }
        private async void Copy_Click(object s, RoutedEventArgs e)
        {
            if (_saving) return;
            _saving = true;
            try
            {
                if (_originalImage == null) throw new InvalidOperationException("釘圖影像已關閉。");
                await ClipboardService.CopyImageAsync(_originalImage);
            }
            catch (Exception ex) { MessageBox.Show(this, "圖片仍保留在釘圖視窗，請重試複製或另存圖片。\n" + ex.Message, "圖片複製失敗", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _saving = false; }
        }
        private async void Save_Click(object s, RoutedEventArgs e)
        {
            if (_saving) return;
            var dialog = ImageSaveService.CreateDialog();
            if (dialog.ShowDialog(this) != true) return;
            _saving = true; IsEnabled = false; Cursor = Cursors.Wait;
            try
            {
                if (_originalImage == null) throw new InvalidOperationException("釘圖影像已關閉。");
                await ImageSaveService.SaveAsync(_originalImage, dialog.FileName);
            }
            catch (Exception ex) { MessageBox.Show("儲存失敗：" + ex.Message, "圖片儲存", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _saving = false; IsEnabled = true; ClearValue(CursorProperty); }
        }
        private void Opacity_Click(object s, RoutedEventArgs e) { if (s is FrameworkElement m) Opacity = double.Parse((string)m.Tag, CultureInfo.InvariantCulture); }
        private void Topmost_Click(object s, RoutedEventArgs e) => Topmost = TopmostMenu.IsChecked;
        private void ResetSize_Click(object s, RoutedEventArgs e) => ResetSize();
        private void Close_Click(object s, RoutedEventArgs e) => Close();
        private void Selection_Changed(object s, RoutedEventArgs e)
        {
            if (SelectionCheckBox.IsChecked == true)
            {
                if (!SelectedWindows.Contains(this)) SelectedWindows.Add(this);
            }
            else SelectedWindows.Remove(this);
        }

        private void ArrangeHorizontal_Click(object s, RoutedEventArgs e) => ArrangeSelected(true);
        private void ArrangeHorizontalStretch_Click(object s, RoutedEventArgs e) => ArrangeSelected(true, true);
        private void ArrangeVertical_Click(object s, RoutedEventArgs e) => ArrangeSelected(false);
        private void ArrangeVerticalStretch_Click(object s, RoutedEventArgs e) => ArrangeSelected(false, true);

        private void ArrangeSelected(bool horizontal, bool stretchToFirst = false)
        {
            if (SelectionCheckBox.IsChecked != true || SelectedWindows.Count < 2) return;

            var windows = SelectedWindows.ToArray();
            var left = windows[0].Left;
            var top = windows[0].Top;
            var referenceWidth = windows[0].ActualWidth;
            var referenceHeight = windows[0].ActualHeight;
            const double gap = 8;
            foreach (var window in windows)
            {
                if (stretchToFirst && window != windows[0])
                {
                    window.Width = referenceWidth;
                    window.Height = referenceHeight;
                    window.PinnedImage.Stretch = Stretch.Fill;
                }
                window.Left = left;
                window.Top = top;
                if (horizontal) left += (stretchToFirst ? referenceWidth : window.ActualWidth) + gap;
                else top += (stretchToFirst ? referenceHeight : window.ActualHeight) + gap;
            }
        }

        private void ClearSelection_Click(object s, RoutedEventArgs e)
        {
            foreach (var window in SelectedWindows.ToArray())
                window.SelectionCheckBox.IsChecked = false;
        }

        private void OnMenuOpening(object s, System.Windows.Controls.ContextMenuEventArgs e)
        {
            TopmostMenu.IsChecked = Topmost;
            var canArrange = SelectionCheckBox.IsChecked == true && SelectedWindows.Count >= 2;
            ArrangeHorizontalMenu.IsEnabled = canArrange;
            ArrangeHorizontalStretchMenu.IsEnabled = canArrange;
            ArrangeVerticalMenu.IsEnabled = canArrange;
            ArrangeVerticalStretchMenu.IsEnabled = canArrange;
            ClearSelectionMenu.IsEnabled = SelectedWindows.Count > 0;
        }

    }
}
