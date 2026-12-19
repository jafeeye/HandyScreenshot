using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HandyScreenshot.Helpers;
using Microsoft.Win32;

namespace HandyScreenshot.Views
{
    internal sealed partial class DesktopNoteWindow : Window
    {
        private readonly NotePage page;
        private readonly DockPanel shell = new();
        private readonly TextBox name = new();
        private readonly TextBox editor = new() { AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8) };
        private readonly StackPanel tasks = new();
        private readonly ContentControl body = new();
        private readonly Button fold;
        private readonly ScrollViewer checklist;
        private bool folded;
        private bool ready;
        private bool preview;
        internal bool IsFolded => folded;

        public DesktopNoteWindow(NotePage p)
        {
            page = p;
            Title = p.Title;
            WindowStyle = WindowStyle.ToolWindow;
            ShowInTaskbar = false;
            Width = Math.Clamp(p.Width, 240, 1600); Height = Math.Clamp(p.Height, 150, 1200);
            if (p.X.HasValue && p.Y.HasValue)
            {
                Left = Math.Clamp(p.X.Value, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80);
                Top = Math.Clamp(p.Y.Value, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40);
            }
            Topmost = p.AlwaysOnTop;
            var bar = new DockPanel { Margin = new Thickness(3) };
            DockPanel.SetDock(bar, Dock.Top); shell.Children.Add(bar);
            Button ActionButton(string label, string tip, Action action)
            {
                var b = new Button {Content=label, ToolTip=tip, Padding=new Thickness(5,1,5,1), Margin=new Thickness(1)};
                b.Click += (_,_)=>action();
                DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);return b;
            }
            ActionButton("⋯","便籤操作",Menu);
            fold = ActionButton("▴","折疊或展開",()=>Fold(!folded));
            ActionButton("釘","切換置頂",()=> { Topmost=!Topmost; page.AlwaysOnTop=Topmost;DesktopNotes.Changed(); });
            name.Text=p.Title;name.VerticalContentAlignment=VerticalAlignment.Center;name.BorderThickness=new Thickness(0);
            name.TextChanged+=(_,_)=>{Title=page.Title=name.Text;DesktopNotes.Changed();};bar.Children.Add(name);
            shell.Children.Add(body);Content=shell;
            editor.Text=p.Content;
            editor.TextChanged+=(_,_)=>{page.Content=editor.Text;DesktopNotes.Changed();};
            checklist=new ScrollViewer {Content=tasks,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            if(p.Type=="todo") { DrawTasks();body.Content=checklist; }
            else body.Content=editor;
            ApplyAppearance();
            MouseEnter+=(_,_)=> {if(folded && DesktopNotes.Book.Hover) Fold(false);};
            Deactivated+=(_,_)=>DesktopNotes.CheckFocusAfterInteraction();
            LocationChanged+=(_,_)=>Remember();
            SizeChanged+=(_,_)=>Remember();
            PreviewKeyDown+=(_,e)=>{
                if(page.Type=="todo" && Keyboard.Modifiers==ModifierKeys.Control && (e.Key==Key.Z || e.Key==Key.Y))
                {
                    if(Keyboard.FocusedElement is TextBox field && (e.Key==Key.Z?field.CanUndo:field.CanRedo))return;
                    TaskUndo(e.Key==Key.Y);e.Handled=true;
                }
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.V && page.Type=="note" && Clipboard.ContainsImage())
                {e.Handled=true; ImportImage(()=>Clipboard.GetImage());}
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.Enter && page.Type=="note")
                {e.Handled=true; TogglePreview();}
            };
            AllowDrop=true;
            PreviewDragOver+=(_,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
            Drop+=(_,e)=>{if(page.Type=="note" && e.Data.GetData(DataFormats.FileDrop) is string[] files)
                foreach(var file in files) ImportImage(()=>LoadBitmap(file));};
            Loaded+=(_,_)=>{ready=true;if(page.IsCollapsed) Fold(true);};
            Closing+=(_,_)=>{if(!App.IsExiting){page.IsVisible=false;DesktopNotes.Changed();}};
        }

        private void Remember()
        {
            if(!ready || WindowState!=WindowState.Normal) return;
            page.X=Left;page.Y=Top;
            if(!folded){page.Width=Width;page.Height=Height;}
            DesktopNotes.Changed();
        }

        internal void Fold(bool value)
        {
            if(value==folded)return;
            double w=page.Width,h=page.Height;
            ready=false;
            if(value && !page.IsCollapsed){page.ExpandedX=Left;page.ExpandedY=Top;}
            folded=page.IsCollapsed=value;
            body.Visibility=value?Visibility.Collapsed:Visibility.Visible;
            ResizeMode=value?ResizeMode.NoResize:ResizeMode.CanResize;
            Width=value?245:w;Height=value?66:h;
            fold.Content=value?"▾":"▴";
            if(value && DesktopNotes.Book.Snap)
            {
                var source=PresentationSource.FromVisual(this);
                if(source?.CompositionTarget != null)
                {
                    var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
                    var convert=source.CompositionTarget.TransformFromDevice;
                    var a=convert.Transform(new Point(screen.Left,screen.Top));
                    var b=convert.Transform(new Point(screen.Right,screen.Bottom));
                    Left=Left+w/2<(a.X+b.X)/2?a.X:b.X-Width;
                    Top=DesktopNotes.NextEdgePosition(this,Left,Top,a.Y,Math.Max(a.Y,b.Y-Height));
                }
            }
            if(!value && page.ExpandedX is double x && page.ExpandedY is double y){Left=x;Top=y;}
            ShowInTaskbar=DesktopNotes.Book.Taskbar && !folded;
            ready=true;Remember();
        }

        public void ApplyAppearance()
        {
            var book=DesktopNotes.Book;
            var bg=(Brush)new BrushConverter().ConvertFromString(book.Theme switch {
                "青草"=>"#EDF6E7","白紙"=>"#FFFFFF","深色"=>"#292C30", _=>"#FFF6D9" })!;
            ShowInTaskbar=book.Taskbar && !folded;
            Background=shell.Background=editor.Background=name.Background=bg;
            Foreground=editor.Foreground=name.Foreground=book.Theme=="深色"?Brushes.WhiteSmoke:Brushes.Black;
            editor.FontSize=Math.Clamp(book.FontSize,10,32); tasks.SetValue(TextElement.FontSizeProperty,editor.FontSize);
            if(preview) Render();
        }

        private void DrawTasks()
        {
            tasks.Children.Clear();
            foreach(var item in page.Items)
            {
                var row=new DockPanel {Margin=new Thickness(5,2,5,2)};
                var done=new CheckBox{IsChecked=item.Done,VerticalAlignment=VerticalAlignment.Center};
                done.Click+=(_,_)=>{
                    SaveTaskUndo();item.Done=done.IsChecked==true;
                    if(item.Done && DesktopNotes.Book.ClearDone)page.Items.Remove(item);
                    else if(DesktopNotes.Book.SortDone){page.Items.Remove(item);page.Items.Add(item);page.Items=page.Items.OrderBy(x=>x.Done).ToList();}
                    DrawTasks();DesktopNotes.Changed();
                };
                var field=new TextBox{Text=item.Text,AcceptsReturn=false,TextWrapping=TextWrapping.Wrap,MinWidth=40};
                field.TextChanged+=(_,_)=>{item.Text=field.Text;DesktopNotes.Changed();};
                field.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;AddTask();}};
                var remove=new Button{Content="×",ToolTip="刪除此項"};DockPanel.SetDock(remove,Dock.Right);
                remove.Click+=(_,_)=>{SaveTaskUndo();page.Items.Remove(item);DrawTasks();DesktopNotes.Changed();};
                ConfigureTaskGestures(row,field,item);AttachTaskActions(row,item);row.Children.Add(done);row.Children.Add(remove);row.Children.Add(field);tasks.Children.Add(row);
            }
            var add=new Button{Content="＋ 新增項目",Margin=new Thickness(5)};
            add.Click+=(_,_)=>AddTask();tasks.Children.Add(add);
            var trash=new TextBlock{Text="拖到這裡刪除",TextAlignment=TextAlignment.Center,Padding=new Thickness(4),AllowDrop=true,Background=Brushes.Transparent};
            trash.Drop+=(_,e)=>{if(e.Data.GetData(typeof(ChecklistEntry)) is ChecklistEntry item && page.Items.Contains(item)){SaveTaskUndo();page.Items.Remove(item);DrawTasks();DesktopNotes.Changed();e.Handled=true;}};
            tasks.Children.Add(trash);
        }

        private void AddTask()
        {
            SaveTaskUndo();page.Items.Add(new ChecklistEntry());DrawTasks();DesktopNotes.Changed();
            ((DockPanel)tasks.Children[tasks.Children.Count-3]).Children.OfType<TextBox>().First().Focus();
        }

        public void Append(string text)
        {
            Fold(false);
            editor.AppendText((editor.Text.Length==0||editor.Text.EndsWith("\n")?"":Environment.NewLine)+text);
            editor.CaretIndex=editor.Text.Length;editor.ScrollToEnd();if(preview)Render();
        }

        private void Menu()
        {
            var m=new ContextMenu();
            void Add(string label,Action run){var mi=new MenuItem{Header=label};mi.Click+=(_,_)=>run();m.Items.Add(mi);}
            Add("新增便籤",()=>DesktopNotes.Create(false));Add("新增待辦",()=>DesktopNotes.Create(true));
            if(page.Type=="note")
            {
                var source=editor.Text.Replace("\r","").Split('\n',2);
                if(source.Length==2 && (source[0].Trim()=="!p" || source[0].Trim()=="!power"))
                    Add("執行 PowerShell 腳本",()=>RunScript(source[1]));
                Add(preview?"編輯文字":"Markdown 預覽",TogglePreview);
                Add("以記事本編輯", EditExternally);
                Add("插入圖片",()=>{var dlg=new OpenFileDialog{Filter="圖片|*.png;*.jpg;*.jpeg;*.gif;*.bmp"};if(dlg.ShowDialog(this)==true)ImportImage(()=>LoadBitmap(dlg.FileName));});
                Add("匯出 Markdown",()=>{var dlg=new SaveFileDialog{Filter="Markdown|*.md"};if(dlg.ShowDialog(this)==true)File.WriteAllText(dlg.FileName,editor.Text);});
            }
            Add("便籤設定",()=>((App)Application.Current).OpenSettings(this,"paper"));
            Add("隱藏",()=>DesktopNotes.Hide(page)); Add("刪除便籤",()=>DesktopNotes.Delete(page));m.IsOpen=true;
        }

        private static BitmapImage LoadBitmap(string file)
        {
            using var input=File.OpenRead(file);var bitmap=new BitmapImage();bitmap.BeginInit();
            bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();return bitmap;
        }

        private void ImportImage(Func<BitmapSource?> read)
        {
            try
            {
                var bmp=read();if(bmp==null)return;
                var dir=Path.Combine(DesktopNotes.Folder,"images");Directory.CreateDirectory(dir);
                var id=Guid.NewGuid().ToString("N");
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create(Path.Combine(dir,id)))encoder.Save(stream);
                editor.SelectedText=Environment.NewLine+"![圖片](i:"+id+")"+Environment.NewLine;
                Render();preview=true;
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"圖片匯入失敗");}
        }

        private void TogglePreview(){preview=!preview;if(preview)Render();else body.Content=editor;}

        private void Render()
        {
            var doc=new FlowDocument {PagePadding=new Thickness(10), FontSize=DesktopNotes.Book.FontSize,Foreground=Foreground};
            foreach(var line in editor.Text.Replace("\r","").Split('\n'))
            {
                var image=Regex.Match(line.Trim(),@"^!\[[^\]]*\]\(i:([a-zA-Z0-9_-]+)\)$");
                if(image.Success)
                {
                    var file=Path.Combine(DesktopNotes.Folder,"images",image.Groups[1].Value);
                    if(File.Exists(file))
                    {
                        var visual=new Image{Source=LoadBitmap(file),MaxWidth=Math.Max(100,ActualWidth-45),Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left};
                        doc.Blocks.Add(new BlockUIContainer(visual));continue;
                    }
                }
                var header=Regex.Match(line,@"^(#{1,6})\s+(.*)$");
                var para=new Paragraph { Margin=new Thickness(0,2,0,3) };
                var plain=header.Success?header.Groups[2].Value:line;
                if(header.Success){para.FontWeight=FontWeights.Bold;para.FontSize=doc.FontSize+10-header.Groups[1].Length;}
                if(plain.StartsWith("- "))plain="• "+plain.Substring(2);
                foreach(var chunk in Regex.Split(plain,@"(\*\*[^*]+\*\*|`[^`]+`)"))
                {
                    if(chunk.StartsWith("**")&&chunk.EndsWith("**")&&chunk.Length>4)para.Inlines.Add(new Bold(new Run(chunk[2..^2])));
                    else if(chunk.StartsWith("`")&&chunk.EndsWith("`")&&chunk.Length>2)para.Inlines.Add(new Run(chunk[1..^1]){FontFamily=new FontFamily("Consolas")});
                    else para.Inlines.Add(chunk);
                }
                doc.Blocks.Add(para);
            }
            body.Content=new FlowDocumentScrollViewer{Document=doc,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        }
    }

}
