using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HandyScreenshot.Views;

namespace HandyScreenshot.Helpers
{
    internal sealed class ChecklistEntry
    {
        public string Text { get; set; } = "";
        public string? LinkedNoteId { get; set; }
        public string? LinkedPath { get; set; }
        public bool Done { get; set; }
    }

    internal sealed class NotePage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "便籤";
        public string Type { get; set; } = "note";
        public string Content { get; set; } = "";
        public List<ChecklistEntry> Items { get; set; } = new();
        public double? X { get; set; }
        public double? Y { get; set; }
        public double Width { get; set; } = 380;
        public double Height { get; set; } = 330;
        public bool AlwaysOnTop { get; set; }
        public double? ExpandedX { get; set; }
        public double? ExpandedY { get; set; }
        public bool IsCollapsed { get; set; }
        public bool IsVisible { get; set; } = true;
    }

    internal sealed class Notebook
    {
        public List<NotePage> Papers { get; set; } = new();
        public string? CaptureNoteId { get; set; }
        public Dictionary<string,string> Hotkeys { get; set; } = new();
        public bool ClearDone { get; set; }
        public bool SortDone { get; set; }
        public bool Taskbar { get; set; }
        public bool Snap { get; set; } = true;
        public bool Hover { get; set; } = true;
        public string Theme { get; set; } = "暖黃";
        public double FontSize { get; set; } = 16;
    }

    internal static partial class DesktopNotes
    {
        internal static readonly string Folder = AppContext.GetData("HandyScreenshot.NotebookDirectory") as string ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandyScreenshot", "NativeNotes");
        private static readonly string FileName = Path.Combine(Folder, "notebook.json");
        private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
        private static Notebook? loaded;
        private static readonly Dictionary<string, DesktopNoteWindow> Windows = new();
        private static readonly DispatcherTimer Timer = new();
        private static bool dirty;
        private static bool resumeCapture;

        static DesktopNotes()
        {
            Timer.Interval = TimeSpan.FromMilliseconds(400);
            Timer.Tick += (_, _) => { Timer.Stop(); TrySave(); };
        }

        internal static Notebook Book => loaded ??= Load();

        private static Notebook Load()
        {
            var legacy = Path.Combine(Path.GetDirectoryName(Folder)!, "PaperTodo");
            var input = File.Exists(FileName) ? FileName : Path.Combine(legacy, "data.json");
            if (File.Exists(input))
            {
                var book = JsonSerializer.Deserialize<Notebook>(File.ReadAllText(input), Json) ?? throw new InvalidDataException(input);
                if (book.Papers == null || book.Papers.Any(p => p == null || p.Items == null || string.IsNullOrEmpty(p.Id)) ||
                    book.Papers.Select(p => p.Id).Distinct().Count() != book.Papers.Count) throw new InvalidDataException("便籤資料無效：" + input);
                if (input != FileName) NoteImageImport.FromPreviousNotebook(book, legacy, Folder);
                return book;
            }
            var first = new Notebook();
            var textFile = Path.Combine(legacy, "note.json");
            if (File.Exists(textFile))
            {
                var item = JsonSerializer.Deserialize<ChecklistEntry>(File.ReadAllText(textFile), Json);
                if (item != null && item.Text.Length > 0)
                {
                    var page = new NotePage { Content = item.Text };
                    if (item.Done) { page.Type = "todo"; page.Items.Add(item); }
                    else first.CaptureNoteId = page.Id;
                    first.Papers.Add(page);
                }
            }
            return first;
        }

        internal static void Changed()
        {
            dirty = true;
            Timer.Stop();
            Timer.Start();
        }

        private static void TrySave()
        {
            if (!dirty || loaded == null) return;
            try
            {
                Directory.CreateDirectory(Folder);
                var temp = FileName + ".new";
                File.WriteAllText(temp, JsonSerializer.Serialize(loaded, Json));
                if (File.Exists(FileName)) File.Replace(temp, FileName, FileName + ".bak");
                else File.Move(temp, FileName);
                dirty = false;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "便籤儲存失敗"); }
        }

        internal static void Open(string? text = null)
        {
            try
            {
                resumeCapture |= ScreenshotHelper.SuspendCapture();
                if (text != null)
                {
                    var p = Book.Papers.Find(n => n.Id == Book.CaptureNoteId && n.Type == "note") ?? Add(false);
                    Book.CaptureNoteId = p.Id;
                    var window = Display(p);
                    window.Append(text);
                }
                else
                {
                    if (Book.Papers.Count == 0) Add(false);
                    foreach (var page in Book.Papers) Display(page);
                }
                Changed();
            }
            catch (Exception ex) { Resume(); MessageBox.Show(ex.Message, "無法開啟便籤"); }
        }

        private static NotePage Add(bool todo)
        {
            var kind = todo ? "待辦" : "便籤";
            var p = new NotePage { Type = todo ? "todo" : "note", Title = kind + " " + (Book.Papers.Count + 1) };
            Book.Papers.Add(p); Changed();
            return p;
        }

        internal static void Create(bool todo) => Display(Add(todo));

        internal static DesktopNoteWindow Display(NotePage page)
        {
            if (!Windows.TryGetValue(page.Id, out var w))
            {
                w = new DesktopNoteWindow(page);
                Windows.Add(page.Id, w);
                w.Closed += (_, _) => { Windows.Remove(page.Id); if (Windows.Count == 0) Resume(); };
            }
            page.IsVisible = true;
            w.Show(); w.WindowState = WindowState.Normal; w.Activate();
            return w;
        }

        internal static void CheckFocusAfterInteraction()
        {
            if (!resumeCapture) return;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(() =>
            {
                if(!Windows.Values.Any(w=>w.IsActive) && !Application.Current.Windows.OfType<SettingsWindow>().Any(w=>w.IsActive)) Resume();
            }));
        }

        internal static double NextEdgePosition(DesktopNoteWindow current,double edge,double preferred,double min,double max)
        {
            var occupied=Windows.Values.Where(w=>w!=current && w.IsVisible && w.IsFolded && Math.Abs(w.Left-edge)<8)
                .Select(w=>w.Top).ToArray();
            return Enumerable.Range(0,Math.Max(1,(int)((max-min)/68)+1)).Select(i=>min+i*68)
                .OrderBy(y=>Math.Abs(y-preferred)).FirstOrDefault(y=>occupied.All(top=>Math.Abs(top-y)>=65),min);
        }

        private static void Resume()
        {
            if (resumeCapture) ScreenshotHelper.ResumeCapture();
            resumeCapture = false;
        }

        internal static void Hide(NotePage p)
        {
            p.IsVisible = false;
            if (Windows.TryGetValue(p.Id, out var w)) w.Close();
            Changed();
        }

        internal static void Delete(NotePage p)
        {
            if (MessageBox.Show("刪除「" + p.Title + "」？", "便籤", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            Hide(p); Book.Papers.Remove(p); Changed();
        }

        internal static void ShowMenu()
        {
            try
            {
                var menu = new ContextMenu();
                void Item(string title, Action action)
                {
                    var i = new MenuItem { Header = title }; i.Click += (_, _) => action(); menu.Items.Add(i);
                }
                Item("新增便籤", () => Create(false)); Item("新增待辦", () => Create(true));
                Item("全部折疊", () => FoldAll(true)); Item("全部展開", () => FoldAll(false));
                Item("全部顯示", () => Open()); Item("全部隱藏", () => { foreach (var p in Book.Papers) Hide(p); });
                foreach (var p in Book.Papers) Item(p.Title, () => Display(p));
                Item("便籤設定", () => ((App)Application.Current).OpenSettings(null, "paper"));
                menu.IsOpen = true;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "便籤管理"); }
        }

        internal static void AttachSettings(Window owner, ContentControl host)
        {
            try
            {
                var panel = new StackPanel { Margin = new Thickness(16) };
                void Toggle(string title, bool value, Action<bool> change)
                {
                    var b = new CheckBox { Content = title, IsChecked = value };
                    b.Click += (_, _) => { change(b.IsChecked == true); Changed(); }; panel.Children.Add(b);
                }
                Toggle("折疊時靠齊螢幕邊緣", Book.Snap, v => Book.Snap = v);
                Toggle("滑鼠移到折疊便籤時展開", Book.Hover, v => Book.Hover = v);
                Toggle("勾選後自動移除已完成項目",Book.ClearDone,v=>Book.ClearDone=v);
                Toggle("將已完成項目移到清單底部",Book.SortDone,v=>Book.SortDone=v);
                Toggle("在工作列顯示展開的便籤",Book.Taskbar,v=>{Book.Taskbar=v;foreach(var w in Windows.Values)w.ApplyAppearance();});
                void Refresh() { foreach (var w in Windows.Values) w.ApplyAppearance(); Changed(); }
                panel.Children.Add(new TextBlock { Text = "紙張顏色", Margin = new Thickness(0,12,0,4) });
                var colors = new ComboBox { ItemsSource = new[]{"暖黃","青草","白紙","深色"}, SelectedItem = Book.Theme };
                colors.SelectionChanged += (_, _) => { Book.Theme = colors.SelectedItem.ToString()!; Refresh(); }; panel.Children.Add(colors);
                panel.Children.Add(new TextBlock { Text = "內文字級", Margin = new Thickness(0,12,0,4) });
                var size = new Slider { Minimum=10, Maximum=32, Value=Book.FontSize, TickFrequency=1, IsSnapToTickEnabled=true };
                size.ValueChanged += (_, _) => { Book.FontSize=size.Value; Refresh(); }; panel.Children.Add(size);
                using (var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    var startup="\""+Environment.ProcessPath+"\" --paper-todo";
                    Toggle("登入 Windows 時開啟便籤",Equals(key?.GetValue("HandyScreenshot.NativeNotes"),startup), enabled =>
                    {
                        using var run=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                        if(enabled) run.SetValue("HandyScreenshot.NativeNotes",startup); else run.DeleteValue("HandyScreenshot.NativeNotes",false);
                    });
                }
                panel.Children.Add(new TextBlock { Text="便籤快速鍵",FontWeight=FontWeights.Bold,Margin=new Thickness(0,14,0,4) });
                ShortcutRows(panel);
                host.Content = new ScrollViewer {Content=panel, VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            }
            catch(Exception ex) { host.Content = ex.Message; }
        }

        internal static void Close() { registration?.Dispose(); registration=null; Timer.Stop(); TrySave(); }
    }
}

