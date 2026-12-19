using System.Windows;
namespace HandyScreenshot.Controls
{
 public partial class AnnotationCanvas
 {
  public void AddWhiteboardItem(UIElement element, Point position)
  { SetLeft(element, position.X); SetTop(element, position.Y); Add(element); }
 }
}
