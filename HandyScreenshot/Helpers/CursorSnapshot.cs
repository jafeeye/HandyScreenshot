using System;
using System.Drawing;
using System.Drawing.Imaging;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Common;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Helpers
{
 internal sealed class CursorSnapshot : IDisposable
 {
  [StructLayout(LayoutKind.Sequential)] private struct CursorInfo { public int Size,Flags;public IntPtr Cursor;public POINT Position; }
  [StructLayout(LayoutKind.Sequential)] private struct IconInfo { public int IsIcon;public uint HotspotX,HotspotY;public IntPtr Mask,Color; }
  [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
  [DllImport("user32.dll")] private static extern IntPtr CopyIcon(IntPtr icon);
  [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr icon,out IconInfo info);
  [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
  [DllImport("user32.dll")] private static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int width,int height,int step,IntPtr brush,int flags);
  private IntPtr _icon;
  private readonly int _x,_y,_width,_height;
  private CursorSnapshot(IntPtr icon,int x,int y,int width,int height){_icon=icon;_x=x;_y=y;_width=width;_height=height;}
  public static CursorSnapshot? Capture()
  {
   var cursor=new CursorInfo{Size=Marshal.SizeOf<CursorInfo>()};
   if(!GetCursorInfo(ref cursor)||(cursor.Flags&1)==0)return null;
   var icon=CopyIcon(cursor.Cursor);if(icon==IntPtr.Zero)return null;
   if(!GetIconInfo(icon,out var info)){DestroyIcon(icon);return null;}
   try
   {
    using var image=Icon.FromHandle(icon);var position=Win32Helper.GetPhysicalMousePosition();
    return new CursorSnapshot(icon,position.X-(int)info.HotspotX,position.Y-(int)info.HotspotY,image.Width,image.Height);
   }
   catch{DestroyIcon(icon);throw;}
   finally{if(info.Mask!=IntPtr.Zero)DeleteObject(info.Mask);if(info.Color!=IntPtr.Zero)DeleteObject(info.Color);}
  }
  public BitmapSource Composite(BitmapSource source,ReadOnlyRect area)
  {
   if(_icon==IntPtr.Zero||_x+_width<=area.X||_y+_height<=area.Y||_x>=area.X+area.Width||_y>=area.Y+area.Height)return source;
   var converted=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
   var bytes=new byte[source.PixelWidth*source.PixelHeight*4];converted.CopyPixels(bytes,source.PixelWidth*4,0);
   using var bitmap=new Bitmap(source.PixelWidth,source.PixelHeight,PixelFormat.Format32bppArgb);
   var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
   try{Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);}finally{bitmap.UnlockBits(bits);}
   using(var graphics=Graphics.FromImage(bitmap))
   {
    var dc=graphics.GetHdc();try{if(!DrawIconEx(dc,_x-area.X,_y-area.Y,_icon,_width,_height,0,IntPtr.Zero,3))throw new InvalidOperationException("無法繪製滑鼠游標。");}finally{graphics.ReleaseHdc(dc);}
   }
   // GDI cursor drawing can clear alpha; a screen snapshot is fully opaque.
   bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   try { Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);for(var i=3;i<bytes.Length;i+=4)bytes[i]=255;Marshal.Copy(bytes,0,bits.Scan0,bytes.Length); }
   finally { bitmap.UnlockBits(bits); }
   return bitmap.ToBitmapSource();
  }
  public void Dispose(){if(_icon==IntPtr.Zero)return;DestroyIcon(_icon);_icon=IntPtr.Zero;}
 }
}
