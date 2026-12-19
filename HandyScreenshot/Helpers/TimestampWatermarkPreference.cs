using HandyScreenshot.Properties;

namespace HandyScreenshot.Helpers
{
 public static class TimestampWatermarkPreference
 {
  public static bool IsEnabled => Settings.Default.TimestampWatermarkEnabled;
  public static void SetEnabled(bool enabled)
  {
   if(enabled==IsEnabled)return;
   var previous=IsEnabled;Settings.Default.TimestampWatermarkEnabled=enabled;
   try { Settings.Default.Save(); }
   catch { Settings.Default.TimestampWatermarkEnabled=previous;throw; }
  }
 }
}
