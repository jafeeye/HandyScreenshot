using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
 public enum ImageLayoutKind { Horizontal, Vertical, Grid }
 public sealed class ImageLayoutOptions
 {
  public ImageLayoutKind Layout { get; set; } = ImageLayoutKind.Horizontal;
  public int Columns { get; set; } = 2;
  public int Margin { get; set; }
  public int Gap { get; set; }
  public double CornerRadius { get; set; }
  public Color? Background { get; set; }
  public int? Width { get; set; }
  public int? Height { get; set; }
 }
 public static class ImageLayoutComposer
 {
  public static BitmapSource Compose(IReadOnlyList<BitmapSource> images,ImageLayoutOptions options)
  {
   if(images.Count==0)throw new ArgumentException("請先加入圖片。");
   if(options.Margin<0||options.Gap<0||options.CornerRadius<0)throw new ArgumentException("版面參數不能小於零。");
   var columns=options.Layout==ImageLayoutKind.Horizontal ? images.Count : options.Layout==ImageLayoutKind.Vertical ? 1 : Math.Clamp(options.Columns,1,images.Count);
   var rows=(images.Count+columns-1)/columns;
   var widths=new double[columns];var heights=new double[rows];
   for(var i=0;i<images.Count;i++){widths[i%columns]=Math.Max(widths[i%columns],images[i].PixelWidth);heights[i/columns]=Math.Max(heights[i/columns],images[i].PixelHeight);}
   var naturalWidth=widths.Sum()+options.Margin*2.0+options.Gap*(columns-1);
   var naturalHeight=heights.Sum()+options.Margin*2.0+options.Gap*(rows-1);
   var width=options.Width??(int)Math.Ceiling(naturalWidth);var height=options.Height??(int)Math.Ceiling(naturalHeight);
   if(width<1||height<1||width>16000||height>16000||(long)width*height>40000000)throw new ArgumentException("圖片尺寸須介於 1–16000 px，總面積不得超過 4000 萬像素。");
   var visual=new DrawingVisual();
   using(var drawing=visual.RenderOpen())
   {
    drawing.PushTransform(new ScaleTransform(width/naturalWidth,height/naturalHeight));
    drawing.PushClip(new RectangleGeometry(new Rect(0,0,naturalWidth,naturalHeight),options.CornerRadius,options.CornerRadius));
    if(options.Background is Color background)drawing.DrawRectangle(new SolidColorBrush(background),null,new Rect(0,0,naturalWidth,naturalHeight));
    var y=(double)options.Margin;
    for(var row=0;row<rows;row++)
    {
     var x=(double)options.Margin;
     for(var col=0;col<columns;col++)
     {
      var index=row*columns+col;if(index>=images.Count)break;var image=images[index];
      var rect=new Rect(x+(widths[col]-image.PixelWidth)/2,y+(heights[row]-image.PixelHeight)/2,image.PixelWidth,image.PixelHeight);
      drawing.PushClip(new RectangleGeometry(rect,options.CornerRadius,options.CornerRadius));
      drawing.DrawImage(image,rect);drawing.Pop();x+=widths[col]+options.Gap;
     }
     y+=heights[row]+options.Gap;
    }
    drawing.Pop();drawing.Pop();
   }
   var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return bitmap;
  }
 }
}
