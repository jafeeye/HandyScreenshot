using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.IO;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using Microsoft.Win32;
using Explorer.Services;
using System.Windows.Interop;

namespace HandyScreenshot.Views
{
    public partial class SettingsWindow : Window
    {
        public HotkeyBinding SelectedBinding { get; private set; }
        public HotkeyBinding? SelectedToolboxBinding { get; private set; }
        public HotkeyBinding SelectedTextCaptureBinding { get; private set; }
        public ImageCompressionOptions SelectedCompression { get; private set; } = ImageCompressionOptions.Load();
        public ExplorerStorageOptions SelectedStorage { get; private set; }
        public CaptureToolbarLayout SelectedToolbarLayout { get; private set; } = CaptureToolbarLayout.Load();
        private bool _initialized;

        public SettingsWindow(HotkeyBinding currentBinding, ExplorerStorageOptions? storage = null, HotkeyBinding? toolboxBinding = null, HotkeyBinding? textCaptureBinding = null)
        {
            InitializeComponent();
            InitializeToolbarEditor();
            SelectedBinding = currentBinding;
            ShortcutBox.Text = currentBinding.ToString();
            SelectedToolboxBinding = toolboxBinding;
            ToolboxShortcutBox.Text = toolboxBinding?.ToString() ?? "未設定";
            SelectedTextCaptureBinding = textCaptureBinding ?? new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Shift, Key.N);
            TextCaptureShortcutBox.Text = SelectedTextCaptureBinding.ToString();
            SelectedStorage = (storage ?? ExplorerIntegration.ReadStorageOptions()).Clone();
            RenderingModeBox.SelectedIndex = Properties.Settings.Default.SoftwareRendering ? 1 : 0;
            DefaultStorageText.Text = "預設路徑：" + SelectedStorage.DefaultSaveRoot;
            UseCustomStorageBox.IsChecked = SelectedStorage.IsCustomSavePath;
            StoragePathBox.Text = string.IsNullOrWhiteSpace(SelectedStorage.CustomSavePath) ? SelectedStorage.DefaultSaveRoot : SelectedStorage.CustomSavePath;
            StorageModeBox.SelectedIndex = SelectedStorage.IsSingleLayerSave ? 1 : 0;
            var options = SelectedCompression;
            FormatBox.SelectedIndex = options.Format == "jpg" ? 1 : 0;
            PngEngineBox.SelectedIndex = (int)options.PngEncoder; JpegEngineBox.SelectedIndex = (int)options.JpegEncoder;
            PngQualitySlider.Value = options.PngQuality; PngSpeedSlider.Value = options.PngSpeed; JpegQualitySlider.Value = options.JpegQuality;
            DitherBox.IsChecked = options.PngDither; OnlySmallerBox.IsChecked = options.PngOnlySmaller;
            ProgressiveBox.IsChecked = options.JpegProgressive; FullChromaBox.IsChecked = options.JpegFullChroma;
            PngPathBox.Text = options.PngquantPath; MozPathBox.Text = options.MozJpegPath; JpegliPathBox.Text = options.JpegliPath;
            _initialized = true;
            UpdateControls();
            PngStatus.Text = ToolStatus(PngPathBox.Text); MozStatus.Text = ToolStatus(MozPathBox.Text);
            JpegliStatus.Text = ToolStatus(JpegliPathBox.Text);
            UpdateStorageDestination();

        }

        private void ShortcutBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
                Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;

            if (!HotkeyBinding.IsValid(Keyboard.Modifiers, key))
            {
                Hint.Text = "可單按 F1–F12，或按 Ctrl／Alt／Shift／Win 加字母、數字或 F1–F12。";
                return;
            }

            var binding = new HotkeyBinding(Keyboard.Modifiers, key);
            if (ReferenceEquals(sender, ToolboxShortcutBox))
            {
                SelectedToolboxBinding = binding;
                ToolboxShortcutBox.Text = binding.ToString();
            }
            else if (ReferenceEquals(sender, TextCaptureShortcutBox))
            {
                SelectedTextCaptureBinding = binding;
                TextCaptureShortcutBox.Text = binding.ToString();
            }
            else
            {
                SelectedBinding = binding;
                ShortcutBox.Text = binding.ToString();
            }
            Hint.Text = "按「儲存」即可套用。";
        }

        private void ClearToolboxHotkey_Click(object sender, RoutedEventArgs e)
        {
            SelectedToolboxBinding = null; ToolboxShortcutBox.Text = "未設定";
        }
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (SelectedToolboxBinding.HasValue && (SelectedToolboxBinding.Value.Equals(SelectedBinding) || SelectedToolboxBinding.Value.Equals(SelectedTextCaptureBinding)))
                    throw new InvalidOperationException("工具箱列快速鍵不能與其他快速鍵相同。");
                if (SelectedTextCaptureBinding.Equals(SelectedBinding))
                    throw new InvalidOperationException("文字貼到便籤快速鍵不能與截圖快速鍵相同。");
                SelectedCompression = ReadCompression();
                SelectedCompression.ValidateTools();
                SelectedStorage = ReadStorage();
                SelectedStorage.GetSaveFolder(true);
                SelectedToolbarLayout=ReadToolbarLayout();
                SelectedSoftwareRendering = RenderingModeBox.SelectedIndex == 1;
                DialogResult = true;
            }
            catch (Exception ex) { SaveError.Text = ex.Message; }
        }

        public bool SelectedSoftwareRendering { get; private set; }

        private void PaperSettings_Loaded(object sender, RoutedEventArgs e) => DesktopNotes.AttachSettings(this, PaperSettingsHost);
        private void PaperSettings_Unloaded(object sender, RoutedEventArgs e) => PaperSettingsHost.Content = null;

        public void SelectSection(string? section)
        {
            if (section == "paper") SettingsTabs.SelectedItem = PaperTab;
            else if (section == "storage") SettingsTabs.SelectedItem = StorageTab;
            else if (section == "help") SettingsTabs.SelectedItem = HelpTab;
            else if (section == "hotkey") SettingsTabs.SelectedItem = HotkeyTab;
            else if (section == "toolbar") SettingsTabs.SelectedItem = ToolbarTab;
        }

        private ExplorerStorageOptions ReadStorage()
        {
            var options = SelectedStorage.Clone();
            options.IsCustomSavePath = UseCustomStorageBox.IsChecked == true;
            options.CustomSavePath = StoragePathBox.Text.Trim();
            options.IsSingleLayerSave = StorageModeBox.SelectedIndex == 1;
            return options;
        }

        private void Storage_Changed(object sender, RoutedEventArgs e) { if (_initialized) UpdateStorageDestination(); }
        private void UpdateStorageDestination()
        {
            try { StorageDestinationText.Text = "自動儲存位置：" + ReadStorage().GetSaveFolder(); }
            catch (Exception ex) { StorageDestinationText.Text = ex.Message; }
        }

        private void BrowseStorage_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "選擇 Explorer 與自動儲存共用的根資料夾",
                UseDescriptionForTitle = true, SelectedPath = StoragePathBox.Text };
            if (dialog.ShowDialog(new SettingsDialogOwner(new WindowInteropHelper(this).Handle)) != System.Windows.Forms.DialogResult.OK) return;
            StoragePathBox.Text = dialog.SelectedPath;
            UseCustomStorageBox.IsChecked = true;
        }

        private sealed class SettingsDialogOwner : System.Windows.Forms.IWin32Window
        {
            public SettingsDialogOwner(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; }
        }

        private ImageCompressionOptions ReadCompression() => new ImageCompressionOptions
        {
            Format = FormatBox.SelectedIndex == 1 ? "jpg" : "png",
            PngEncoder = (PngEncoderKind)Math.Max(0, PngEngineBox.SelectedIndex), JpegEncoder = (JpegEncoderKind)Math.Max(0, JpegEngineBox.SelectedIndex),
            PngQuality = (int)PngQualitySlider.Value, PngSpeed = (int)PngSpeedSlider.Value, JpegQuality = (int)JpegQualitySlider.Value,
            PngDither = DitherBox.IsChecked == true, PngOnlySmaller = OnlySmallerBox.IsChecked == true,
            JpegProgressive = ProgressiveBox.IsChecked == true, JpegFullChroma = FullChromaBox.IsChecked == true,
            PngquantPath = PngPathBox.Text.Trim(), MozJpegPath = MozPathBox.Text.Trim(), JpegliPath = JpegliPathBox.Text.Trim()
        };

        private void Compression_Changed(object sender, SelectionChangedEventArgs e) { if (_initialized) UpdateControls(); }
        private void UpdateControls()
        {
            PngOptionsPanel.IsEnabled = PngEngineBox.SelectedIndex == 1;
            MozOptionsPanel.IsEnabled = JpegEngineBox.SelectedIndex > 0;
            MozToolPanel.Visibility = JpegEngineBox.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            JpegliToolPanel.Visibility = JpegEngineBox.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        }
        private static string ToolStatus(string path)
        {
            try { return File.Exists(ImageCompressionOptions.ResolveToolPath(path)) ? "工具已就緒，可按「檢查工具」確認可用。" : "未找到工具，請按「瀏覽」選擇執行檔。"; }
            catch { return "工具路徑無效。"; }
        }
        private void BrowseTool_Click(object sender, RoutedEventArgs e)
        {
            var kind = (sender as FrameworkElement)?.Tag as string;
            var dialog = new OpenFileDialog { Filter = "執行檔|*.exe", FileName = kind == "moz" ? "cjpeg.exe" : kind == "jpegli" ? "cjpegli.exe" : "pngquant.exe" };
            if (dialog.ShowDialog(this) != true) return;
            if (kind == "jpegli") { JpegliPathBox.Text = dialog.FileName; JpegliStatus.Text = ToolStatus(dialog.FileName); }
            else if (kind == "moz") { MozPathBox.Text = dialog.FileName; MozStatus.Text = ToolStatus(dialog.FileName); }
            else { PngPathBox.Text = dialog.FileName; PngStatus.Text = ToolStatus(dialog.FileName); }
        }
        private async void ProbeTool_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;
            var kind = button.Tag as string;
            var status = kind == "jpegli" ? JpegliStatus : kind == "moz" ? MozStatus : PngStatus;
            button.IsEnabled = false;
            status.Text = "正在檢查…";
            try { status.Text = kind == "jpegli" ? await ImageSaveService.ProbeJpegliAsync(JpegliPathBox.Text.Trim()) : await ImageSaveService.ProbeToolAsync(kind == "moz" ? MozPathBox.Text.Trim() : PngPathBox.Text.Trim(), kind == "moz"); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { button.IsEnabled = true; }
        }
    }
}
