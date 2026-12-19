using System.Configuration;

namespace HandyScreenshot.Properties
{
    internal sealed partial class Settings
    {
        [UserScopedSetting, DefaultSettingValue("png")]
        public string ImageFormat { get => (string)this[nameof(ImageFormat)]; set => this[nameof(ImageFormat)] = value; }
        [UserScopedSetting, DefaultSettingValue("Lossless")]
        public string PngEncoder { get => (string)this[nameof(PngEncoder)]; set => this[nameof(PngEncoder)] = value; }
        [UserScopedSetting, DefaultSettingValue("Standard")]
        public string JpegEncoder { get => (string)this[nameof(JpegEncoder)]; set => this[nameof(JpegEncoder)] = value; }
        [UserScopedSetting, DefaultSettingValue("95")]
        public int JpegQuality { get => (int)this[nameof(JpegQuality)]; set => this[nameof(JpegQuality)] = value; }
        [UserScopedSetting, DefaultSettingValue("80")]
        public int PngQuality { get => (int)this[nameof(PngQuality)]; set => this[nameof(PngQuality)] = value; }
        [UserScopedSetting, DefaultSettingValue("3")]
        public int PngSpeed { get => (int)this[nameof(PngSpeed)]; set => this[nameof(PngSpeed)] = value; }
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool PngDither { get => (bool)this[nameof(PngDither)]; set => this[nameof(PngDither)] = value; }
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool PngOnlySmaller { get => (bool)this[nameof(PngOnlySmaller)]; set => this[nameof(PngOnlySmaller)] = value; }
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool JpegProgressive { get => (bool)this[nameof(JpegProgressive)]; set => this[nameof(JpegProgressive)] = value; }
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool JpegFullChroma { get => (bool)this[nameof(JpegFullChroma)]; set => this[nameof(JpegFullChroma)] = value; }
        [UserScopedSetting, DefaultSettingValue(@"tools\mozjpeg\cjpeg.exe")]
        public string MozJpegPath { get => (string)this[nameof(MozJpegPath)]; set => this[nameof(MozJpegPath)] = value; }
        [UserScopedSetting, DefaultSettingValue(@"tools\jpegli\cjpegli.exe")]
        public string JpegliPath { get => (string)this[nameof(JpegliPath)]; set => this[nameof(JpegliPath)] = value; }
        [UserScopedSetting, DefaultSettingValue(@"tools\pngquant\pngquant.exe")]
        public string PngquantPath { get => (string)this[nameof(PngquantPath)]; set => this[nameof(PngquantPath)] = value; }
    }
}
