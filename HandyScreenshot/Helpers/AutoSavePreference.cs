using System.ComponentModel;
using HandyScreenshot.Properties;

namespace HandyScreenshot.Helpers
{
    public sealed class AutoSavePreference : INotifyPropertyChanged
    {
        public static AutoSavePreference Current { get; } = new AutoSavePreference();
        private AutoSavePreference() { }
        public bool IsEnabled => Settings.Default.AutoSaveEnabled;
        public event PropertyChangedEventHandler? PropertyChanged;

        public void SetEnabled(bool enabled)
        {
            if (enabled == IsEnabled) return;
            var previous = IsEnabled;
            Settings.Default.AutoSaveEnabled = enabled;
            try { Settings.Default.Save(); }
            catch { Settings.Default.AutoSaveEnabled = previous; throw; }
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnabled)));
        }
    }
}
