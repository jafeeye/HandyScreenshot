using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Controls
{
    public partial class AnnotationCanvas : Canvas
    {
        private readonly Stack<(Action Undo, Action Redo)> _undo = new();
        private readonly Stack<(Action Undo, Action Redo)> _redo = new();
        private WatermarkAnnotation? _watermark;
        private WatermarkAnnotation? _timestampWatermark;
        public event EventHandler? WatermarksChanged;
        public event EventHandler? AnnotationChanged;
        private Point _start;
        private UIElement? _current;
        private Polyline? _stroke;
        private Brush? _mosaicBrush;
        private TextAnnotation? _activeText;
        private int _mosaicStrength = 12;
        private bool _mosaicBlur;
        public double HighlighterSize { get; set; } = 18;
        public Color HighlighterColor { get; set; } = Colors.Yellow;
        public bool HighlighterFreehand { get; set; }
        public int MosaicStrength { get => _mosaicStrength; set { if (_mosaicStrength != value) { _mosaicStrength = value; _mosaicBrush = null; } } }
        public bool MosaicBlur { get => _mosaicBlur; set { if (_mosaicBlur != value) { _mosaicBlur = value; _mosaicBrush = null; } } }
        public string TextFamily { get; set; } = "Segoe UI";
        public double TextSize { get; set; } = 24;
        public Color TextColor { get; set; } = Colors.Red;
        public bool TextBold { get; set; }
        public bool TextItalic { get; set; }
        public bool TextOutline { get; set; }
        public bool TextUnderline { get; set; }
        public bool TextStrike { get; set; }

        public BitmapSource? SourceImage { get; set; }
        public void UpdateSourceImage(BitmapSource source) { SourceImage=source; _mosaicBrush=null; }

        internal void ClearForCaptureReuse()
        {
            Children.Clear();
            _undo.Clear();
            _redo.Clear();
            _watermark = null;
            _timestampWatermark = null;
            _current = null;
            _stroke = null;
            _activeText = null;
            _mosaicBrush = null;
            Tool = AnnotationTool.None;
            WatermarksChanged?.Invoke(this, EventArgs.Empty);
        }

        private AnnotationTool _tool;
        public AnnotationTool Tool { get => _tool; set { if (_tool != value) { ClearSelection(); _tool = value; Cursor = value == AnnotationTool.Select ? Cursors.Arrow : Cursors.Cross; } } }
        public double PixelsPerDipX { get; set; } = 1;
        public double PixelsPerDipY { get; set; } = 1;
        public Color StrokeColor { get; set; } = Colors.Red;
        public double StrokeSize { get; set; } = 3;
        public double? PenWidth { get; set; }
        public double PenOpacity { get; set; } = 1;
        public double ShapeSize { get; set; } = 3;
        public Color ShapeColor { get; set; } = Colors.Red;
        public bool ShapeFilled { get; set; }
        public double LineSize { get; set; } = 3;
        public Color LineColor { get; set; } = Colors.Red;
        public LineAnnotationStyle LineStyle { get; set; } = LineAnnotationStyle.Straight;
        public int MarkerNumber { get; set; } = 1;
        public Color MarkerColor { get; set; } = Colors.Red;
        public bool MarkerAutoIncrement { get; set; }
        public event EventHandler? MarkerNumberChanged;
        public BitmapSource? EmojiSource { get; set; }
        public double EmojiSize { get; set; } = 48;
        public string EmojiName { get; set; } = "Emoji";
        public bool HasWatermark => _watermark != null || _timestampWatermark != null;
        public bool HasTimestampWatermark => _timestampWatermark != null;
        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public AnnotationCanvas()
        {
            Background = Brushes.Transparent;
            ClipToBounds = true;
            Focusable = true;
            PreviewMouseLeftButtonDown += SelectBegin;
            LostMouseCapture += (_, _) => FinishSelectionMove();
            MouseLeftButtonDown += Begin;
            MouseMove += Move;
            MouseLeftButtonUp += End;
        }

        public void Undo()
        {
            if (_undo.Count == 0) return;
            ClearSelection();
            var item = _undo.Pop();
            item.Undo();
            _redo.Push(item);
            AnnotationChanged?.Invoke(this,EventArgs.Empty);
        }

        public void Redo()
        {
            if (_redo.Count == 0) return;
            ClearSelection();
            var item = _redo.Pop();
            item.Redo();
            _undo.Push(item);
            AnnotationChanged?.Invoke(this,EventArgs.Empty);
        }

        public void ClearAll()
        {
            ClearSelection(); Children.Clear();
            _undo.Clear();
            _redo.Clear();
            _watermark = null;
            _timestampWatermark = null; NotifyWatermarksChanged();
            _activeText = null; _mosaicBrush = null;
            AnnotationChanged?.Invoke(this,EventArgs.Empty);
        }

        private void Begin(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject origin)
            {
                for (var parent = origin; parent != null && parent != this; parent = VisualTreeHelper.GetParent(parent))
                    if (parent is TextAnnotation) return;
            }
            if (Tool is AnnotationTool.None or AnnotationTool.Select) return;
            _start = e.GetPosition(this);
            if (Tool == AnnotationTool.Emoji)
            {
                AddEmoji(_start);
                e.Handled = true;
                return;
            }
            if (Tool == AnnotationTool.NumberMarker)
            {
                AddNumberMarker(_start);
                e.Handled = true;
                return;
            }
            if (Tool == AnnotationTool.Text)
            {
                var box = AddText(_start);
                box.Editor.Focus();
                e.Handled = true;
                return;
            }
            CaptureMouse();
            if (Tool == AnnotationTool.Highlighter && !HighlighterFreehand)
            {
                _current = new Rectangle { Fill = new SolidColorBrush(HighlighterColor), Opacity = .35 };
                SetLeft(_current, _start.X); SetTop(_current, _start.Y);
                Children.Add(_current); _redo.Clear(); e.Handled = true; return;
            }
            if (Tool is AnnotationTool.Pen or AnnotationTool.Highlighter or AnnotationTool.Mosaic)
            {
                _stroke = new Polyline
                {
                    Stroke = Tool == AnnotationTool.Mosaic ? _mosaicBrush ??= CreateMosaicBrush() : new SolidColorBrush(Tool == AnnotationTool.Highlighter ? HighlighterColor : StrokeColor),
                    StrokeThickness = Tool == AnnotationTool.Mosaic ? Math.Max(12, StrokeSize * 4) : Tool == AnnotationTool.Highlighter ? HighlighterSize : PenWidth ?? StrokeSize,
                    Opacity = Tool == AnnotationTool.Highlighter ? .35 : Tool == AnnotationTool.Pen ? PenOpacity : 1,
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                };
                _stroke.Points.Add(_start);
                _stroke.Points.Add(_start + new Vector(.01, 0));
                _current = _stroke;
                Children.Add(_stroke);
            }
            else if (Tool != AnnotationTool.Eraser)
            {
                _current = CreateShape(); Children.Add(_current);
            }
            _redo.Clear();
            e.Handled = true;
        }

        private void Move(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(this);
            if (Tool == AnnotationTool.Select) { MoveSelection(p); return; }
            if (Tool == AnnotationTool.Eraser)
            {
                var hit = InputHitTest(p) as DependencyObject;
                // Number markers contain an ellipse and text. Erase the whole
                // annotation by walking up to the canvas's direct child.
                while (hit != null && hit != this && VisualTreeHelper.GetParent(hit) != this)
                    hit = VisualTreeHelper.GetParent(hit);
                if (hit is UIElement element && element != this && Children.Contains(element))
                {
                    var index = Children.IndexOf(element);
                    Children.Remove(element);
                    Record(() => Children.Insert(Math.Min(index, Children.Count), element), () => Children.Remove(element));
                }
                return;
            }
            if (_stroke != null) { _stroke.Points.Add(p); return; }
            if (_current is Shape shape) UpdateShape(shape, p);
        }

        private void End(object sender, MouseButtonEventArgs e)
        {
            if (Tool == AnnotationTool.Select) { FinishSelectionMove(); ReleaseMouseCapture(); e.Handled = true; return; }
            ReleaseMouseCapture();
            if (_current != null) RememberAdded(_current);
            _current = null; _stroke = null;
        }

        private UIElement CreateShape()
        {
            Shape shape = Tool switch
            {
                AnnotationTool.Rectangle => new Rectangle(),
                AnnotationTool.Ellipse => new Ellipse(),
                _ => new LineAnnotation(Tool == AnnotationTool.Arrow && LineStyle == LineAnnotationStyle.Straight ? LineAnnotationStyle.OpenArrow : LineStyle)
            };
            if (shape is LineAnnotation line)
            {
                shape.Stroke = new SolidColorBrush(LineColor); shape.StrokeThickness = LineSize;
                shape.Fill = line.LineStyle is LineAnnotationStyle.FilledArrow or LineAnnotationStyle.DoubleArrow or LineAnnotationStyle.Dimension ? shape.Stroke : null;
                line.PixelsPerDipX = PixelsPerDipX; line.PixelsPerDipY = PixelsPerDipY;
                line.Start = _start; line.End = _start;
            }
            else
            {
                shape.Stroke = new SolidColorBrush(ShapeColor); shape.StrokeThickness = ShapeSize;
                shape.Fill = ShapeFilled ? shape.Stroke : null;
            }
            return shape;
        }

        private void UpdateShape(Shape shape, Point p)
        {
            if (shape is LineAnnotation line)
            {
                line.End = p;
                return;
            }
            SetLeft(shape, Math.Min(_start.X, p.X)); SetTop(shape, Math.Min(_start.Y, p.Y));
            shape.Width = Math.Abs(p.X - _start.X); shape.Height = Math.Abs(p.Y - _start.Y);
            if (Tool == AnnotationTool.Highlighter) shape.Height = Math.Max(HighlighterSize, shape.Height);
        }

        private void Add(UIElement element)
        {
            Children.Add(element); RememberAdded(element);
        }
        public TextAnnotation AddText(Point point)
        {
            var text = new TextAnnotation(); SetLeft(text, point.X); SetTop(text, point.Y);
            text.Editor.GotKeyboardFocus += (_, _) => _activeText = text;
            text.Editor.TextChanged += (_, _) => AnnotationChanged?.Invoke(this,EventArgs.Empty);
            Add(text); _activeText = text; ApplyTextFormatting(); return text;
        }
        public void ApplyTextFormatting()
        {
            if (_activeText != null && Children.Contains(_activeText))
            { _activeText.Format(TextFamily, TextSize, TextColor, TextBold, TextItalic, TextOutline, TextUnderline, TextStrike); AnnotationChanged?.Invoke(this,EventArgs.Empty); }
        }

        private void Record(Action undo, Action redo) { _undo.Push((undo, redo)); _redo.Clear(); AnnotationChanged?.Invoke(this,EventArgs.Empty); }
        private void RememberAdded(UIElement element)
        {
            var index = Children.IndexOf(element);
            Record(() => Children.Remove(element), () => Children.Insert(Math.Min(index, Children.Count), element));
        }

        public void AddEmoji(Point position)
        {
            if (EmojiSource == null) return;
            var size = Math.Min(EmojiSize, Math.Min(ActualWidth, ActualHeight));
            if (size <= 0) return;
            var stamp = new Image { Source = EmojiSource, Width = size, Height = size, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(stamp, BitmapScalingMode.HighQuality);
            System.Windows.Automation.AutomationProperties.SetName(stamp, EmojiName);
            SetLeft(stamp, Math.Clamp(position.X - size / 2, 0, Math.Max(0, ActualWidth - size)));
            SetTop(stamp, Math.Clamp(position.Y - size / 2, 0, Math.Max(0, ActualHeight - size)));
            Add(stamp);
        }

        public void SetWatermark(string text, double angle, double fontSize, double opacity, WatermarkLayout layout = WatermarkLayout.Center)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("請輸入浮水印文字。");
            if (!double.IsFinite(angle) || !double.IsFinite(fontSize) || !double.IsFinite(opacity) || fontSize <= 0 || opacity < 0 || opacity > 1)
                throw new ArgumentException("浮水印參數無效。");
            var watermark = new WatermarkAnnotation(text.Trim(), angle, fontSize, opacity, layout) { Width = ActualWidth, Height = ActualHeight };
            var timestamp=layout==WatermarkLayout.BottomRight;
            Panel.SetZIndex(watermark, timestamp ? 1001 : 1000);
            ChangeWatermark(watermark,timestamp);
        }

        public void RemoveTimestampWatermark() { if(_timestampWatermark!=null)ChangeWatermark(null,true); }
        public void RemoveSimpleWatermark() { if(_watermark!=null)ChangeWatermark(null); }
        public void RemoveWatermark()
        {
            if(!HasWatermark)return;
            var previous=_watermark;var stamp=_timestampWatermark;
            void Apply(bool restore)
            {
                if(_watermark!=null)Children.Remove(_watermark);
                if(_timestampWatermark!=null)Children.Remove(_timestampWatermark);
                _watermark=restore ? previous : null;_timestampWatermark=restore ? stamp : null;
                if(_watermark!=null)Children.Add(_watermark);
                if(_timestampWatermark!=null)Children.Add(_timestampWatermark);
                NotifyWatermarksChanged();
            }
            Apply(false);Record(()=>Apply(true),()=>Apply(false));
        }
        private void NotifyWatermarksChanged() => WatermarksChanged?.Invoke(this,EventArgs.Empty);
        private void ChangeWatermark(WatermarkAnnotation? replacement,bool timestamp=false)
        {
            var previous = timestamp ? _timestampWatermark : _watermark;
            void Apply(WatermarkAnnotation? value)
            {
                var current=timestamp ? _timestampWatermark : _watermark;
                if (current != null) Children.Remove(current);
                if(timestamp)_timestampWatermark=value;else _watermark = value;
                if (value != null) Children.Add(value);
                NotifyWatermarksChanged();
            }
            Apply(replacement);
            Record(() => Apply(previous), () => Apply(replacement));
        }

        private void AddNumberMarker(Point position)
        {
            if (MarkerNumber < 1 || MarkerNumber > 999) return;
            var number = MarkerNumber;
            var next = MarkerAutoIncrement ? Math.Min(999, number + 1) : number;
            var diameter = Math.Min(Math.Max(28, StrokeSize * 8 + 12), Math.Min(ActualWidth, ActualHeight));
            if (diameter <= 0) return;
            var color = new SolidColorBrush(MarkerColor);
            var marker = new Grid { Width = diameter, Height = diameter };
            marker.Children.Add(new Ellipse
            {
                Stroke = color, StrokeThickness = Math.Min(StrokeSize, diameter / 8), Fill = Brushes.White
            });
            marker.Children.Add(new TextBlock
            {
                Text = number.ToString(CultureInfo.InvariantCulture),
                Foreground = color, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold,
                FontSize = diameter * Math.Min(.52, .95 / number.ToString(CultureInfo.InvariantCulture).Length), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            });
            System.Windows.Automation.AutomationProperties.SetName(marker, $"圓框標註 {MarkerNumber}");
            SetLeft(marker, Math.Clamp(position.X - diameter / 2, 0, Math.Max(0, ActualWidth - diameter)));
            SetTop(marker, Math.Clamp(position.Y - diameter / 2, 0, Math.Max(0, ActualHeight - diameter)));
            var index = Children.Count;
            void SetNext(int value) { MarkerNumber = value; MarkerNumberChanged?.Invoke(this, EventArgs.Empty); }
            Children.Add(marker); SetNext(next);
            Record(() => { Children.Remove(marker); SetNext(number); }, () => { Children.Insert(Math.Min(index, Children.Count), marker); SetNext(next); });
        }

        private Brush CreateMosaicBrush()
        {
            if (SourceImage is not BitmapSource source) return Brushes.Transparent;
            var bitmap = ObscureImageHelper.Create(source, MosaicStrength, MosaicBlur);
            var brush = new ImageBrush(bitmap)
            {
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, Width, Height),
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top
            };
            brush.Freeze();
            return brush;
        }
    }
}
