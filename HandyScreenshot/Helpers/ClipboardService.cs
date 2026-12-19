using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

namespace HandyScreenshot.Helpers
{
 public sealed class ClipboardWriteException : Exception
 {
  public ClipboardWriteException(Exception inner) : base("無法將圖片複製到剪貼簿。", inner) { }
 }
 public static class ClipboardService
 {
  private static readonly SemaphoreSlim Writes = new(1, 1);
  [DllImport("user32.dll")] private static extern IntPtr GetOpenClipboardWindow();
  [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
  [DllImport("user32.dll", SetLastError=true)] private static extern bool OpenClipboard(IntPtr window);
  [DllImport("user32.dll", SetLastError=true)] private static extern bool CloseClipboard();
  [DllImport("user32.dll", SetLastError=true)] private static extern bool EmptyClipboard();
  [DllImport("user32.dll", SetLastError=true)] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] private static extern uint RegisterClipboardFormat(string name);
  [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
  [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr GlobalLock(IntPtr memory);
  [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
  [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
  private static IntPtr Allocate(byte[] bytes)
  {
   var memory=GlobalAlloc(2, (UIntPtr)bytes.Length);
   if(memory==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
   var pointer=GlobalLock(memory);
   if(pointer==IntPtr.Zero){GlobalFree(memory);throw new System.ComponentModel.Win32Exception();}
   try{Marshal.Copy(bytes,0,pointer,bytes.Length);}catch{GlobalUnlock(memory);GlobalFree(memory);throw;}
   GlobalUnlock(memory);return memory;
  }
  public static async Task CopyImageAsync(BitmapSource image)
  {
   if (!Application.Current.Dispatcher.CheckAccess()) throw new InvalidOperationException("剪貼簿操作必須在介面執行緒執行。");
   await Writes.WaitAsync();
   try {
    // Publish concrete global-memory formats, avoiding WPF's failing OLE Flush path.
    var snapshot = image.Clone(); snapshot.Freeze();
    using var png = new MemoryStream();
    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(snapshot)); encoder.Save(png); png.Position = 0;
    using var bmp = new MemoryStream();
    var bitmapEncoder=new BmpBitmapEncoder();bitmapEncoder.Frames.Add(BitmapFrame.Create(snapshot));bitmapEncoder.Save(bmp);
    var bmpBytes=bmp.ToArray();var dibBytes=new byte[bmpBytes.Length-14];Buffer.BlockCopy(bmpBytes,14,dibBytes,0,dibBytes.Length);
    using var owner=new HwndSource(new HwndSourceParameters("HandyScreenshot Clipboard") { ParentWindow=new IntPtr(-3), WindowStyle=0 });
    var pngFormat=RegisterClipboardFormat("PNG");if(pngFormat==0)throw new System.ComponentModel.Win32Exception();
    var delays = new[] { 100, 150, 250, 400, 600, 800 };
    for (int attempt = 0; ; attempt++) {
     var dib=Allocate(dibBytes);var pngMemory=IntPtr.Zero;
     try {
      pngMemory=Allocate(png.ToArray());
      if(!OpenClipboard(owner.Handle))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
      try{
       if(!EmptyClipboard())throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
       if(SetClipboardData(8,dib)==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());dib=IntPtr.Zero;
       if(SetClipboardData(pngFormat,pngMemory)==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());pngMemory=IntPtr.Zero;
      }finally{CloseClipboard();}
      return;
     }
     catch (System.ComponentModel.Win32Exception ex) {
      if (attempt == 0 || attempt == delays.Length) Log(ex, attempt + 1);
      if (attempt == delays.Length) throw new ClipboardWriteException(ex);
      // Yield the dispatcher so clipboard listeners and other applications can finish.
      await Task.Delay(delays[attempt]);
     }
     finally{if(dib!=IntPtr.Zero)GlobalFree(dib);if(pngMemory!=IntPtr.Zero)GlobalFree(pngMemory);}
    }
   } finally { Writes.Release(); }
  }
  private static void Log(Exception error, int attempt)
  {
   try {
    var window = GetOpenClipboardWindow(); GetWindowThreadProcessId(window, out var processId);
    string name = "未查到占用視窗";
    if (processId != 0) { try { name = Process.GetProcessById((int)processId).ProcessName; } catch { name = "未知程式"; } }
    var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandyScreenshot", "Logs");
    Directory.CreateDirectory(directory);
    File.AppendAllText(Path.Combine(directory, "clipboard.log"), $"{DateTimeOffset.Now:O} attempt={attempt} openWindow={window} pid={processId} process={name}{Environment.NewLine}{error}{Environment.NewLine}");
   } catch { }
  }
 }
}
