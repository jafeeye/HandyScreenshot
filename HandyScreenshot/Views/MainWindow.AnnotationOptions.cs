using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using HandyScreenshot.ViewModels;
using HandyScreenshot.Common;
using HandyScreenshot.Controls;

namespace HandyScreenshot.Views
{
 public partial class MainWindow
 {
  private bool _annotationControlsReady;
  private Color _highlightColor = Colors.Yellow, _textColor = Colors.Red;
  private Color _shapeColor = Colors.Red, _lineColor = Colors.Red;
  private AnnotationTool _shapeTool = AnnotationTool.Rectangle;
  private LineAnnotationStyle _lineStyle = LineAnnotationStyle.Straight;
  private void BuildAnnotationOptions()
  {
   var colors = new[] { "#000000", "#555555", "#A4262C", "#E81123", "#FF8C00", "#FFCC00", "#FFFF00", "#70AD47", "#00B050", "#00B0F0", "#0070C0", "#7030A0",
    "#FFFFFF", "#C0C0C0", "#D99694", "#FF8080", "#F4B183", "#FFE699", "#FFFF99", "#C6E0B4", "#A9D18E", "#9DE3F5", "#8FAADC", "#C9B2D9" };
   foreach (var panel in new[] { PenPalette, HighlighterPalette, TextPalette, ShapePalette, LinePalette, NumberPalette })
    foreach (var hex in colors)
    {
     var color = (Color)ColorConverter.ConvertFromString(hex);
     var button = new Button { Width=13, Height=13, Margin=new Thickness(1), Padding=new Thickness(0),
      Background=new SolidColorBrush(color), BorderBrush=Brushes.Gray, BorderThickness=new Thickness(.5), ToolTip=hex };
     button.Click += (_, _) => {
      if (panel == PenPalette)
      {
       AnnotationBoard.StrokeColor = color;
       PenColorPreview.Background = new SolidColorBrush(color);
       return;
      }
      if (panel == HighlighterPalette) { _highlightColor=color; HighlighterColorPreview.Background=new SolidColorBrush(color); }
      else if (panel == TextPalette) { _textColor=color; TextColorPreview.Background=new SolidColorBrush(color); }
      else if (panel == ShapePalette) { _shapeColor=color; ShapeColorPreview.Background=new SolidColorBrush(color); }
      else if (panel == LinePalette) { _lineColor=color; LineColorPreview.Background=new SolidColorBrush(color); }
      else { AnnotationBoard.MarkerColor=color; NumberColorPreview.Background=new SolidColorBrush(color); RefreshNumberOptions(); }
      SyncAnnotationOptions();
     };
     panel.Children.Add(button);
    }
   foreach (var family in Fonts.SystemFontFamilies.OrderBy(f => f.Source)) TextFontBox.Items.Add(family.Source);
   TextFontBox.SelectedItem="Segoe UI";
   if (TextFontBox.SelectedIndex < 0) TextFontBox.SelectedIndex=0;
   _annotationControlsReady=true;
   AnnotationBoard.MarkerNumberChanged += (_, _) => RefreshNumberOptions();
   AnnotationBoard.MarkerAutoIncrement = NumberModeBox.SelectedIndex == 0;
   foreach (var button in NumberButtons) button.Width=30;
   RefreshNumberOptions();
  }
  private void SyncAnnotationOptions()
  {
   if (!_annotationControlsReady) return;
   var scale = DataContext is MainWindowViewModel vm ? vm.MonitorInfo.ScaleX : 1;
   AnnotationBoard.PixelsPerDipX = 1 / scale;
   AnnotationBoard.PixelsPerDipY = DataContext is MainWindowViewModel monitorVm ? 1 / monitorVm.MonitorInfo.ScaleY : 1;
   AnnotationBoard.PenWidth = PenWidthSlider.Value * scale;
   AnnotationBoard.ShapeSize=ShapeWidthSlider.Value*scale; AnnotationBoard.ShapeColor=_shapeColor;
   AnnotationBoard.ShapeFilled=ShapeFillButton.IsChecked==true;
   AnnotationBoard.LineSize=LineWidthSlider.Value*scale; AnnotationBoard.LineColor=_lineColor;
   AnnotationBoard.LineStyle=_lineStyle;
   AnnotationBoard.HighlighterSize=HighlighterWidthSlider.Value*scale;
   AnnotationBoard.HighlighterColor=_highlightColor;
   AnnotationBoard.HighlighterFreehand=HighlightPenButton.IsChecked==true;
   AnnotationBoard.MosaicStrength=(int)MosaicStrengthSlider.Value;
   AnnotationBoard.MosaicBlur=MosaicBlurButton.IsChecked==true;
   AnnotationBoard.TextFamily=TextFontBox.SelectedItem as string ?? "Segoe UI";
   AnnotationBoard.TextSize=double.Parse((string)((ComboBoxItem)TextSizeBox.SelectedItem).Content)*scale;
   AnnotationBoard.TextColor=_textColor;
   AnnotationBoard.TextBold=TextBoldButton.IsChecked==true; AnnotationBoard.TextItalic=TextItalicButton.IsChecked==true;
   AnnotationBoard.TextOutline=TextOutlineButton.IsChecked==true; AnnotationBoard.TextUnderline=TextUnderlineButton.IsChecked==true;
   AnnotationBoard.TextStrike=TextStrikeButton.IsChecked==true;
   AnnotationBoard.ApplyTextFormatting();
  }
  private void PenWidth_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
  {
   if (!_annotationControlsReady) return;
   PenWidthBox.Text = ((int)e.NewValue).ToString();
   AnnotationBoard.PenWidth = e.NewValue * (DataContext is MainWindowViewModel vm ? vm.MonitorInfo.ScaleX : 1);
  }
  private void PenWidth_Commit(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e) => CommitPenWidth();
  private void CommitPenWidth()
  {
   if (int.TryParse(PenWidthBox.Text, out int width))
    PenWidthSlider.Value = Math.Clamp(width, 1, 64);
   PenWidthBox.Text = ((int)PenWidthSlider.Value).ToString();
  }
  private void PenOpacity_Click(object sender, RoutedEventArgs e)
  {
   var selected = (ToggleButton)sender;
   AnnotationBoard.PenOpacity = double.Parse((string)selected.Tag, System.Globalization.CultureInfo.InvariantCulture);
   foreach (ToggleButton choice in PenOpacityChoices.Children) choice.IsChecked = choice == selected;
  }
  private void AnnotationOption_Changed(object s, RoutedPropertyChangedEventArgs<double> e) => SyncAnnotationOptions();
  private void TextOption_Changed(object s, SelectionChangedEventArgs e) => SyncAnnotationOptions();
  private void TextFormat_Click(object s, RoutedEventArgs e) => SyncAnnotationOptions();
  private void HighlightMode_Click(object s, RoutedEventArgs e)
  {
   HighlightRectangleButton.IsChecked=s==HighlightRectangleButton;
   HighlightPenButton.IsChecked=s==HighlightPenButton; SyncAnnotationOptions();
  }
  private void MosaicMode_Click(object s, RoutedEventArgs e)
  {
   MosaicPixelButton.IsChecked=s==MosaicPixelButton;
   MosaicBlurButton.IsChecked=s==MosaicBlurButton; SyncAnnotationOptions();
  }
  private void ActivateDrawingGroup(AnnotationTool tool)
  {
   EnsureEditing(); AnnotationBoard.Tool=tool; SyncAnnotationOptions();
   _selectedNumberButton?.ClearValue(Control.BackgroundProperty); _selectedNumberButton=null;
   _selectedEmojiButton?.ClearValue(Control.BackgroundProperty); _selectedEmojiButton=null;
  }
  private void ShapeTool_Click(object s, RoutedEventArgs e)
  {
   ActivateDrawingGroup(_shapeTool); ToggleSecondaryRow(ShapeToolRow, ShapeToolButton);
  }
  private void LineTool_Click(object s, RoutedEventArgs e)
  {
   ActivateDrawingGroup(_lineStyle==LineAnnotationStyle.Straight ? AnnotationTool.Line : AnnotationTool.Arrow);
   ToggleSecondaryRow(LineToolRow, LineToolButton);
  }
  private void ShapeMode_Click(object s, RoutedEventArgs e)
  {
   _shapeTool=s==ShapeEllipseButton ? AnnotationTool.Ellipse : AnnotationTool.Rectangle;
   ShapeEllipseButton.IsChecked=_shapeTool==AnnotationTool.Ellipse; ShapeRectangleButton.IsChecked=_shapeTool==AnnotationTool.Rectangle;
   ActivateDrawingGroup(_shapeTool);
  }
  private void ShapeFill_Click(object s, RoutedEventArgs e) => SyncAnnotationOptions();
  private void LineMode_Click(object s, RoutedEventArgs e)
  {
   if (s is not ToggleButton button || !Enum.TryParse(button.Tag as string, out _lineStyle)) return;
   foreach (var option in new[] { StraightLineButton, OpenArrowButton, FilledArrowButton, HollowArrowButton, DoubleArrowButton, DimensionButton }) option.IsChecked=option==button;
   ActivateDrawingGroup(_lineStyle==LineAnnotationStyle.Straight ? AnnotationTool.Line : AnnotationTool.Arrow);
  }
 }
}
