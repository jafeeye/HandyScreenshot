using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HandyScreenshot.Common;
using HandyScreenshot.Controls;
using HandyScreenshot.Helpers;
using Microsoft.Win32;

namespace HandyScreenshot.Views
{
 public partial class WhiteboardWindow : Window
 {
  public static WhiteboardWindow? Current { get; private set; }
  private enum Side { Left, Right, Top, Bottom }
  private readonly List<(TextAnnotation Node, TextAnnotation? Parent, Line? Link, Side Side)> _nodes = new();
  private TextAnnotation? _branchParent;
  private Side _branchSide;
  private TextAnnotation? _lastNode;
  private bool _ready, _dirty, _allowClose;
  private int _imageCount;
  private bool _isPan, _dragPan;
  private Point _panStart;
  private double _panX, _panY;
  public static void ShowWhiteboard()
  {
   if(App.IsExiting)return;
   if(Current!=null){if(Current.WindowState==WindowState.Minimized)Current.WindowState=WindowState.Normal;Current.Show();Current.Activate();return;}
   var resume=ScreenshotHelper.SuspendCapture();
   try{
    var window=new WhiteboardWindow();Current=window;
    window.Closed+=(_,_)=>{if(Current==window)Current=null;if(resume)ScreenshotHelper.ResumeCapture();};
    window.Show();window.Activate();
   }catch{if(resume)ScreenshotHelper.ResumeCapture();throw;}
  }
  public WhiteboardWindow()
  {
   InitializeComponent();_ready=true;Board.Tool=AnnotationTool.Pen;Board.TextColor=Colors.Black;Board.TextSize=24;
   Board.AnnotationChanged+=(_,_)=>{_dirty=true;RefreshActions();};
   Board.LayoutUpdated+=(_,_)=>RefreshLinks();
   Paper.PreviewMouseMove += UpdateBranchDot;
   Paper.MouseLeave += (_,_) => HideBranchDot();
   Closing+=Board_Closing;ApplyGrid();ApplyOptions();RefreshToolButtons();RefreshActions();
  }
  private void Tool_Click(object s,RoutedEventArgs e)
  {EndPan();_isPan=false;Board.IsHitTestVisible=true;BoardScroll.Cursor=Cursors.Arrow;Board.Tool=Enum.Parse<AnnotationTool>((string)((Button)s).Tag);RefreshToolButtons();StatusText.Text="目前工具："+((Button)s).ToolTip;}
  private void RefreshActions(){UndoButton.IsEnabled=Board.CanUndo;RedoButton.IsEnabled=Board.CanRedo;}
  private void RefreshToolButtons()
  {
   foreach(var button in BottomTools.Children.OfType<Button>()){
    bool active=button==PanButton?_isPan:!_isPan&&button.Tag is string tag&&tag==Board.Tool.ToString();
    button.Background=active?Brushes.White:Brushes.Transparent;
    button.BorderBrush=active?new SolidColorBrush(Color.FromRgb(170,174,180)):Brushes.Transparent;
   }
  }
  private void Color_Click(object s,RoutedEventArgs e)=>InkBox.SelectedIndex=int.Parse((string)((Button)s).Tag);
  private void Thickness_Click(object s,RoutedEventArgs e)=>SizeBox.SelectedIndex=int.Parse((string)((Button)s).Tag);
  private void MindPanel_Click(object s,RoutedEventArgs e)=>MindPanel.Visibility=MindPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
  private void Desktop_Click(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
  private void Maximize_Click(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
  private void Clear_Click(object s,RoutedEventArgs e)
  {
   if(Board.Children.Count==0)return;
   if(MessageBox.Show(this,"確定清空目前白板？尚未匯出的內容會被移除。","清空白板",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   Board.ClearAll();Links.Children.Clear();_nodes.Clear();_lastNode=null;_imageCount=0;StatusText.Text="白板已清空";
  }
  private void Zoom_Click(object s,RoutedEventArgs e)=>SetZoom(BoardScale.ScaleX*(string.Equals((string)((Button)s).Tag,"1")?1.2:1/1.2));
  private void Fit_Click(object s,RoutedEventArgs e)=>SetZoom(Math.Min(BoardScroll.ViewportWidth/1600,BoardScroll.ViewportHeight/1000));
  private void SetZoom(double scale){if(!double.IsFinite(scale)||scale<=0)return;BoardScale.ScaleX=BoardScale.ScaleY=Math.Clamp(scale,.25,3);StatusText.Text="縮放 "+BoardScale.ScaleX.ToString("P0",CultureInfo.InvariantCulture);}
  private void Pan_Click(object s,RoutedEventArgs e){EndPan();_isPan=true;Board.IsHitTestVisible=false;BoardScroll.Cursor=Cursors.Hand;RefreshToolButtons();StatusText.Text="手掌：拖曳平移白板";}
  private void Pan_Begin(object s,MouseButtonEventArgs e){if(!_isPan)return;_dragPan=true;_panStart=e.GetPosition(BoardScroll);_panX=BoardScroll.HorizontalOffset;_panY=BoardScroll.VerticalOffset;BoardScroll.CaptureMouse();e.Handled=true;}
  private void Pan_Move(object s,MouseEventArgs e){if(!_dragPan)return;var delta=e.GetPosition(BoardScroll)-_panStart;BoardScroll.ScrollToHorizontalOffset(_panX-delta.X);BoardScroll.ScrollToVerticalOffset(_panY-delta.Y);e.Handled=true;}
  private void Pan_End(object s,MouseButtonEventArgs e){if(!_dragPan)return;EndPan();e.Handled=true;}
  private void EndPan(){_dragPan=false;if(BoardScroll.IsMouseCaptured)BoardScroll.ReleaseMouseCapture();}
  private void Options_Changed(object s,SelectionChangedEventArgs e){if(_ready)ApplyOptions();}
  private void ApplyOptions()
  {
   var colors=new[]{Colors.Black,Colors.Red,Colors.DodgerBlue,Colors.ForestGreen,Colors.Gold};var color=colors[Math.Max(0,InkBox.SelectedIndex)];
   var size=double.Parse((string)((ComboBoxItem)SizeBox.SelectedItem).Content,CultureInfo.InvariantCulture);
   Board.StrokeColor=Board.ShapeColor=Board.LineColor=Board.TextColor=color;Board.StrokeSize=Board.ShapeSize=Board.LineSize=size;
   Board.HighlighterColor=color;Board.HighlighterFreehand=true;Board.HighlighterSize=Math.Max(12,size*3);Board.ApplyTextFormatting();
   foreach(var button in ColorSwatches.Children.OfType<Button>())button.BorderBrush=int.Parse((string)button.Tag)==InkBox.SelectedIndex?Brushes.SlateGray:Brushes.Transparent;
   foreach(var button in ThicknessChoices.Children.OfType<Button>())button.Background=int.Parse((string)button.Tag)==SizeBox.SelectedIndex?Brushes.White:Brushes.Transparent;
  }
  private void Grid_Changed(object s,RoutedEventArgs e){if(_ready){ApplyGrid();_dirty=true;}}
  private void ApplyGrid()
  {
   if(GridBox.IsChecked!=true){Paper.Background=Brushes.White;return;}
   var group=new DrawingGroup();group.Children.Add(new GeometryDrawing(Brushes.White,null,new RectangleGeometry(new Rect(0,0,40,40))));
   group.Children.Add(new GeometryDrawing(null,new Pen(new SolidColorBrush(Color.FromRgb(210,232,245)),.7),Geometry.Parse("M0,40 L0,0 L40,0")));
   Paper.Background=new DrawingBrush(group){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,40,40)};
  }
  public void InsertImages(IEnumerable<string> paths)
  {
   foreach(var path in paths){
    using var stream=File.OpenRead(path);var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
    if((long)frame.PixelWidth*frame.PixelHeight>40000000)throw new InvalidDataException("請使用 4000 萬像素以內的圖片。");frame.Freeze();
    var scale=Math.Min(1,Math.Min(650d/frame.PixelWidth,650d/frame.PixelHeight));
    var image=new Image{Source=frame,Width=frame.PixelWidth*scale,Height=frame.PixelHeight*scale,Stretch=Stretch.Uniform};
    Board.AddWhiteboardItem(image,new Point(60+(_imageCount%8)*30,70+(_imageCount%8)*30));_imageCount++;
   }
   _isPan=false;Board.IsHitTestVisible=true;Board.Tool=AnnotationTool.Select;RefreshToolButtons();StatusText.Text="已插入圖片，可使用選取工具拖曳移動。";
  }
  private void InsertImage_Click(object s,RoutedEventArgs e){var dialog=new OpenFileDialog{Filter="圖片|*.png;*.jpg;*.jpeg;*.bmp;*.gif",Multiselect=true};if(dialog.ShowDialog(this)==true)try{InsertImages(dialog.FileNames);}catch(Exception ex){MessageBox.Show(this,ex.Message,"插入圖片失敗");}}
  public TextAnnotation AddMindNode(TextAnnotation? parent=null)
   => CreateMindNode(parent, Side.Right, null);

  private static Rect NodeBounds(TextAnnotation node) =>
   new Rect(Canvas.GetLeft(node), Canvas.GetTop(node), node.ActualWidth, node.ActualHeight);

  private static Point Port(Rect bounds, Side side) => side switch {
   Side.Left => new Point(bounds.Left, bounds.Top + bounds.Height / 2),
   Side.Right => new Point(bounds.Right, bounds.Top + bounds.Height / 2),
   Side.Top => new Point(bounds.Left + bounds.Width / 2, bounds.Top),
   _ => new Point(bounds.Left + bounds.Width / 2, bounds.Bottom)
  };

  private void HideBranchDot()
  {
   _branchParent = null;
   BranchDot.Visibility = Visibility.Collapsed;
  }

  private void UpdateBranchDot(object sender, MouseEventArgs e)
  {
   if (_isPan || e.LeftButton == MouseButtonState.Pressed) { HideBranchDot(); return; }
   if (BranchDot.IsMouseOver && _branchParent != null && Board.Children.Contains(_branchParent)) return;
   var point = e.GetPosition(Paper);
   foreach (var item in _nodes.AsEnumerable().Reverse())
   {
    if (!Board.Children.Contains(item.Node)) continue;
    var bounds = NodeBounds(item.Node);
    var zone = bounds; zone.Inflate(9,9);
    if (!zone.Contains(point)) continue;
    var edges = new[] { (Side.Left, Math.Abs(point.X-bounds.Left)), (Side.Right, Math.Abs(point.X-bounds.Right)),
                        (Side.Top, Math.Abs(point.Y-bounds.Top)), (Side.Bottom, Math.Abs(point.Y-bounds.Bottom)) };
    var edge = edges.OrderBy(pair => pair.Item2).First();
    if (edge.Item2 > 12) break;
    _branchParent = item.Node; _branchSide = edge.Item1;
    var port = Port(bounds, _branchSide);
    Canvas.SetLeft(BranchDot, port.X - 11); Canvas.SetTop(BranchDot, port.Y - 11);
    BranchDot.Visibility = Visibility.Visible;
    return;
   }
   HideBranchDot();
  }

  private void BranchDot_Click(object sender, RoutedEventArgs e)
  {
   var parent = _branchParent;
   var side = _branchSide;
   HideBranchDot();
   if (parent == null || !Board.Children.Contains(parent)) return;
   var bounds = NodeBounds(parent);
   var port = Port(bounds, side);
   const double width = 180, height = 58, gap = 48;
   bool horizontal = side == Side.Left || side == Side.Right;
   double x = horizontal ? (side == Side.Left ? bounds.Left-gap-width : bounds.Right+gap) : port.X-width/2;
   double y = horizontal ? port.Y-height/2 : (side == Side.Top ? bounds.Top-gap-height : bounds.Bottom+gap);
   for (int i = 0; i < 60; i++)
   {
    int lane = (i+1)/2 * (i%2 == 1 ? 1 : -1);
    var candidate = new Rect(x+(horizontal ? 0 : lane*(width+16)), y+(horizontal ? lane*(height+16) : 0), width,height);
    if (candidate.Left < 0 || candidate.Top < 0 || candidate.Right > Board.Width || candidate.Bottom > Board.Height) continue;
    if (_nodes.Any(n => Board.Children.Contains(n.Node) && candidate.IntersectsWith(NodeBounds(n.Node)))) continue;
    var child = CreateMindNode(parent, side, candidate.TopLeft);
    child.BringIntoView();
    return;
   }
   StatusText.Text = "這一側空間不足，請先將節點移往畫布中央。";
  }

  private TextAnnotation CreateMindNode(TextAnnotation? parent, Side side, Point? position)
  {
   if(parent!=null&&!Board.Children.Contains(parent))parent=null;
   var siblings=_nodes.Count(n=>n.Parent==parent&&Board.Children.Contains(n.Node));
   var x=parent==null?380:Canvas.GetLeft(parent)+270;
   var y=parent==null?130+siblings*130:Canvas.GetTop(parent)+siblings*115;
   var node=Board.AddText(position ?? new Point(Math.Min(1400,x),Math.Min(900,y)));
   node.Format("Segoe UI",24,Colors.Black,false,false,false,false,false);
   node.Editor.Text=parent==null?"中心主題":"子主題";node.Editor.MinWidth=170;node.Editor.Background=parent==null?Brushes.LightSkyBlue:Brushes.LightYellow;
   node.Editor.BorderBrush=Brushes.SteelBlue;node.Editor.BorderThickness=new Thickness(1);node.Editor.Padding=new Thickness(12);
   Line? link=null;if(parent!=null){link=new Line{Stroke=Brushes.SteelBlue,StrokeThickness=2};Links.Children.Add(link);}
   _nodes.Add((node,parent,link,side));_lastNode=node;_isPan=false;Board.IsHitTestVisible=true;Board.Tool=AnnotationTool.Text;RefreshToolButtons();node.Editor.Focus();node.Editor.SelectAll();StatusText.Text="移到主題邊緣，點選小圓點即可往該方向新增子節點。";return node;
  }
  private void RefreshLinks()
  {
   foreach(var item in _nodes){if(item.Link==null||item.Parent==null)continue;
    bool visible=Board.Children.Contains(item.Node)&&Board.Children.Contains(item.Parent);item.Link.Visibility=visible?Visibility.Visible:Visibility.Collapsed;if(!visible)continue;
    var opposite = item.Side switch { Side.Left => Side.Right, Side.Right => Side.Left, Side.Top => Side.Bottom, _ => Side.Top };
    var start = Port(NodeBounds(item.Parent), item.Side);
    var end = Port(NodeBounds(item.Node), opposite);
    double x1=start.X,y1=start.Y,x2=end.X,y2=end.Y;
    if(item.Link.X1!=x1)item.Link.X1=x1;if(item.Link.Y1!=y1)item.Link.Y1=y1;if(item.Link.X2!=x2)item.Link.X2=x2;if(item.Link.Y2!=y2)item.Link.Y2=y2;
   }
  }
  private void MindRoot_Click(object s,RoutedEventArgs e)=>AddMindNode();
  private void MindChild_Click(object s,RoutedEventArgs e){var parent=Board.SelectedAnnotation as TextAnnotation;if(parent==null||!_nodes.Any(n=>n.Node==parent))parent=_lastNode;AddMindNode(parent);}
  private void Undo_Click(object s,RoutedEventArgs e)=>Board.Undo();
  private void Redo_Click(object s,RoutedEventArgs e)=>Board.Redo();
  private void Delete_Click(object s,RoutedEventArgs e)=>Board.DeleteSelected();
  public void ExportPng(string path)
  {
   HideBranchDot();Board.ClearSelection();Keyboard.ClearFocus();Paper.UpdateLayout();RefreshLinks();
   var scale=BoardScale.ScaleX;
   var bitmap=new RenderTargetBitmap(1600,1000,96,96,PixelFormats.Pbgra32);
   try{BoardScale.ScaleX=BoardScale.ScaleY=1;UpdateLayout();bitmap.Render(Paper);}
   finally{BoardScale.ScaleX=BoardScale.ScaleY=scale;UpdateLayout();}
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);_dirty=false;StatusText.Text="已匯出："+path;
  }
  private bool SaveBoard(){var dialog=new SaveFileDialog{Filter="PNG 圖片|*.png",FileName="白板.png"};if(dialog.ShowDialog(this)!=true)return false;try{ExportPng(dialog.FileName);return true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"匯出失敗");return false;}}
  private void Save_Click(object s,RoutedEventArgs e)=>SaveBoard();
  private void Board_Closing(object? s,CancelEventArgs e)
  {
   if(!_dirty||_allowClose)return;var answer=MessageBox.Show(this,"白板尚未匯出，是否先儲存圖片？","白板",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
   if(answer==MessageBoxResult.Cancel)e.Cancel=true;else if(answer==MessageBoxResult.Yes){e.Cancel=true;if(SaveBoard()){_allowClose=true;Dispatcher.BeginInvoke(new Action(Close));}}
  }
  private void Board_KeyDown(object s,KeyEventArgs e)
  {
   if(Keyboard.FocusedElement is TextBoxBase)return;
   if(e.Key==Key.Delete){Board.DeleteSelected();e.Handled=true;}
   if(Keyboard.Modifiers==ModifierKeys.Control){if(e.Key==Key.Z){Board.Undo();e.Handled=true;}if(e.Key==Key.Y){Board.Redo();e.Handled=true;}if(e.Key==Key.S){SaveBoard();e.Handled=true;}}
  }
  private void Board_DragOver(object s,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
  private void Board_Drop(object s,DragEventArgs e){if(e.Data.GetData(DataFormats.FileDrop) is string[] files)try{InsertImages(files);}catch(Exception ex){MessageBox.Show(this,ex.Message,"插入圖片失敗");}}
 }
}
