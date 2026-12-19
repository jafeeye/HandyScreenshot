using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using HandyScreenshot.Common;

namespace HandyScreenshot.Controls
{
 public partial class AnnotationCanvas
 {
  private UIElement? _selected;
  private SelectionOutline? _selectionOutline;
  private bool _selectionDragging;
  private Point _dragStart, _originalPosition;
  public UIElement? SelectedAnnotation => _selected;
  public void ClearSelection()
  {
   FinishSelectionMove();
   if (IsMouseCaptured && Tool == AnnotationTool.Select) ReleaseMouseCapture();
   if (_selectionOutline != null) AdornerLayer.GetAdornerLayer(this)?.Remove(_selectionOutline);
   _selectionOutline = null; _selected = null;
  }
  public bool SelectAt(Point point)
  {
   ClearSelection(); UpdateLayout();
   // Try objects above the watermark first; its visual bounds can span the image.
   foreach (var child in Children.Cast<UIElement>().OrderBy(c => c is WatermarkAnnotation ? 1 : 0).ThenByDescending(c => Children.IndexOf(c)))
   {
    var local = TranslatePoint(point, child);
    var bounds = VisualTreeHelper.GetDescendantBounds(child);
    var hit = child is Shape shape ? shape.RenderedGeometry.FillContains(local) || shape.RenderedGeometry.StrokeContains(new Pen(Brushes.Black, Math.Max(8, shape.StrokeThickness)), local) || (shape is LineAnnotation line && line.ContainsDimensionLabel(local))
     : bounds.Contains(local);
    if (!hit) continue;
    _selected = child;
    if (child is TextAnnotation text) _activeText = text;
    var layer = AdornerLayer.GetAdornerLayer(this);
    if (layer != null) { _selectionOutline = new SelectionOutline(this, child); layer.Add(_selectionOutline); }
    return true;
   }
   return false;
  }
  private void SelectBegin(object sender, MouseButtonEventArgs e)
  {
   if (Tool != AnnotationTool.Select) return;
   Focus(); _dragStart = e.GetPosition(this);
   if (SelectAt(_dragStart) && _selected != null)
   {
    _originalPosition = Position(_selected); _selectionDragging = true; CaptureMouse();
   }
   e.Handled = true;
  }
  private static Point Position(UIElement element) => new Point(double.IsNaN(GetLeft(element)) ? 0 : GetLeft(element), double.IsNaN(GetTop(element)) ? 0 : GetTop(element));
  private void MoveSelection(Point point)
  {
   if (!_selectionDragging || _selected == null) return;
   var target = _originalPosition + (point - _dragStart);
   SetLeft(_selected, target.X); SetTop(_selected, target.Y);
   UpdateLayout(); _selectionOutline?.InvalidateVisual();
  }
  private void FinishSelectionMove()
  {
   if (!_selectionDragging || _selected == null) return;
   _selectionDragging = false;
   var element = _selected; var before = _originalPosition; var after = Position(element);
   if ((after - before).Length < .01) return;
   void Apply(Point position) { SetLeft(element, position.X); SetTop(element, position.Y); }
   Record(() => Apply(before), () => Apply(after));
  }
  public bool DeleteSelected()
  {
   if (_selected == null || !Children.Contains(_selected)) return false;
   var element = _selected; var index = Children.IndexOf(element);
   ClearSelection();
   void Remove() { Children.Remove(element); if (element == _watermark) _watermark = null; if(element==_timestampWatermark)_timestampWatermark=null; NotifyWatermarksChanged(); }
   void Restore() { Children.Insert(Math.Min(index, Children.Count), element); if (element is WatermarkAnnotation watermark) { if(watermark.Layout==WatermarkLayout.BottomRight)_timestampWatermark=watermark;else _watermark = watermark; } NotifyWatermarksChanged(); }
   Remove(); Record(Restore, Remove); return true;
  }
  private sealed class SelectionOutline : Adorner
  {
   private readonly UIElement _target;
   public SelectionOutline(UIElement canvas, UIElement target) : base(canvas) { _target=target; IsHitTestVisible=false; }
   protected override void OnRender(DrawingContext drawing)
   {
    if (VisualTreeHelper.GetParent(_target) == null) return;
    var bounds=_target.TransformToAncestor(AdornedElement).TransformBounds(VisualTreeHelper.GetDescendantBounds(_target));
    if (bounds.IsEmpty) return;
    bounds.Inflate(4,4);
    drawing.DrawRectangle(null,new Pen(Brushes.DodgerBlue,1){DashStyle=DashStyles.Dash},bounds);
    foreach (var point in new[]{bounds.TopLeft,bounds.TopRight,bounds.BottomLeft,bounds.BottomRight})
     drawing.DrawRectangle(Brushes.White,new Pen(Brushes.DodgerBlue,1),new Rect(point.X-3,point.Y-3,6,6));
   }
  }
 }
}
