using System;
using System.IO;
using HandyScreenshot.Properties;

namespace HandyScreenshot.Common
{
    public enum PngEncoderKind { Lossless, Pngquant }
    public enum JpegEncoderKind { Standard, MozJpeg, Jpegli }

    public sealed class ImageCompressionOptions
    {
        public string Format { get; set; } = "png";
        public PngEncoderKind PngEncoder { get; set; }
        public JpegEncoderKind JpegEncoder { get; set; }
        public int JpegQuality { get; set; } = 95;
        public int PngQuality { get; set; } = 80;
        public int PngSpeed { get; set; } = 3;
        public bool PngDither { get; set; } = true;
        public bool PngOnlySmaller { get; set; } = true;
        public bool JpegProgressive { get; set; } = true;
        public bool JpegFullChroma { get; set; } = true;
        public string MozJpegPath { get; set; } = @"tools\mozjpeg\cjpeg.exe";
        public string JpegliPath { get; set; } = @"tools\jpegli\cjpegli.exe";
        public string PngquantPath { get; set; } = @"tools\pngquant\pngquant.exe";

        public static string ResolveToolPath(string path) => Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path));

        public static ImageCompressionOptions Load()
        {
            var settings = Settings.Default;
            return new ImageCompressionOptions
            {
                Format = settings.ImageFormat == "jpg" ? "jpg" : "png",
                PngEncoder = Enum.TryParse<PngEncoderKind>(settings.PngEncoder, out var png) && Enum.IsDefined(typeof(PngEncoderKind), png) ? png : PngEncoderKind.Lossless,
                JpegEncoder = Enum.TryParse<JpegEncoderKind>(settings.JpegEncoder, out var jpeg) && Enum.IsDefined(typeof(JpegEncoderKind), jpeg) ? jpeg : JpegEncoderKind.Standard,
                JpegQuality = Math.Clamp(settings.JpegQuality, 1, 100), PngQuality = Math.Clamp(settings.PngQuality, 0, 100),
                PngSpeed = Math.Clamp(settings.PngSpeed, 1, 10), PngDither = settings.PngDither,
                PngOnlySmaller = settings.PngOnlySmaller, JpegProgressive = settings.JpegProgressive, JpegFullChroma = settings.JpegFullChroma,
                MozJpegPath = settings.MozJpegPath, JpegliPath = settings.JpegliPath, PngquantPath = settings.PngquantPath
            };
        }

        public void ApplyToSettings()
        {
            var settings = Settings.Default;
            settings.ImageFormat = Format; settings.PngEncoder = PngEncoder.ToString(); settings.JpegEncoder = JpegEncoder.ToString();
            settings.JpegQuality = JpegQuality; settings.PngQuality = PngQuality; settings.PngSpeed = PngSpeed;
            settings.PngDither = PngDither; settings.PngOnlySmaller = PngOnlySmaller;
            settings.JpegProgressive = JpegProgressive; settings.JpegFullChroma = JpegFullChroma;
            settings.MozJpegPath = MozJpegPath; settings.JpegliPath = JpegliPath; settings.PngquantPath = PngquantPath;
        }

        public void ValidateTools()
        {
            if (PngEncoder == PngEncoderKind.Pngquant) RequireTool(PngquantPath, "pngquant");
            if (JpegEncoder == JpegEncoderKind.MozJpeg) RequireTool(MozJpegPath, "mozjpeg");
            if (JpegEncoder == JpegEncoderKind.Jpegli) RequireTool(JpegliPath, "jpegli");
        }

        public static string RequireTool(string path, string name)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(ResolveToolPath(path)))
                throw new FileNotFoundException($"找不到 {name}，請在設定中選擇正確的執行檔，或改用一般編碼器。");
            return ResolveToolPath(path);
        }
    }
}
