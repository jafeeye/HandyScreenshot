using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HandyScreenshot.Helpers
{
 public enum ChineseConversion { GbkToBig5, Big5ToGbk, SimplifiedToTraditional, TraditionalToSimplified }
 public static class ChineseTextConversion
 {
  public static readonly string[] Labels = { "GBK>Big5", "Big5>GBK", "Unicode簡>Unicode繁", "Unicode繁>Unicode簡" };
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  private static extern int LCMapStringEx(string locale, uint flags, string source, int length, [Out] char[]? result, int capacity, IntPtr version, IntPtr reserved, IntPtr sort);
  public static string Convert(string text, ChineseConversion kind)
  {
   if (string.IsNullOrEmpty(text)) return text;
   bool traditional = kind == ChineseConversion.GbkToBig5 || kind == ChineseConversion.SimplifiedToTraditional;
   uint flag = traditional ? 0x04000000u : 0x02000000u;
   int length = LCMapStringEx(traditional ? "zh-TW" : "zh-CN", flag, text, text.Length, null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
   if (length == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   var output = new char[length];
   int written = LCMapStringEx(traditional ? "zh-TW" : "zh-CN", flag, text, text.Length, output, length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
   if (written == 0)
    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   return new string(output, 0, written);
  }
  public static Encoding OutputEncoding(ChineseConversion kind)
  {
   Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
   return kind == ChineseConversion.GbkToBig5 || kind == ChineseConversion.Big5ToGbk
    ? Encoding.GetEncoding(kind == ChineseConversion.GbkToBig5 ? 950 : 936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
    : new UTF8Encoding(false, true);
  }
 }
}
