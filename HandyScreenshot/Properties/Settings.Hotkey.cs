using System.Configuration;

namespace HandyScreenshot.Properties
{
    internal sealed partial class Settings
    {
        [UserScopedSetting]
        [DefaultSettingValue("")]
        public string ToolboxHotkey
        {
            get => (string)this[nameof(ToolboxHotkey)];
            set => this[nameof(ToolboxHotkey)] = value;
        }
        [UserScopedSetting]
        [DefaultSettingValue("Ctrl+Shift+A")]
        public string ScreenshotHotkey
        {
            get => (string)this[nameof(ScreenshotHotkey)];
            set => this[nameof(ScreenshotHotkey)] = value;
        }
        [UserScopedSetting]
        [DefaultSettingValue("Ctrl+Shift+N")]
        public string TextCaptureHotkey
        {
            get => (string)this[nameof(TextCaptureHotkey)];
            set => this[nameof(TextCaptureHotkey)] = value;
        }
    }
}
