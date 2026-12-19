using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HandyScreenshot.Helpers;

namespace HandyScreenshot.Views
{
    internal sealed partial class DesktopNoteWindow
    {
        private void AttachTaskActions(DockPanel row, ChecklistEntry item)
        {
            var menu=new ContextMenu();
            void ActionItem(ItemsControl parent,string label,Action action)
            {
                var entry=new MenuItem{Header=label};entry.Click+=(_,_)=>action();parent.Items.Add(entry);
            }
            var link=new MenuItem{Header="連結其他便籤"};
            foreach(var candidate in DesktopNotes.Book.Papers.Where(x=>x!=page))
                ActionItem(link,candidate.Title,()=>{item.LinkedNoteId=candidate.Id;item.LinkedPath=null;DrawTasks();DesktopNotes.Changed();});
            menu.Items.Add(link);
            ActionItem(menu,"解除連結",()=>{item.LinkedNoteId=null;item.LinkedPath=null;DrawTasks();DesktopNotes.Changed();});
            row.ContextMenu=menu;
            row.AllowDrop=true;
            row.Drop+=(_,e)=>{
                if(e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length>0){
                    e.Handled=true;item.LinkedPath=paths[0];item.LinkedNoteId=null;
                    if(string.IsNullOrWhiteSpace(item.Text))item.Text=Path.GetFileName(paths[0]);
                    DrawTasks();DesktopNotes.Changed();
                }
            };
            if(item.LinkedNoteId==null && item.LinkedPath==null)return;
            var open=new Button{Content="↗",ToolTip=item.LinkedPath??"開啟連結的便籤"};DockPanel.SetDock(open,Dock.Right);
            open.Click+=(_,_)=>{
                try{
                    if(item.LinkedPath is string file && (File.Exists(file)||Directory.Exists(file)))
                        Process.Start(new ProcessStartInfo(file){UseShellExecute=true})?.Dispose();
                    else if(DesktopNotes.Book.Papers.Find(x=>x.Id==item.LinkedNoteId) is {} target)DesktopNotes.Display(target);
                    else MessageBox.Show(this,"找不到連結的項目。","待辦");
                }catch(Exception ex){MessageBox.Show(this,ex.Message,"待辦");}
            };
            row.Children.Add(open);
        }

        private async void RunScript(string script)
        {
            if(MessageBox.Show(this,"執行這張便籤中的 PowerShell 指令？","執行腳本",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".ps1");
            try
            {
                await File.WriteAllTextAsync(file,script,new System.Text.UTF8Encoding(true));
                var info=new ProcessStartInfo("powershell.exe"){UseShellExecute=false};
                info.ArgumentList.Add("-NoProfile");info.ArgumentList.Add("-File");info.ArgumentList.Add(file);
                using var process=Process.Start(info);
                if(process!=null)await process.WaitForExitAsync();
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"腳本執行失敗");}
            finally{if(File.Exists(file))File.Delete(file);}
        }

        private async void EditExternally()
        {
            var dir=Path.Combine(DesktopNotes.Folder,"external");
            var file=Path.Combine(dir,Guid.NewGuid().ToString("N")+".md");
            try
            {
                Directory.CreateDirectory(dir);
                var original=editor.Text;
                await File.WriteAllTextAsync(file,original);
                var info=new ProcessStartInfo("notepad.exe"){UseShellExecute=false};
                info.ArgumentList.Add(file);
                using var process=Process.Start(info);
                if(process==null)return;
                await process.WaitForExitAsync();
                var revised=await File.ReadAllTextAsync(file);
                if(revised==original)return;
                if(!IsLoaded || editor.Text!=original)
                {
                    var copy=new NotePage{Title=page.Title+"（外部編輯）",Content=revised};
                    DesktopNotes.Book.Papers.Add(copy);
                    DesktopNotes.Display(copy);
                }
                else {editor.Text=revised;if(preview)Render();}
                DesktopNotes.Changed();
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"外部編輯");}
        }
    }
}
