using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Views
{
    internal sealed partial class DesktopNoteWindow
    {
        private readonly List<string> taskUndo=new();
        private readonly List<string> taskRedo=new();
        private void SaveTaskUndo()
        {
            taskRedo.Clear();
            taskUndo.Add(JsonSerializer.Serialize(page.Items));
            if(taskUndo.Count>60)taskUndo.RemoveAt(0);
        }
        private void TaskUndo(bool redo)
        {
            var take=redo?taskRedo:taskUndo;
            if(take.Count==0)return;
            (redo?taskUndo:taskRedo).Add(JsonSerializer.Serialize(page.Items));
            page.Items=JsonSerializer.Deserialize<List<ChecklistEntry>>(take[^1])!;
            take.RemoveAt(take.Count-1);DrawTasks();DesktopNotes.Changed();
        }
        private void ConfigureTaskGestures(DockPanel row,TextBox field,ChecklistEntry item)
        {
            field.MouseDoubleClick+=(_,e)=>{field.SelectAll();e.Handled=true;};
            DataObject.AddPastingHandler(field,(_,e)=>{
                var text=e.SourceDataObject.GetData(DataFormats.UnicodeText) as string;
                if(text==null || !text.Contains('\n'))return;
                e.CancelCommand();SaveTaskUndo();
                var lines=text.Replace("\r","").Split('\n').Where(s=>s.Trim().Length>0)
                    .Select(s=>Regex.Replace(s.Trim(),@"^(?:[-*•]|\d+[.)])\s+","")).ToArray();
                if(lines.Length==0)return;
                field.SelectedText=lines[0];
                var index=page.Items.IndexOf(item)+1;
                foreach(var line in lines.Skip(1))page.Items.Insert(index++,new ChecklistEntry{Text=line});
                DrawTasks();DesktopNotes.Changed();
            });
            var drag=new TextBlock{Text="≡",ToolTip="拖曳排序",Padding=new Thickness(5),Cursor=Cursors.SizeAll};
            Point start=default;
            drag.MouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(drag);};
            drag.MouseMove+=(_,e)=>{
                if(e.LeftButton==MouseButtonState.Pressed && (e.GetPosition(drag)-start).Length>SystemParameters.MinimumVerticalDragDistance)
                    DragDrop.DoDragDrop(drag,new DataObject(typeof(ChecklistEntry),item),DragDropEffects.Move);
            };
            row.Drop+=(_,e)=>{
                if(e.Data.GetData(typeof(ChecklistEntry)) is not ChecklistEntry from || from==item || !page.Items.Contains(from))return;
                SaveTaskUndo();int index=page.Items.IndexOf(item);page.Items.Remove(from);page.Items.Insert(index,from);DrawTasks();DesktopNotes.Changed();e.Handled=true;
            };
            DockPanel.SetDock(drag,Dock.Right);row.Children.Add(drag);
        }
    }
}
