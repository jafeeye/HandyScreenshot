using HandyScreenshot.Mvvm;

namespace HandyScreenshot.Helpers
{
 public sealed class CaptureAppearance : BindableBase
 {
  public static CaptureAppearance Current { get; } = new();
  private bool _showCursor, _desktopIconsHidden;
  public bool ShowCursor { get => _showCursor; internal set => SetProperty(ref _showCursor,value); }
  public bool DesktopIconsHidden { get => _desktopIconsHidden; internal set => SetProperty(ref _desktopIconsHidden,value); }
 }
}
