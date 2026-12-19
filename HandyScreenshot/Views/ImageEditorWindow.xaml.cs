using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HandyScreenshot.Common;
using HandyScreenshot.Controls;
using HandyScreenshot.Helpers;
using Microsoft.Win32;

namespace HandyScreenshot.Views
{
 public partial class ImageEditorWindow : Window
 {
  private readonly List<(string Path,BitmapSource Image)> _sources=new();
  private readonly string _saveFolder;
  private BitmapSource? _composite;
  private bool _ready,_loading,_changingMode,_dirty,_saving,_allowClose,_fit=true;
  private Color _ink=Colors.Red;
  private Color? _background;
  private string? _savedPath;
  private string _tool="Select";
  public event Action<string>? ImageSaved;
  public bool HasUnsavedChanges=>_dirty;
  public ImageEditorWindow(IEnumerable<string>? paths=null,string? saveFolder=null)
  {
   InitializeComponent();_saveFolder=saveFolder??Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
   BuildTools();BuildPalettes();
   foreach(var font in Fonts.SystemFontFamilies.OrderBy(f=>f.Source))FontBox.Items.Add(font.Source);
   FontBox.SelectedItem="Segoe UI";_ready=true;
   Annotations.AnnotationChanged+=(_,_)=>{if(!_loading)SetDirty();};
   Annotations.MarkerNumberChanged+=(_,_)=>MarkerBox.Text=Annotations.MarkerNumber.ToString(CultureInfo.InvariantCulture);
   Closing+=Editor_Closing;Loaded+=(_,_)=>FitToCanvas();
   if(paths!=null&&paths.Any())try{LoadImages(paths,false);}catch(Exception ex){StatusText.Text="無法開啟圖片："+ex.Message;}
   SetTool("Select");
  }
  private void BuildTools()
  {
   var tools=new[]{("Select","Select","選取／移動物件"),("Shapes","Shapes","矩形／圓形"),("Lines","Arrow","線條／箭頭／尺寸"),("Pen","Pen","畫筆"),("Highlighter","Highlighter","螢光筆"),("Text","Text","文字"),("NumberMarker","Number","數字標註"),("Mosaic","Mosaic","馬賽克／模糊"),("Emoji","Emoji","Emoji"),("Watermark","Watermark","浮水印"),("Eraser","Eraser","橡皮擦")};
   foreach(var item in tools)
   {
    var button=new Button{Style=(Style)FindResource("Tool"),Tag=item.Item1,ToolTip=item.Item3,Content=new ToolbarIcon{Kind=item.Item2}};
    button.Click+=(_,_)=>SetTool(item.Item1);EditorToolRow.Children.Add(button);
   }
   EditorToolRow.Children.Add(new Border{Width=1,Background=Brushes.Gray,Margin=new Thickness(7,4,7,4)});
   foreach(var item in new[]{("Undo","復原 Ctrl+Z"),("Redo","重做 Ctrl+Y")})
   {var button=new Button{Style=(Style)FindResource("Tool"),ToolTip=item.Item2,Content=new ToolbarIcon{Kind=item.Item1}};button.Click+=(_,_)=>{if(item.Item1=="Undo")Annotations.Undo();else Annotations.Redo();};EditorToolRow.Children.Add(button);}
   foreach(var emoji in EmojiCatalog.Items)
   {var button=new Button{Style=(Style)FindResource("Tool"),Width=28,Height=28,Content=new Image{Source=emoji.Image,Width=22,Height=22},ToolTip=emoji.Name};button.Click+=(_,_)=>{Annotations.EmojiSource=emoji.Image;Annotations.EmojiName=emoji.Name;Annotations.Tool=AnnotationTool.Emoji;};EmojiOptions.Children.Add(button);}
  }
  private void BuildPalettes()
  {
   var colors=new[]{"#000000","#555555","#A4262C","#E81123","#FF8C00","#FFCC00","#FFFF00","#70AD47","#00B050","#00B0F0","#0070C0","#7030A0","#FFFFFF","#C0C0C0","#D99694","#FF8080","#F4B183","#FFE699","#FFFF99","#C6E0B4","#A9D18E","#9DE3F5","#8FAADC","#C9B2D9"};
   foreach(var hex in colors)
   {var color=(Color)ColorConverter.ConvertFromString(hex);var button=new Button{Width=13,Height=13,Margin=new Thickness(1),Background=new SolidColorBrush(color),ToolTip=hex,BorderBrush=Brushes.Gray,BorderThickness=new Thickness(.5)};button.Click+=(_,_)=>{_ink=color;InkPreview.Background=new SolidColorBrush(color);SyncOptions();};InkPalette.Children.Add(button);}
   foreach(var hex in new[]{"透明","#FFFFFF","#111111","#00C853","#1677FF","#FFCC00"})
   {Color? color=hex=="透明" ? null : (Color)ColorConverter.ConvertFromString(hex);var button=new Button{Content=color.HasValue?"":"╱",Width=26,Height=24,Margin=new Thickness(3),Background=color.HasValue?new SolidColorBrush(color.Value):Brushes.Transparent,Foreground=Brushes.Gray,BorderBrush=Brushes.Gray,BorderThickness=new Thickness(1),ToolTip=hex};button.Click+=(_,_)=>{_background=color;RebuildDocument();};BackgroundPalette.Children.Add(button);}
   var custom=new Button{Content="＋",Width=26,Height=24,Margin=new Thickness(3),ToolTip="自訂背景顏色"};custom.Click+=(_,_)=>{using var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true};if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK){_background=Color.FromRgb(dialog.Color.R,dialog.Color.G,dialog.Color.B);RebuildDocument();}};BackgroundPalette.Children.Add(custom);
  }
  public void LoadImages(IEnumerable<string> paths,bool append)
  {
   var loaded=new List<(string Path,BitmapSource Image)>();
   foreach(var path in paths)
   {
    using var stream=File.OpenRead(path);var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
    var image=decoder.Frames[0];if(image.PixelWidth>16000||image.PixelHeight>16000||(long)image.PixelWidth*image.PixelHeight>40000000)throw new InvalidDataException("圖片過大，請使用 4000 萬像素以內的圖片。");
    image.Freeze();loaded.Add((Path.GetFullPath(path),image));
   }
   if(loaded.Count==0)return;
   var previous=_sources.ToArray();
   _loading=true;
   try
   {
    if(!append)_sources.Clear();_sources.AddRange(loaded);
    RebuildDocument(false);
    if(!append){Annotations.ClearAll();_savedPath=null;}
    _dirty=append||_sources.Count>1;RefreshCaption();
   }
   catch{_sources.Clear();_sources.AddRange(previous);throw;}
   finally{_loading=false;}
   SourceList.ItemsSource=_sources.Select(s=>Path.GetFileName(s.Path)).ToArray();_fit=true;FitToCanvas();
  }
  private ImageLayoutOptions LayoutOptions()=>new ImageLayoutOptions{Layout=(ImageLayoutKind)Math.Max(0,LayoutBox.SelectedIndex),Columns=ColumnsBox.SelectedIndex+1,Margin=(int)MarginSlider.Value,Gap=(int)GapSlider.Value,CornerRadius=RadiusSlider.Value,Background=_background};
  private void RebuildDocument(bool dirty=true,int? width=null,int? height=null)
  {
   if(!_ready||_sources.Count==0)return;
   var options=LayoutOptions();options.Width=width;options.Height=height;
   try
   {
    var image=ImageLayoutComposer.Compose(_sources.Select(s=>s.Image).ToArray(),options);
    _composite=image;BaseImage.Source=image;Annotations.UpdateSourceImage(image);
    ImageStage.Width=Annotations.Width=image.PixelWidth;ImageStage.Height=Annotations.Height=image.PixelHeight;
    foreach(var watermark in Annotations.Children.OfType<WatermarkAnnotation>()){watermark.Width=image.PixelWidth;watermark.Height=image.PixelHeight;}
    ImageStage.Visibility=Visibility.Visible;EmptyHint.Visibility=Visibility.Collapsed;
    OutputWidthBox.Text=image.PixelWidth.ToString();OutputHeightBox.Text=image.PixelHeight.ToString();StatusText.Text=$"{image.PixelWidth} × {image.PixelHeight} px · {_sources.Count} 張圖片";
    if(dirty&&!_loading)SetDirty();if(_fit)Dispatcher.BeginInvoke(new Action(FitToCanvas),DispatcherPriority.Loaded);
   }
   catch(Exception ex){if(_loading)throw;StatusText.Text=ex.Message;}
  }
  private void SetTool(string tool)
  {
   _tool=tool;_changingMode=true;ModeBox.Items.Clear();
   var modes=tool=="Shapes"?new[]{"矩形","圓形／橢圓","填滿矩形","填滿圓形"}:tool=="Lines"?new[]{"直線","單向箭頭","實心箭頭","空心箭頭","雙向箭頭","尺寸標註"}:tool=="Highlighter"?new[]{"矩形螢光筆","手繪螢光筆"}:tool=="Mosaic"?new[]{"像素馬賽克","模糊"}:Array.Empty<string>();
   foreach(var mode in modes)ModeBox.Items.Add(mode);if(modes.Length>0)ModeBox.SelectedIndex=0;ModeBox.Visibility=modes.Length>0?Visibility.Visible:Visibility.Collapsed;
   TextOptions.Visibility=tool=="Text"?Visibility.Visible:Visibility.Collapsed;NumberOptions.Visibility=tool=="NumberMarker"?Visibility.Visible:Visibility.Collapsed;EmojiOptions.Visibility=tool=="Emoji"?Visibility.Visible:Visibility.Collapsed;WatermarkOptions.Visibility=tool=="Watermark"?Visibility.Visible:Visibility.Collapsed;
   ToolNameText.Text=tool switch{"Select"=>"選取","Shapes"=>"形狀","Lines"=>"線條","Pen"=>"畫筆","Highlighter"=>"螢光筆","Text"=>"文字","NumberMarker"=>"編號","Mosaic"=>"馬賽克","Emoji"=>"Emoji","Watermark"=>"浮水印",_=>"橡皮擦"};
   foreach(var button in EditorToolRow.Children.OfType<Button>().Where(b=>b.Tag!=null))button.Background=(string)button.Tag==tool?new SolidColorBrush(Color.FromRgb(45,140,255)):Brushes.Transparent;
   _changingMode=false;SyncOptions();
  }
  private void SyncOptions()
  {
   if(!_ready||_changingMode)return;
   var mode=Math.Max(0,ModeBox.SelectedIndex);var width=WidthSlider.Value;
   Annotations.Tool=_tool=="Shapes"?(mode%2==0?AnnotationTool.Rectangle:AnnotationTool.Ellipse):_tool=="Lines"?(mode==0?AnnotationTool.Line:AnnotationTool.Arrow):Enum.TryParse<AnnotationTool>(_tool,out var tool)?tool:AnnotationTool.None;
   Annotations.ShapeFilled=_tool=="Shapes"&&mode>=2;Annotations.LineStyle=(LineAnnotationStyle)Math.Clamp(mode,0,5);
   Annotations.StrokeColor=Annotations.ShapeColor=Annotations.LineColor=Annotations.HighlighterColor=Annotations.TextColor=Annotations.MarkerColor=_ink;
   Annotations.StrokeSize=Annotations.ShapeSize=Annotations.LineSize=width;Annotations.HighlighterSize=Math.Max(2,width*6);Annotations.HighlighterFreehand=mode==1;
   Annotations.MosaicStrength=(int)Math.Max(2,width*2);Annotations.MosaicBlur=_tool=="Mosaic"&&mode==1;
   Annotations.TextFamily=FontBox.SelectedItem as string??"Segoe UI";Annotations.TextSize=double.Parse((string)((ComboBoxItem)FontSizeBox.SelectedItem).Content,CultureInfo.InvariantCulture);
   Annotations.TextBold=BoldBox.IsChecked==true;Annotations.TextItalic=ItalicBox.IsChecked==true;Annotations.TextUnderline=UnderlineBox.IsChecked==true;Annotations.TextOutline=OutlineBox.IsChecked==true;
   Annotations.EmojiSize=Annotations.TextSize*2;Annotations.EmojiSource??=EmojiCatalog.Items[0].Image;Annotations.MarkerAutoIncrement=AutoNumberBox.IsChecked==true;
   if(_tool=="Text")Annotations.ApplyTextFormatting();
  }
  public BitmapSource RenderImage()
  {
   if(_composite==null)throw new InvalidOperationException("請先開啟圖片。");
   Keyboard.ClearFocus();Annotations.ClearSelection();ImageStage.UpdateLayout();
   return Annotations.Children.Count==0?_composite:ImageCompositionHelper.Composite(_composite,Annotations);
  }
  public async Task SaveToPathAsync(string path)
  {
   if(_saving)return;var bitmap=RenderImage();_saving=true;EditorRoot.IsEnabled=false;
   try{await ImageSaveService.SaveAsync(bitmap,path,new ImageCompressionOptions{PngEncoder=PngEncoderKind.Lossless,JpegEncoder=JpegEncoderKind.Standard,JpegQuality=95});_savedPath=Path.GetFullPath(path);_dirty=false;RefreshCaption();StatusText.Text="已儲存："+Path.GetFileName(path);ImageSaved?.Invoke(_savedPath);}
   finally{_saving=false;EditorRoot.IsEnabled=true;}
  }
  private async Task SaveWithDialogAsync(bool saveAs)
  {
   if(_composite==null){StatusText.Text="請先開啟圖片。";return;}
   var path=saveAs?null:_savedPath;
   if(path==null)
   {
    var file=_sources.Count==1?Path.GetFileNameWithoutExtension(_sources[0].Path)+"_edited.png":"Collage_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".png";
    var dialog=new SaveFileDialog{Filter="PNG 圖片|*.png|JPEG 圖片|*.jpg;*.jpeg",DefaultExt=".png",AddExtension=true,FileName=file,InitialDirectory=Directory.Exists(_saveFolder)?_saveFolder:Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)};
    if(dialog.ShowDialog(this)!=true)return;path=dialog.FileName;
   }
   try{await SaveToPathAsync(path);}catch(Exception ex){MessageBox.Show(this,"儲存失敗："+ex.Message,"圖片編輯",MessageBoxButton.OK,MessageBoxImage.Warning);}
  }
  private void SetDirty(){if(_composite==null)return;_dirty=true;RefreshCaption();}
  private void RefreshCaption(){CaptionText.Text=Title=(_sources.Count==1?Path.GetFileName(_sources[0].Path)+" · ":"")+"圖片編輯"+(_dirty?" *":"");}
  private void FitToCanvas(){if(_composite==null||CanvasScroller.ViewportWidth<=0||CanvasScroller.ViewportHeight<=0)return;var scale=Math.Min((CanvasScroller.ViewportWidth-60)/_composite.PixelWidth,(CanvasScroller.ViewportHeight-60)/_composite.PixelHeight);_fit=true;ZoomSlider.Value=Math.Clamp(scale*100,1,400);}
  private void Zoom_Changed(object s,RoutedPropertyChangedEventArgs<double> e){if(CanvasZoom==null||ZoomText==null)return;CanvasZoom.ScaleX=CanvasZoom.ScaleY=e.NewValue/100;ZoomText.Text=$"{e.NewValue:0}%";}
  private void Canvas_Wheel(object s,MouseWheelEventArgs e){if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Control))return;_fit=false;ZoomSlider.Value=Math.Clamp(ZoomSlider.Value+(e.Delta>0?10:-10),1,400);e.Handled=true;}
  private void Fit_Click(object s,RoutedEventArgs e)=>FitToCanvas();
  private void Canvas_SizeChanged(object s,SizeChangedEventArgs e){if(_ready&&_fit)FitToCanvas();}
  private void Layout_Changed(object s,RoutedPropertyChangedEventArgs<double> e)=>RebuildDocument();
  private void LayoutMode_Changed(object s,SelectionChangedEventArgs e)=>RebuildDocument();
  private void ResizeImage_Click(object s,RoutedEventArgs e){if(int.TryParse(OutputWidthBox.Text,out var w)&&int.TryParse(OutputHeightBox.Text,out var h))RebuildDocument(true,w,h);else StatusText.Text="請輸入有效的像素尺寸。";}
  private void Option_Changed(object s,RoutedPropertyChangedEventArgs<double> e)=>SyncOptions();
  private void Mode_Changed(object s,SelectionChangedEventArgs e)=>SyncOptions();
  private void TextOption_Changed(object s,SelectionChangedEventArgs e)=>SyncOptions();
  private void TextFormat_Click(object s,RoutedEventArgs e)=>SyncOptions();
  private void Marker_Commit(object s,KeyboardFocusChangedEventArgs e){if(int.TryParse(MarkerBox.Text,out var n))Annotations.MarkerNumber=Math.Clamp(n,1,999);MarkerBox.Text=Annotations.MarkerNumber.ToString();}
  private void Delete_Click(object s,RoutedEventArgs e)=>Annotations.DeleteSelected();
  private void Watermark_Click(object s,RoutedEventArgs e)
  {
   if(_composite==null)return;ImageStage.UpdateLayout();var mode=WatermarkModeBox.SelectedIndex;
   var text=mode==2?TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time")).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture):WatermarkInput.Text;
   if(string.IsNullOrWhiteSpace(text)){StatusText.Text="請輸入水印文字。";return;}
   Annotations.SetWatermark(text,mode==2?0:-30,Annotations.TextSize,.35,mode==2?WatermarkLayout.BottomRight:mode==1?WatermarkLayout.RepeatDense:WatermarkLayout.Center);
  }
  private void RemoveWatermark_Click(object s,RoutedEventArgs e)=>Annotations.RemoveWatermark();
  private bool ConfirmReplace()=>!_dirty||MessageBox.Show(this,"目前圖片尚未儲存，確定要開啟另一張圖片？","圖片編輯",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
  private void OpenFiles(bool append){if(!append&&!ConfirmReplace())return;var dialog=new OpenFileDialog{Filter="圖片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff",Multiselect=true,InitialDirectory=Directory.Exists(_saveFolder)?_saveFolder:null};if(dialog.ShowDialog(this)==true)try{LoadImages(dialog.FileNames,append);}catch(Exception ex){MessageBox.Show(this,"無法開啟圖片："+ex.Message,"圖片編輯",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  private void Open_Click(object s,RoutedEventArgs e)=>OpenFiles(false);
  private void AddImages_Click(object s,RoutedEventArgs e)=>OpenFiles(true);
  private void RemoveSource_Click(object s,RoutedEventArgs e){var i=SourceList.SelectedIndex;if(i<0)return;if(_sources.Count==1){StatusText.Text="至少保留一張圖片；可用「開啟圖片」更換。";return;}_sources.RemoveAt(i);SourceList.ItemsSource=_sources.Select(x=>Path.GetFileName(x.Path)).ToArray();RebuildDocument();}
  private void Files_DragOver(object s,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
  private void Files_Drop(object s,DragEventArgs e){if(e.Data.GetData(DataFormats.FileDrop) is string[] paths)try{LoadImages(paths,_sources.Count>0);}catch(Exception ex){StatusText.Text="無法匯入："+ex.Message;}}
  private async void Save_Click(object s,RoutedEventArgs e)=>await SaveWithDialogAsync(false);
  private async void SaveAs_Click(object s,RoutedEventArgs e)=>await SaveWithDialogAsync(true);
  private async void Editor_Closing(object? s,CancelEventArgs e)
  {
   if(_saving){e.Cancel=true;return;}if(_allowClose||!_dirty)return;
   var answer=MessageBox.Show(this,"圖片尚未儲存，是否儲存變更？","圖片編輯",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
   if(answer==MessageBoxResult.No)return;e.Cancel=true;
   if(answer==MessageBoxResult.Yes){await SaveWithDialogAsync(false);if(!_dirty){_allowClose=true;Close();}}
  }
  private async void Editor_KeyDown(object s,KeyEventArgs e)
  {
   if(_saving)return;var ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
   if(ctrl&&e.Key==Key.S){e.Handled=true;await SaveWithDialogAsync(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));return;}
   if(ctrl&&e.Key==Key.O){e.Handled=true;OpenFiles(false);return;}
   if(Keyboard.FocusedElement is TextBoxBase)return;
   if(ctrl&&e.Key==Key.Z){Annotations.Undo();e.Handled=true;}else if(ctrl&&e.Key==Key.Y){Annotations.Redo();e.Handled=true;}else if(e.Key==Key.Delete){Annotations.DeleteSelected();e.Handled=true;}
  }
  private void Minimize_Click(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
  private void Maximize_Click(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
  private void Close_Click(object s,RoutedEventArgs e)=>Close();
 }
}

