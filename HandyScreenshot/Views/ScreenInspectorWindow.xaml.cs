using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
    public partial class ScreenInspectorWindow : Window
    {
        private readonly ScreenInspectorSession _session;
        private readonly MonitorInfo _monitor;
        private readonly ScreenSampling _sampling;
        private int _zoom = 8;
        private int _lastX, _lastY;
        private bool _hasSample;

        internal ScreenInspectorWindow(ScreenInspectorSession session, MonitorInfo monitor, BitmapSource image)
        {
            InitializeComponent();
            _session = session; _monitor = monitor; _sampling = new ScreenSampling(image);
            ScreenImage.Source = image;
            TitleText.Text = Title = session.IsColorPicker ? "螢幕取色器" : "放大鏡";
            CopyControls.Visibility = session.IsColorPicker ? Visibility.Visible : Visibility.Collapsed;
            Width = monitor.PhysicalScreenRect.Width * monitor.ScaleX;
            Height = monitor.PhysicalScreenRect.Height * monitor.ScaleY;
            var rect = monitor.PhysicalScreenRect;
            SetWindowPos(this.GetHandle(), IntPtr.Zero, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE);
            Loaded += (_, _) => UpdateFromMouse();
            MouseLeave += (_, _) => { if (!_session.IsFrozen) LoupePanel.Visibility = Visibility.Collapsed; };
            RefreshHint();
        }

        public void RefreshHint() => HintText.Text = _session.IsColorPicker
            ? $"{_zoom}× · 滾輪調整倍率；Enter 加入色盤並複製 HEX，左鍵複製後返回。"
            : $"{_zoom}× · 滾輪調整倍率；左鍵{(_session.IsFrozen ? "繼續" : "暫停")}，右鍵或 Esc 返回。";

        internal void RefreshPalette()
        {
            if (!_session.IsColorPicker) return;
            PalettePanel.Children.Clear();
            foreach (var color in _session.PaletteColors)
            {
                var button = new Button
                {
                    Tag = color,
                    Padding = new Thickness(3),
                    Margin = new Thickness(2),
                    Background = new SolidColorBrush(Color.FromRgb(48, 49, 53)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(88, 90, 96)),
                    ToolTip = $"{ScreenSampling.Hex(color)} · 點擊複製"
                };
                var content = new StackPanel();
                content.Children.Add(new Border { Width = 34, Height = 18, Background = new SolidColorBrush(color), BorderBrush = Brushes.White, BorderThickness = new Thickness(1) });
                content.Children.Add(new TextBlock { Text = ScreenSampling.Hex(color), FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
                button.Content = content;
                button.Click += PaletteColor_Click;
                PalettePanel.Children.Add(button);
            }
            PaletteSection.Visibility = _session.PaletteColors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateFromMouse()
        {
            var point = Win32Helper.GetPhysicalMousePosition();
            UpdateAtPixel(point.X, point.Y);
        }

        internal void UpdateAtPixel(int physicalX, int physicalY)
        {
            var rect = _monitor.PhysicalScreenRect;
            if (physicalX < rect.X || physicalY < rect.Y || physicalX >= rect.X + rect.Width || physicalY >= rect.Y + rect.Height) return;
            _lastX = physicalX; _lastY = physicalY; _hasSample = true;
            var dpi = VisualTreeHelper.GetDpi(this);
            var columns = Math.Max(3, (int)(200 * dpi.DpiScaleX / _zoom) | 1);
            var rows = Math.Max(3, (int)(136 * dpi.DpiScaleY / _zoom) | 1);
            var sample = _sampling.Sample(physicalX - rect.X, physicalY - rect.Y, columns, rows);
            _session.SelectedColor = sample.Color;
            ZoomImage.Source = sample.Preview;
            PreviewFrame.Width = columns * _zoom / dpi.DpiScaleX;
            PreviewFrame.Height = rows * _zoom / dpi.DpiScaleY;
            PixelMarker.Width = _zoom / dpi.DpiScaleX;
            PixelMarker.Height = _zoom / dpi.DpiScaleY;
            PixelMarker.BorderThickness = new Thickness(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY, 1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY);
            ColorSwatch.Background = new SolidColorBrush(sample.Color);
            HexText.Text = ScreenSampling.Hex(sample.Color);
            RgbText.Text = ScreenSampling.Rgb(sample.Color);
            CoordinateText.Text = $"X: {physicalX}   Y: {physicalY}";
            LoupePanel.Visibility = Visibility.Visible;
            LoupePanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var position = PointFromScreen(new Point(physicalX, physicalY));
            var x = position.X + 24;
            var y = position.Y + 24;
            if (x + LoupePanel.DesiredSize.Width > ActualWidth) x = position.X - LoupePanel.DesiredSize.Width - 24;
            if (y + LoupePanel.DesiredSize.Height > ActualHeight) y = position.Y - LoupePanel.DesiredSize.Height - 24;
            Canvas.SetLeft(LoupePanel, Math.Max(0, Math.Min(x, ActualWidth - LoupePanel.DesiredSize.Width)));
            Canvas.SetTop(LoupePanel, Math.Max(0, Math.Min(y, ActualHeight - LoupePanel.DesiredSize.Height)));
            RefreshHint();
        }

        private void Inspector_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_session.IsFrozen && !LoupePanel.IsMouseOver) UpdateFromMouse();
        }
        private void Inspector_Wheel(object sender, MouseWheelEventArgs e)
        {
            _zoom = Math.Clamp(_zoom + (e.Delta > 0 ? 2 : -2), 2, 24);
            if (_hasSample) UpdateAtPixel(_lastX, _lastY);
            e.Handled = true;
        }
        private void Inspector_LeftClick(object sender, MouseButtonEventArgs e)
        {
            if (LoupePanel.IsMouseOver) return;
            if (_session.IsColorPicker) PickColor(false);
            else _session.ToggleFrozen();
            e.Handled = true;
        }
        private void PickColor(bool rgb)
        {
            try { _session.PickColor(rgb); }
            catch (Exception) { HintText.Text = "暫時無法複製色碼，請再試一次。"; }
        }
        private void Inspector_RightClick(object sender, MouseButtonEventArgs e) { _session.Close(); e.Handled = true; }
        private void Inspector_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { _session.Close(); e.Handled = true; }
            else if (e.Key == Key.Enter && _session.IsColorPicker) { AddToPalette(); e.Handled = true; }
            else if (e.Key == Key.Space && !_session.IsColorPicker) { _session.ToggleFrozen(); e.Handled = true; }
        }
        private void CopyHex_Click(object sender, RoutedEventArgs e) => PickColor(false);
        private void CopyRgb_Click(object sender, RoutedEventArgs e) => PickColor(true);
        private void AddToPalette_Click(object sender, RoutedEventArgs e) => AddToPalette();
        private void AddToPalette()
        {
            if (_session.SelectedColor is not Color color) return;
            _session.AddSelectedColorToPalette();
            try
            {
                System.Windows.Clipboard.SetText(ScreenSampling.Hex(color));
                HintText.Text = $"已加入色盤並複製 {ScreenSampling.Hex(color)}；繼續取色，按 Esc 返回。";
            }
            catch { HintText.Text = "顏色已加入色盤，但目前無法寫入剪貼簿。"; }
        }
        private void PaletteColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: Color color }) return;
            try { System.Windows.Clipboard.SetText(ScreenSampling.Hex(color)); }
            catch { HintText.Text = "暫時無法複製色碼，請再試一次。"; }
        }
        private void Close_Click(object sender, RoutedEventArgs e) => _session.Close();
    }
}
