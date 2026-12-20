using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HandyScreenshot.Helpers
{
    /// <summary>Collects a compact, local-only snapshot of this PC for a screenshot watermark.</summary>
    internal static class BgInfoWatermarkInfo
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private sealed class MemoryStatus
        {
            public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus buffer);
        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        public static string CreateText()
        {
            var lines = new List<string>
            {
                $"電腦：\t{Environment.MachineName}",
                $"登入帳戶：\t{Environment.UserDomainName}\\{Environment.UserName}",
                $"開機時間：\t{DateTime.Now - TimeSpan.FromMilliseconds(GetTickCount64()):yyyy-MM-dd HH:mm:ss}",
                $"資訊時間：\t{DateTime.Now:yyyy-MM-dd HH:mm:ss}"
            };

            var addresses = GetNetworkInfo();
            lines.Add($"IP Address：\t{addresses.Ip}");
            lines.Add($"Default Gateway：\t{addresses.Gateway}");
            lines.Add($"DNS Server：\t{addresses.Dns}");

            var os = GetWindowsInfo();
            lines.Add($"OS Version：\t{os.Name}");
            lines.Add($"Build：\t{os.Build}");
            lines.Add($"System Type：\t{(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")} {RuntimeInformation.OSArchitecture}");

            lines.Add($"CPU：\t{GetCpuName()}");
            lines.Add($"Logical processors：\t{Environment.ProcessorCount}");
            var memory = new MemoryStatus();
            if (GlobalMemoryStatusEx(memory))
                lines.Add($"Memory：\t{FormatBytes(memory.TotalPhys)} total, {FormatBytes(memory.AvailPhys)} available ({memory.MemoryLoad}% used)");

            var driveName = Environment.GetEnvironmentVariable("SystemDrive");
            if (!string.IsNullOrWhiteSpace(driveName))
            {
                try
                {
                    var drive = new DriveInfo(driveName);
                    if (drive.IsReady) lines.Add($"Free disk space：\t{drive.Name} {FormatBytes((ulong)drive.AvailableFreeSpace)} free / {FormatBytes((ulong)drive.TotalSize)}");
                }
                catch { }
            }
            return string.Join("\n", lines);
        }

        private static (string Ip, string Gateway, string Dns) GetNetworkInfo()
        {
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces()
                    .Where(a => a.OperationalStatus == OperationalStatus.Up && a.NetworkInterfaceType != NetworkInterfaceType.Loopback))
                {
                    var properties = adapter.GetIPProperties();
                    var ip = properties.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))?.Address.ToString();
                    if (string.IsNullOrEmpty(ip)) continue;
                    var gateway = properties.GatewayAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
                    var dns = string.Join(", ", properties.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).Distinct().Take(2));
                    return (ip, string.IsNullOrWhiteSpace(gateway) ? "—" : gateway, string.IsNullOrWhiteSpace(dns) ? "—" : dns);
                }
            }
            catch { }
            return ("—", "—", "—");
        }

        private static (string Name, string Build) GetWindowsInfo()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                var name = key?.GetValue("ProductName") as string ?? Environment.OSVersion.VersionString;
                var display = key?.GetValue("DisplayVersion") as string;
                if (!string.IsNullOrWhiteSpace(display)) name += " " + display;
                var build = key?.GetValue("CurrentBuildNumber") as string ?? Environment.OSVersion.Version.Build.ToString();
                var ubr = key?.GetValue("UBR");
                if (ubr != null) build += "." + ubr;
                return (name, build);
            }
            catch { return (Environment.OSVersion.VersionString, Environment.OSVersion.Version.ToString()); }
        }

        private static string GetCpuName()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? "—";
            }
            catch { return "—"; }
        }

        private static string FormatBytes(ulong value)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double amount = value;
            var unit = 0;
            while (amount >= 1024 && unit < units.Length - 1) { amount /= 1024; unit++; }
            return $"{amount:0.##} {units[unit]}";
        }
    }
}
