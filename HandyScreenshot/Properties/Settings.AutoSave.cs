using System.Configuration;

namespace HandyScreenshot.Properties
{
    internal sealed partial class Settings
    {
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool AutoSaveEnabled
        {
            get => (bool)this[nameof(AutoSaveEnabled)];
            set => this[nameof(AutoSaveEnabled)] = value;
        }
    }
}
