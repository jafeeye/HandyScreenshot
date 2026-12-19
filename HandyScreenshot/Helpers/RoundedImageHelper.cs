using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
 public static class RoundedImageHelper
 {
  public static BitmapSource Apply(BitmapSource source,double radius)
  {
   if(!double.IsFinite(radius)||radius<0)throw new ArgumentException("圓角半徑必須是非負數。");
   if(radius==0)return source;
   radius=Math.Min(radius,Math.Min(source.PixelWidth,source.PixelHeight)/2.0);
   var rect=new Rect(0,0,source.PixelWidth,source.PixelHeight);var visual=new DrawingVisual();
   using(var drawing=visual.RenderOpen())
   {drawing.PushClip(new RectangleGeometry(rect,radius,radius));drawing.DrawImage(source,rect);drawing.Pop();}
   var result=new RenderTargetBitmap(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Pbgra32);result.Render(visual);result.Freeze();return result;
  }
 }
}
