using System;
using Microsoft.Win32;

namespace HandyScreenshot.Helpers
{
    internal static class WindowsVersionInfo
    {
        private static readonly Lazy<string> CachedLabel = new(Read);
        internal static string Label => CachedLabel.Value;

        private static string Read()
        {
            var os = Environment.OSVersion.Version;
            string fallback = $"Windows\nBuild {os.Build}";
            try
            {
                using var registry = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                    Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
                using var key = registry.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key == null) return fallback;
                string name = key.GetValue("ProductName") as string ?? "Windows";
                string build = key.GetValue("CurrentBuildNumber") as string ?? os.Build.ToString();
                if (int.TryParse(build, out var number) && number >= 22000 && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                    name = "Windows 11" + name.Substring("Windows 10".Length);
                var release = key.GetValue("DisplayVersion") ?? key.GetValue("ReleaseId");
                var revision = key.GetValue("UBR");
                return $"{name} {release}".TrimEnd() + $"\nBuild {build}" + (revision == null ? "" : "." + revision);
            }
            catch (UnauthorizedAccessException) { return fallback; }
            catch (System.Security.SecurityException) { return fallback; }
            catch (System.IO.IOException) { return fallback; }
        }
    }
}
