using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HandyScreenshot.Common;

namespace HandyScreenshot.Helpers
{
    internal static partial class DesktopNotes
    {
        private static IDisposable? registration;
        private static readonly Dictionary<string, Action> Commands = new()
        {
            ["顯示全部便籤"] = () => Open(),
            ["隱藏全部便籤"] = HideAll,
            ["新增便籤"] = () => Create(false),
            ["新增待辦"] = () => Create(true),
            ["折疊全部便籤"] = () => FoldAll(true),
            ["展開全部便籤"] = () => FoldAll(false)
        };

        internal static void InitializeShortcuts()
        {
            if (!System.IO.File.Exists(FileName)) return;
            try { Register(Book.Hotkeys); }
            catch (Exception ex) { MessageBox.Show(ex.Message,"便籤快速鍵"); }
        }

        private static void Register(Dictionary<string, string> settings)
        {
            registration = GlobalHotKey.Start(register =>
            {
                foreach(var entry in settings)
                    if(Commands.TryGetValue(entry.Key,out var action) && HotkeyBinding.TryParse(entry.Value,out var key))
                        register(key.Modifiers,key.Key,action);
            });
        }

        private static void ShortcutRows(Panel panel)
        {
            foreach(var command in Commands.Keys)
            {
                var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
                var label=new TextBlock{Text=command,Width=150,VerticalAlignment=VerticalAlignment.Center};
                var box=new TextBox{IsReadOnly=true,Text=Book.Hotkeys.GetValueOrDefault(command,"未設定")};
                void Set(string? value)
                {
                    var former=new Dictionary<string,string>(Book.Hotkeys);
                    var updated=new Dictionary<string,string>(former);
                    if(value == null) updated.Remove(command); else updated[command]=value;
                    if(updated.Values.Distinct().Count()!=updated.Count){ MessageBox.Show("便籤快速鍵重複");return; }
                    registration?.Dispose();registration=null;
                    try {Register(updated);Book.Hotkeys=updated;box.Text=value??"未設定";Changed();}
                    catch(Exception ex){Register(former);MessageBox.Show(ex.Message,"快速鍵已被使用");}
                }
                box.PreviewKeyDown+=(_,e)=>{
                    e.Handled=true;var key=e.Key==Key.System?e.SystemKey:e.Key;
                    if(HotkeyBinding.IsValid(Keyboard.Modifiers,key))Set(new HotkeyBinding(Keyboard.Modifiers,key).ToString());
                };
                var clear=new Button{Content="清除",Margin=new Thickness(4,0,0,0)};clear.Click+=(_,_)=>Set(null);
                DockPanel.SetDock(clear,Dock.Right);line.Children.Add(clear);line.Children.Add(label);line.Children.Add(box);panel.Children.Add(line);
            }
        }

        private static void HideAll(){foreach(var p in Book.Papers)Hide(p);}
        private static void FoldAll(bool collapse)
        {
            foreach(var p in Book.Papers.Where(n=>n.IsVisible)) Display(p).Fold(collapse);
        }
    }
}
