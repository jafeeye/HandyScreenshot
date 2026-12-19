using System;
using System.Windows;
using System.Windows.Media;
using HandyScreenshot.ViewModels;

namespace HandyScreenshot.Views
{
 public partial class MainWindow
 {
  private bool _selectionShapeReady;
  private double _lastCornerRadius=20;
  private void PositionSelectionShapeControls(Point position,double width,double height,int pixelWidth,int pixelHeight)
  {
   CornerRadiusSlider.Maximum=Math.Floor(Math.Min(pixelWidth,pixelHeight)/2.0);
   SelectionShapeControls.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   var size=SelectionShapeControls.DesiredSize;
   var x=Math.Clamp(position.X+width-size.Width,4,Math.Max(4,ActualWidth-size.Width-4));
   var y=position.Y-size.Height-8;
   var toolbarRect=new Rect(System.Windows.Controls.Canvas.GetLeft(Toolbar),System.Windows.Controls.Canvas.GetTop(Toolbar),Toolbar.DesiredSize.Width,Toolbar.DesiredSize.Height);
   if(y<4 || toolbarRect.IntersectsWith(new Rect(x,y,size.Width,size.Height)))y=position.Y+6;
   y=Math.Clamp(y,4,Math.Max(4,ActualHeight-size.Height-4));
   System.Windows.Controls.Canvas.SetLeft(SelectionShapeControls,x);System.Windows.Controls.Canvas.SetTop(SelectionShapeControls,y);
   SizeBadge.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   var badge=new Rect(System.Windows.Controls.Canvas.GetLeft(SizeBadge),System.Windows.Controls.Canvas.GetTop(SizeBadge),SizeBadge.DesiredSize.Width,SizeBadge.DesiredSize.Height);
   if(badge.IntersectsWith(new Rect(x,y,size.Width,size.Height)))System.Windows.Controls.Canvas.SetTop(SizeBadge,Math.Min(ActualHeight-30,position.Y+height+6));
   UpdateRoundedPreview(position,width,height);
  }
  private void UpdateRoundedPreview(Point position,double width,double height)
  {
   if(!_selectionShapeReady||DataContext is not MainWindowViewModel vm)return;
   var radius=CornerRadiusSlider.Value;
   var geometry=new RectangleGeometry(new Rect(0,0,Math.Max(0,width),Math.Max(0,height)),radius*vm.MonitorInfo.ScaleX,radius*vm.MonitorInfo.ScaleY);
   EditHost.Clip=radius>0?geometry:null;
   var visible=radius>0&&Toolbar.Visibility==Visibility.Visible;
   RoundedCornerMask.Visibility=RoundedSelectionOutline.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
   if(!visible)return;
   var mask=new GeometryGroup{FillRule=FillRule.EvenOdd};mask.Children.Add(new RectangleGeometry(new Rect(0,0,width,height)));mask.Children.Add(geometry);
   RoundedCornerMask.Data=mask;RoundedSelectionOutline.Data=geometry;
   foreach(var visual in new FrameworkElement[]{RoundedCornerMask,RoundedSelectionOutline})
   {System.Windows.Controls.Canvas.SetLeft(visual,position.X);System.Windows.Controls.Canvas.SetTop(visual,position.Y);}
  }
  private void CornerRadius_Changed(object s,RoutedPropertyChangedEventArgs<double> e)
  {
   if(!_selectionShapeReady||DataContext is not MainWindowViewModel vm)return;
   RoundedFrameButton.IsChecked=e.NewValue>0;if(e.NewValue>0)_lastCornerRadius=e.NewValue;
   var rect=vm.State.ScreenshotRect;
   UpdateRoundedPreview(PointFromScreen(new Point(rect.X,rect.Y)),rect.Width*vm.MonitorInfo.ScaleX,rect.Height*vm.MonitorInfo.ScaleY);
  }
  private void RoundedFrame_Click(object s,RoutedEventArgs e)=>CornerRadiusSlider.Value=RoundedFrameButton.IsChecked==true?Math.Min(_lastCornerRadius,CornerRadiusSlider.Maximum):0;
  private void SquareFrame_Click(object s,RoutedEventArgs e)=>CornerRadiusSlider.Value=0;
 }
}
