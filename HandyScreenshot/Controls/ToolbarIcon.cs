using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace HandyScreenshot.Controls
{
    // Small vector glyphs keep the reference toolbar's outline style at any DPI.
    public sealed class ToolbarIcon : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string),
            typeof(ToolbarIcon), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(ToolbarIcon),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
        public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

        public ToolbarIcon() { Width = 20; Height = 20; IsHitTestVisible = false; }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            drawing.PushTransform(new ScaleTransform(ActualWidth / 24, ActualHeight / 24));
            var pen = new Pen(Foreground, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            void Outline(string path) => drawing.DrawGeometry(null, pen, Geometry.Parse(path));
            void Filled(string path) => drawing.DrawGeometry(Foreground, null, Geometry.Parse(path));
            void Label(string text, double size, double x, double y)
            {
                drawing.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), size, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip), new Point(x, y));
            }
            switch (Kind)
            {
                case "Pen":
                    Outline("M4,16 L15,5 L20,10 L9,21 L3,22 Z M13,7 L18,12 M4,16 L9,21 M16,4 L18,2 L23,7 L21,9"); break;
                case "Highlighter":
                    Outline("M4,14 L14,4 L20,10 L10,20 Z M4,14 L10,20 M14,4 L17,1 M20,10 L23,7 M5,18 L2,21 L8,21 L10,19"); break;
                case "Line": Outline("M4,20 L20,4"); break;
                case "Select": Outline("M4,3 L21,11 L13,13 L10,21 Z"); break;
                case "CursorVisible": Outline("M4,2 L19,10 L12,12 L9,20 Z M14,15 L18,21 M19,3 L22,3 M21,5 L21,1"); break;
                case "DesktopIcons": Outline("M2,3 L22,3 L22,18 L2,18 Z M8,22 L16,22 M12,18 L12,22 M5,6 L8,6 L8,9 L5,9 Z M5,12 L8,12 L8,15 L5,15 Z M12,6 L15,6 L15,9 L12,9 Z"); break;
                case "Dimension": Outline("M3,5 L3,19 M21,5 L21,19 M4,12 L20,12 M8,8 L4,12 L8,16 M16,8 L20,12 L16,16"); break;
                case "Shapes": Outline("M3,4 L17,4 L17,13 L3,13 Z"); drawing.DrawEllipse(new SolidColorBrush(Color.FromRgb(34,35,39)), pen, new Point(17,16), 5,4); break;
                case "Lines": Outline("M3,19 L9,12 L13,15 L21,4 M16,5 L21,4 L21,9"); break;
                case "StraightLine": Outline("M3,12 L21,12"); break;
                case "OpenArrow": Outline("M3,12 L21,12 M15,8 L21,12 L15,16"); break;
                case "FilledArrow": Outline("M3,12 L15,12"); Filled("M14,8 L22,12 L14,16 Z"); break;
                case "HollowArrow": Outline("M3,12 L14,12 M14,8 L22,12 L14,16 Z"); break;
                case "DoubleArrow": Outline("M8,12 L16,12"); Filled("M9,8 L2,12 L9,16 Z M15,8 L22,12 L15,16 Z"); break;
                case "ShapeFill": drawing.DrawRectangle(Foreground, pen, new Rect(5,5,14,14)); break;
                case "Arrow": Outline("M4,20 L20,4 M13,4 L20,4 L20,11"); break;
                case "Rectangle": Outline("M3,5 L21,5 L21,19 L3,19 Z"); break;
                case "RoundedFrame":
                    drawing.DrawRoundedRectangle(null,new Pen(Foreground,1.5){DashStyle=DashStyles.Dash},new Rect(3,3,18,18),5,5); break;
                case "Ellipse": drawing.DrawEllipse(null, pen, new Point(12,12), 9,7); break;
                case "Text": Outline("M4,4 L20,4 M12,4 L12,21"); break;
                case "Emoji":
                    drawing.DrawEllipse(null, pen, new Point(12,12),9,9);
                    drawing.DrawEllipse(Foreground,null,new Point(9,9),1,1);
                    drawing.DrawEllipse(Foreground,null,new Point(15,9),1,1);
                    Outline("M7,14 C9,19 15,19 17,14"); break;
                case "Watermark": Outline("M12,2 C10,6 4,11 4,15 C4,24 20,24 20,15 C20,11 14,6 12,2 Z M7,15 C7,18 9,20 12,20"); break;
                case "Number": Outline("M4,3 L20,3 L20,21 L4,21 Z M10,9 L12,7 L12,17 M9,17 L15,17"); break;
                case "Mosaic":
                    Outline("M3,3 L21,3 L21,21 L3,21 Z");
                    drawing.DrawRectangle(Foreground,null,new Rect(3,3,9,9));
                    drawing.DrawRectangle(Foreground,null,new Rect(12,12,9,9)); break;
                case "Eraser":
                    Outline("M3,14 L13,4 L22,13 L14,21 L10,21 Z M8,9 L17,18 M14,21 L22,21");
                    Filled("M3,14 L8,9 L17,18 L14,21 L10,21 Z"); break;
                case "Undo": Filled("M3,10 L11,3 L11,7 C19,7 23,12 21,20 C20,14 16,12 11,12 L11,16 Z"); break;
                case "Redo": Filled("M21,10 L13,3 L13,7 C5,7 1,12 3,20 C4,14 8,12 13,12 L13,16 Z"); break;
                case "Pin":
                    Filled("M14,2 L22,10 L19,11 L15,15 L14,19 L10,15 L3,22 L2,21 L9,14 L5,10 L9,9 L13,5 Z"); break;
                case "Ocr":
                    Outline("M8,3 L4,3 L4,7 M16,3 L20,3 L20,7 M4,17 L4,21 L8,21 M20,17 L20,21 L16,21 M8,8 L16,8 M8,12 L16,12 M8,16 L13,16"); break;
                case "Gif":
                    Outline("M2,5 L22,5 L22,19 L2,19 Z"); Label("GIF",8,5,6.5); break;
                case "Ruler":
                    Outline("M2,6 L22,6 L22,19 L2,19 Z M6,6 L6,13 M10,6 L10,10 M14,6 L14,13 M18,6 L18,10"); break;
                case "Clock": drawing.DrawEllipse(null,pen,new Point(12,12),9,9); Outline("M12,6 L12,12 L17,15"); break;
                case "Whiteboard": Outline("M2,3 L22,3 L22,18 L2,18 Z M7,22 L12,18 L17,22 M5,13 L9,9 L13,12 L19,6"); break;
                case "PaperNote": Outline("M3,3 L21,3 L21,15 L15,21 L3,21 Z M15,21 L15,15 L21,15 M7,8 L17,8 M7,12 L14,12"); break;
                case "BoardGrid": Outline("M2,4 L22,4 L22,20 L2,20 Z M7,4 L7,20 M12,4 L12,20 M17,4 L17,20 M2,9 L22,9 M2,14 L22,14"); break;
                case "BoardImage": Outline("M2,3 L22,3 L22,21 L2,21 Z M3,18 L9,11 L14,16 L18,12 L22,17");drawing.DrawEllipse(null,pen,new Point(16,8),2,2);break;
                case "MindMap": Outline("M2,8 L10,8 L10,16 L2,16 Z M17,2 L23,2 L23,8 L17,8 Z M17,16 L23,16 L23,22 L17,22 Z M10,12 L14,12 L14,5 L17,5 M14,12 L14,19 L17,19");break;
                case "MindChild": Outline("M2,8 L10,8 L10,16 L2,16 Z M10,12 L17,12 M17,8 L23,8 L23,16 L17,16 Z M18,3 L22,3 M20,1 L20,5");break;
                case "BoardClear": Outline("M4,6 L20,6 M9,3 L15,3 M6,6 L7,22 L17,22 L18,6 M10,10 L10,18 M14,10 L14,18");break;
                case "BoardFit": Outline("M3,9 L3,3 L9,3 M15,3 L21,3 L21,9 M21,15 L21,21 L15,21 M9,21 L3,21 L3,15");break;
                case "ZoomOut":drawing.DrawEllipse(null,pen,new Point(10,10),7,7);Outline("M15,15 L22,22 M6,10 L14,10");break;
                case "BoardHand":Outline("M6,12 L6,5 C6,2 9,2 9,5 L9,11 L9,3 C9,0 12,0 12,3 L12,11 L12,4 C12,1 15,1 15,4 L15,12 L15,7 C15,4 18,4 18,7 L18,17 C18,23 8,24 5,18 L2,13 C1,10 4,9 6,12 Z");break;
                case "KeyboardState": Outline("M2,5 L22,5 L22,19 L2,19 Z M5,9 L7,9 M10,9 L12,9 M15,9 L17,9 M19,9 L20,9 M5,12 L7,12 M10,12 L12,12 M15,12 L19,12 M7,16 L17,16"); break;
                case "TextConversion": Label("简", 11, 1, 0); Label("繁", 11, 10, 10); Outline("M14,4 L21,4 L18,1 M10,20 L3,20 L6,23"); break;
                case "Countdown":
                    Outline("M8,3 L16,3 M12,3 L12,6 M6,7 L4,5 M18,7 L20,5 M12,8 L12,13 L16,16");
                    drawing.DrawEllipse(null, pen, new Point(12,14), 8, 8); break;
                case "ScreenAnnotation": Outline("M3,3 L21,3 L21,17 L3,17 Z M8,21 L16,21 M12,17 L12,21 M6,13 L9,12 L17,5 L19,7 L11,14 L7,15 Z"); break;
                case "TimestampWatermark": Outline("M3,4 L21,4 L21,21 L3,21 Z M3,9 L21,9 M7,2 L7,6 M17,2 L17,6 M8,12 L8,15 L11,17"); drawing.DrawEllipse(null,pen,new Point(9,16),5,5); break;
                case "WindowsVersion": Outline("M2,5 L21,2 L21,22 L2,19 Z M11,4 L11,20 M2,12 L21,12"); break;
                case "Toolbox":
                    Outline("M3,8 L21,8 L21,21 L3,21 Z M8,8 L8,4 L16,4 L16,8 M3,13 L21,13 M9,12 L15,12 L15,16 L9,16 Z"); break;
                case "FloatToolbar": Outline("M13,4 L3,4 L3,21 L20,21 L20,11 M9,15 L22,2 M15,2 L22,2 L22,9 M6,18 L9,18"); break;
                case "DockToolbar": Outline("M3,4 L21,4 L21,21 L3,21 Z M3,9 L21,9 M12,11 L12,18 M8,14 L12,18 L16,14"); break;
                case "QrCode":
                    Outline("M2,2 L9,2 L9,9 L2,9 Z M15,2 L22,2 L22,9 L15,9 Z M2,15 L9,15 L9,22 L2,22 Z M14,14 L18,14 L18,18 L22,18 L22,22 L15,22 L15,18 M22,13 L22,15");
                    Filled("M4,4 L7,4 L7,7 L4,7 Z M17,4 L20,4 L20,7 L17,7 Z M4,17 L7,17 L7,20 L4,20 Z"); break;
                case "Magnifier":
                    drawing.DrawEllipse(null, pen, new Point(10,10), 7,7); Outline("M15,15 L22,22 M7,10 L13,10 M10,7 L10,13"); break;
                case "ColorPicker":
                    Outline("M7,14 L16,5 L20,9 L11,18 L5,21 L3,19 Z M13,4 L21,12 M17,4 L19,2 L23,6 L21,8 M7,14 L11,18"); break;
                case "Explorer": Outline("M2,6 L9,6 L12,9 L22,9 L20,21 L2,21 Z M2,11 L20,11"); break;
                case "AutoSave":
                    Outline("M3,3 L18,3 L21,6 L21,21 L3,21 Z M7,3 L7,9 L16,9 L16,3 M8,19 L8,13 M12,15 L16,19 L20,15 M16,12 L16,19"); break;
                case "Save":
                    Outline("M3,3 L18,3 L21,6 L21,21 L3,21 Z M7,3 L7,9 L16,9 L16,3 M7,21 L7,14 L17,14 L17,21");
                    Filled("M13,4 L15,4 L15,8 L13,8 Z"); break;
                case "Copy": Outline("M7,7 L21,7 L21,22 L7,22 Z M3,17 L3,3 L17,3"); break;
                case "Finish": Outline("M3,12 L9,18 L21,5"); break;
                case "Cancel": Outline("M5,5 L19,19 M19,5 L5,19"); break;
            }
            drawing.Pop();
        }
    }
}
