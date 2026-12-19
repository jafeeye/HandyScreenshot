using System;
using System.Windows;
using System.Windows.Media.Imaging;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Views
{
    public partial class QrCodeWindow : Window
    {
        private readonly BitmapSource _image;
        private bool _started, _closed;
        public QrCodeWindow(BitmapSource image)
        {
            InitializeComponent();
            _image = image;
            Closed += (_, _) => _closed = true;
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_started) return;
            _started = true;
            try
            {
                var results = await QrCodeHelper.RecognizeAsync(_image);
                if (_closed) return;
                ResultText.Text = string.Join(Environment.NewLine + Environment.NewLine, results);
                CopyButton.IsEnabled = results.Length > 0;
                StatusText.Text = results.Length > 0 ? $"已辨識 {results.Length} 個 QR Code，可選取或複製內容。"
                    : "未找到 QR Code。請框選完整條碼，保留四周空白後再試一次。";
            }
            catch (Exception ex) { if (!_closed) StatusText.Text = "QR Code 辨識失敗：" + ex.Message; }
        }
        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            try { Clipboard.SetText(ResultText.Text); StatusText.Text = "已複製結果。"; }
            catch (Exception) { StatusText.Text = "暫時無法存取剪貼簿，請再試一次。"; }
        }
        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
