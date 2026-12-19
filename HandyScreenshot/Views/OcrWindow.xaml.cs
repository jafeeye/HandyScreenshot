using System;
using System.Windows;
using System.Windows.Media.Imaging;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Views
{
    public partial class OcrWindow : Window
    {
        private readonly BitmapSource _bitmap;
        private bool _started;
        private bool _closed;

        public OcrWindow(BitmapSource bitmap)
        {
            InitializeComponent();
            _bitmap = bitmap;
            Closed += (_, _) => _closed = true;
            ResultText.TextChanged += (_, _) => CopyButton.IsEnabled = !string.IsNullOrWhiteSpace(ResultText.Text);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_started) return;
            _started = true;
            try
            {
                var text = await OcrHelper.RecognizeAsync(_bitmap);
                if (_closed) return;
                ResultText.IsReadOnly = false;
                ResultText.Text = text;
                StatusText.Text = string.IsNullOrWhiteSpace(text)
                    ? "未辨識到文字，請重新截取較清晰的文字範圍。"
                    : "辨識完成，可編輯結果後複製。";
            }
            catch (Exception ex)
            {
                if (!_closed) StatusText.Text = "文字辨識失敗：" + ex.Message;
            }
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(ResultText.Text);
                StatusText.Text = "已複製到剪貼簿。";
            }
            catch (Exception)
            {
                StatusText.Text = "暫時無法存取剪貼簿，請再試一次。";
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
