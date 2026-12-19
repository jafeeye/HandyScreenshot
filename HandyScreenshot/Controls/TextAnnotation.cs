using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HandyScreenshot.Controls
{
    public sealed class TextAnnotation : Grid
    {
        public TextBox Editor { get; }
        private readonly OutlineText _outline;
        public TextAnnotation()
        {
            Editor = new TextBox { MinWidth = 100, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Padding = new Thickness(3), AcceptsReturn = true };
            _outline = new OutlineText(Editor) { IsHitTestVisible = false };
            Children.Add(_outline); Children.Add(Editor);
            Editor.TextChanged += (_, _) => _outline.InvalidateVisual();
            Editor.SizeChanged += (_, _) => _outline.InvalidateVisual();
        }
        public void Format(string family, double size, Color color, bool bold, bool italic, bool outline, bool underline, bool strike)
        {
            Editor.FontFamily = new FontFamily(family); Editor.FontSize = size;
            Editor.FontWeight = bold ? FontWeights.Bold : FontWeights.Normal; Editor.FontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
            var decorations = new TextDecorationCollection();
            if (underline) decorations.Add(TextDecorations.Underline);
            if (strike) decorations.Add(TextDecorations.Strikethrough);
            Editor.TextDecorations = decorations;
            Editor.Foreground = outline ? Brushes.Transparent : new SolidColorBrush(color);
            _outline.Ink = new SolidColorBrush(color); _outline.Visibility = outline ? Visibility.Visible : Visibility.Collapsed;
            _outline.InvalidateVisual();
        }
        private sealed class OutlineText : FrameworkElement
        {
            private readonly TextBox _editor;
            public Brush Ink { get; set; } = Brushes.Red;
            public OutlineText(TextBox editor) { _editor = editor; }
            protected override void OnRender(DrawingContext drawing)
            {
                if (string.IsNullOrEmpty(_editor.Text)) return;
                var text = new FormattedText(_editor.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(_editor.FontFamily, _editor.FontStyle, _editor.FontWeight, _editor.FontStretch),
                    _editor.FontSize, Ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                text.SetTextDecorations(_editor.TextDecorations);
                drawing.DrawGeometry(null, new Pen(Ink, Math.Max(.7, _editor.FontSize / 22)),
                    text.BuildGeometry(new Point(_editor.Padding.Left, _editor.Padding.Top)));
            }
        }
    }
}
