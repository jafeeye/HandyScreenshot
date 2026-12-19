using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HandyScreenshot.Common;

namespace HandyScreenshot.Views
{
 public partial class MainWindow
 {
  private int _committedNumberStart = 1;
  private Button[] NumberButtons => new[] { Number1Button, Number2Button, Number3Button, Number4Button, Number5Button, Number6Button, Number7Button, Number8Button, Number9Button };
  private void RefreshNumberOptions()
  {
   if (!_annotationControlsReady) return;
   NumberNextText.Text = (AnnotationBoard.MarkerAutoIncrement ? "下一個：" : "編號：") + AnnotationBoard.MarkerNumber;
   _selectedNumberButton = null;
   foreach (var button in NumberButtons)
   {
    button.Foreground = new SolidColorBrush(AnnotationBoard.MarkerColor);
    if ((string)button.Tag == AnnotationBoard.MarkerNumber.ToString(CultureInfo.InvariantCulture))
    { button.Background = new SolidColorBrush(Color.FromRgb(45,140,255)); _selectedNumberButton = button; }
    else button.ClearValue(Control.BackgroundProperty);
   }
  }
  private void NumberMode_Changed(object s, SelectionChangedEventArgs e)
  {
   if (!_annotationControlsReady) return;
   AnnotationBoard.MarkerAutoIncrement = NumberModeBox.SelectedIndex == 0;
   RefreshNumberOptions();
  }
  private void CommitNumberStart(bool force = false)
  {
   if (!_annotationControlsReady) return;
   if (int.TryParse(NumberStartBox.Text, out var number))
   {
    number = Math.Clamp(number,1,999);
    if (force || number != _committedNumberStart) AnnotationBoard.MarkerNumber = number;
    _committedNumberStart = number;
   }
   NumberStartBox.Text = _committedNumberStart.ToString(CultureInfo.InvariantCulture);
   RefreshNumberOptions();
  }
  private void NumberStart_Commit(object s, KeyboardFocusChangedEventArgs e) => CommitNumberStart();
  private void NumberStart_KeyDown(object s, KeyEventArgs e)
  {
   if (e.Key == Key.Enter) { CommitNumberStart(true); AnnotationBoard.Focus(); e.Handled=true; }
  }
  private void NumberStep_Click(object s, RoutedEventArgs e)
  {
   if (s is not System.Windows.Controls.Primitives.RepeatButton button) return;
   var start = int.TryParse(NumberStartBox.Text, out var number) ? number : _committedNumberStart;
   NumberStartBox.Text=Math.Clamp(start + int.Parse((string)button.Tag),1,999).ToString(CultureInfo.InvariantCulture);
   CommitNumberStart(true);
  }
 }
}
