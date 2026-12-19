using System.Configuration;

namespace HandyScreenshot.Properties
{
 internal sealed partial class Settings
 {
  [UserScopedSetting,DefaultSettingValue("False")]
  public bool TimestampWatermarkEnabled
  {
   get => (bool)this[nameof(TimestampWatermarkEnabled)];
   set => this[nameof(TimestampWatermarkEnabled)] = value;
  }
 }
}
