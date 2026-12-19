using System.Configuration;

namespace HandyScreenshot.Properties
{
 internal sealed partial class Settings
 {
  [UserScopedSetting,DefaultSettingValue("")]
  public string CaptureToolbarLayoutJson { get => (string)this[nameof(CaptureToolbarLayoutJson)];set => this[nameof(CaptureToolbarLayoutJson)]=value; }
 }
}
