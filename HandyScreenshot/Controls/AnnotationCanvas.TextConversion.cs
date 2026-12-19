using System;

namespace HandyScreenshot.Controls
{
 public partial class AnnotationCanvas
 {
  public (string Text, Action<string> Apply)? GetTextConversionTarget()
  {
   var annotation = _selected as TextAnnotation ?? (Tool == HandyScreenshot.Common.AnnotationTool.Text ? _activeText : null);
   if (annotation == null || !Children.Contains(annotation)) return null;
   var editor = annotation.Editor;
   var before = editor.Text;
   int start = editor.SelectionLength > 0 ? editor.SelectionStart : 0;
   int length = editor.SelectionLength > 0 ? editor.SelectionLength : before.Length;
   return (before.Substring(start, length), converted => {
    var after = before.Substring(0, start) + converted + before.Substring(start + length);
    editor.Text = after;
    Record(() => editor.Text = before, () => editor.Text = after);
   });
  }
 }
}
