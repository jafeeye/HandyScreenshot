using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Explorer.Services;
using Microsoft.VisualBasic.FileIO;
using Forms = System.Windows.Forms;

namespace Explorer
{
    public partial class MainWindow : Window
    {
        private readonly Forms.WebBrowser browser;
        private ExplorerStorageOptions options;
        private string folder="";
        private string configuredFolder="";
        private bool ready;
        private bool closed;
        private Point dragStart;
        private readonly System.Windows.Threading.DispatcherTimer navigationTimer=new() { Interval=TimeSpan.FromMilliseconds(80) };
        private string? pendingNavigation;
        private int navigationAttempts;
        public bool IsSettingsOpen {get;set;}
        public event Action<MainWindow>? SettingsRequested;
        public event Action<MainWindow>? CaptureRequested;
        public event Action<MainWindow,string[]>? ImageEditRequested;

        public MainWindow(string? dataDirectory=null,string? defaultSaveRoot=null)
        {
            options=ExplorerStorageOptions.Load(dataDirectory,defaultSaveRoot);
            InitializeComponent();
            browser=new Forms.WebBrowser
            {
                Dock=Forms.DockStyle.Fill,
                ScriptErrorsSuppressed=true,
                IsWebBrowserContextMenuEnabled=true,
                WebBrowserShortcutsEnabled=true,
                AllowWebBrowserDrop=true
            };
            BrowserHost.Child=browser;
            navigationTimer.Tick+=(_,_)=>TryNavigate();
            browser.Navigating+=BrowserNavigating;
            browser.DocumentCompleted+=BrowserCompleted;
            Loaded+=(_,_)=>Guard(()=>{ready=true;Navigate(options.GetSaveFolder(true));});
            StateChanged+=(_,_)=>MaximizeButton.Content=WindowState==WindowState.Maximized?"❐":"□";
            Closed+=(_,_)=>{closed=true;navigationTimer.Stop();browser.Dispose();};
        }

        public ExplorerStorageOptions ReadStorageOptions()=>options.Clone();

        public void ApplyStorageOptions(ExplorerStorageOptions value)
        {
            var next=value.Clone();
            if(!next.GetRootPath().Equals(options.GetRootPath(),StringComparison.OrdinalIgnoreCase)||
               next.IsSingleLayerSave!=options.IsSingleLayerSave)next.ActiveDirectory="";
            next.GetSaveFolder(true);
            next.Save();
            options=next;
            Navigate(options.GetSaveFolder(true));
        }

        public string GetSaveFolderPath()
        {
            string current=pendingNavigation??(folder.Length==0?options.GetSaveFolder(true):folder);
            Directory.CreateDirectory(current);
            return current;
        }

        public string GetSaveFilePath(string extension)
        {
            options.ActiveDirectory=GetSaveFolderPath();
            var result=options.GetSaveFilePath(extension);
            options.Save();
            return result;
        }

        public string[] GetSelectedImagePaths()
        {
            var result=new List<string>();
            if(!ready||closed)return result.ToArray();
            try
            {
                dynamic document=((dynamic)browser.ActiveXInstance).Document;
                dynamic selection=document.SelectedItems();
                for(int index=0;index<selection.Count;index++)
                {
                    string file=selection.Item(index).Path;
                    if(File.Exists(file)&&IsImage(file))result.Add(file);
                }
            }
            catch(System.Runtime.InteropServices.COMException){}
            catch(Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){}
            return result.ToArray();
        }

        private static bool IsImage(string path)=>new[]{".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"}
            .Contains(Path.GetExtension(path).ToLowerInvariant());

        public void RestoreWindow()
        {
            Show();
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Activate();
        }

        public void Navigate(string path)
        {
            path=Path.GetFullPath(path);
            if(!Directory.Exists(path))throw new DirectoryNotFoundException("找不到資料夾："+path);
            if(!ExplorerStorageOptions.IsWithin(path,options.GetRootPath()))throw new ArgumentException("請在設定的儲存資料夾內瀏覽。");
            pendingNavigation=path;
            navigationAttempts=0;
            TryNavigate();
        }

        private void TryNavigate()
        {
            if(closed||pendingNavigation==null){navigationTimer.Stop();return;}
            var destination=pendingNavigation;
            try
            {
                browser.Navigate(new Uri(Path.EndsInDirectorySeparator(destination)?destination:destination+Path.DirectorySeparatorChar));
                pendingNavigation=null;
                navigationTimer.Stop();
                TrackFolder(destination);
            }
            catch(System.Runtime.InteropServices.COMException ex) when(ex.HResult==unchecked((int)0x800700AA)&&++navigationAttempts<40)
            {
                navigationTimer.Start();
            }
            catch(Exception ex)
            {
                pendingNavigation=null;navigationTimer.Stop();
                Status.Text="無法開啟資料夾："+ex.Message;Status.Visibility=Visibility.Visible;
            }
        }

        private void TrackFolder(string path)
        {
            folder=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            options.ActiveDirectory=folder;
            var relative=Path.GetRelativePath(options.GetRootPath(),folder);
            if(relative!=".")options.SelectedFolder=relative.Split(Path.DirectorySeparatorChar)[0];
            options.Save();
            RefreshTabs();
        }

        private void BrowserNavigating(object? sender,Forms.WebBrowserNavigatingEventArgs e)
        {
            if(e.Url==null||e.Url.AbsoluteUri=="about:blank")return;
            if(e.Url.IsFile&&File.Exists(e.Url.LocalPath))
            {
                e.Cancel=true;
                Guard(()=>Process.Start(new ProcessStartInfo(e.Url.LocalPath){UseShellExecute=true})?.Dispose());
                return;
            }
            if(!e.Url.IsFile||!Directory.Exists(e.Url.LocalPath)||!ExplorerStorageOptions.IsWithin(e.Url.LocalPath,options.GetRootPath()))
            {
                e.Cancel=true;
                return;
            }
        }

        private void BrowserCompleted(object? sender,Forms.WebBrowserDocumentCompletedEventArgs e)
        {
            if(closed||pendingNavigation!=null||!e.Url.IsFile||!Directory.Exists(e.Url.LocalPath))return;
            Guard(()=>TrackFolder(e.Url.LocalPath));
            if(configuredFolder.Equals(folder,StringComparison.OrdinalIgnoreCase))return;
            try
            {
                // The folder's shell view supplies native thumbnails, file menus and drag/drop.
                dynamic document=((dynamic)browser.ActiveXInstance).Document;
                document.CurrentViewMode=5;
                ShellThumbnails.SetSize(browser.ActiveXInstance,104);
                configuredFolder=folder;
            }
            catch(System.Runtime.InteropServices.COMException){}
            catch(Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){}
        }

        private void RefreshTabs()
        {
            bool previous=ready;
            ready=false;
            try
            {
                Folders.ItemsSource=options.GetFolders();
                Folders.SelectedItem=Folders.Items.Cast<string>().FirstOrDefault(n=>n.Equals(options.SelectedFolder,StringComparison.OrdinalIgnoreCase));
                Folders.IsEnabled=!options.IsSingleLayerSave;
            }
            finally{ready=previous;}
        }

        public void RefreshFolderView()
        {
            if(!ready||closed)return;
            Guard(()=>
            {
                if(!Directory.Exists(folder)){options.ActiveDirectory="";Navigate(options.GetSaveFolder(true));}
                else
                {
                    try{if(!browser.IsBusy)browser.Refresh(Forms.WebBrowserRefreshOption.Normal);}
                    catch(System.Runtime.InteropServices.COMException ex) when(ex.HResult==unchecked((int)0x800700AA)){}
                    RefreshTabs();
                }
            });
        }

        private void Guard(Action operation)
        {
            try{operation();Status.Visibility=Visibility.Collapsed;}
            catch(Exception ex)
            {
                Status.Text=ex.Message;Status.Visibility=Visibility.Visible;
                MessageBox.Show(this,ex.Message,"Explorer",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }

        private void Capture_Click(object sender,RoutedEventArgs e)=>Guard(()=>CaptureRequested?.Invoke(this));
        private void Edit_Click(object sender,RoutedEventArgs e)=>Guard(()=>ImageEditRequested?.Invoke(this,GetSelectedImagePaths()));
        private void Shell_Click(object sender,RoutedEventArgs e)=>Guard(()=>Process.Start(new ProcessStartInfo(GetSaveFolderPath()){UseShellExecute=true})?.Dispose());
        private void Refresh_Click(object sender,RoutedEventArgs e)=>RefreshFolderView();
        private void Settings_Click(object sender,RoutedEventArgs e)=>SettingsRequested?.Invoke(this);
        private void Close_Click(object sender,RoutedEventArgs e)=>Close();
        private void Minimize_Click(object sender,RoutedEventArgs e)=>SystemCommands.MinimizeWindow(this);
        private void Maximize_Click(object sender,RoutedEventArgs e)
        {
            if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }
        private void Pin_Click(object sender,RoutedEventArgs e)
        {
            Topmost=!Topmost;
            PinButton.Content=Topmost?"已置頂":"置頂";
            PinButton.Background=Topmost?new SolidColorBrush(Color.FromRgb(45,140,255)):Brushes.Transparent;
        }

        private string? AskName(string title,string initial)
        {
            var dialog=new Window{Title=title,Owner=this,Width=380,Height=155,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground};
            var panel=new StackPanel{Margin=new Thickness(14)};
            var field=new TextBox{Text=initial,Padding=new Thickness(5),Margin=new Thickness(0,0,0,12)};
            var accept=new Button{Content="確定",IsDefault=true,Width=90,HorizontalAlignment=HorizontalAlignment.Right};
            panel.Children.Add(field);panel.Children.Add(accept);dialog.Content=panel;
            accept.Click+=(_,_)=>{try{ExplorerStorageOptions.ValidateName(field.Text);dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,ex.Message);}};
            dialog.Loaded+=(_,_)=>{field.Focus();field.SelectAll();};
            return dialog.ShowDialog()==true?field.Text:null;
        }

        private void NewTab_Click(object sender,RoutedEventArgs e)=>Guard(()=>
        {
            var name=AskName("新增資料夾","新增資料夾");if(name==null)return;
            var path=Path.Combine(options.GetRootPath(),name);
            if(File.Exists(path)||Directory.Exists(path))throw new IOException("這個名稱已存在。");
            Directory.CreateDirectory(path);
            if(options.IsSingleLayerSave)RefreshFolderView();
            else Navigate(path);
        });

        private void RenameTab_Click(object sender,RoutedEventArgs e)=>Guard(()=>
        {
            if(Folders.SelectedItem is not string previous)return;
            var name=AskName("重新命名資料夾",previous);if(name==null||name==previous)return;
            var source=Path.Combine(options.GetRootPath(),previous);
            var target=Path.Combine(options.GetRootPath(),name);
            if(File.Exists(target)||Directory.Exists(target))throw new IOException("這個名稱已存在。");
            var order=options.GetFolders();
            Directory.Move(source,target);
            options.FolderOrder=string.Join("\t",order.Select(n=>n==previous?name:n).Distinct());
            options.SelectedFolder=name;
            Navigate(target);
        });

        private void DeleteTab_Click(object sender,RoutedEventArgs e)=>Guard(()=>
        {
            if(Folders.SelectedItem is not string name)return;
            var path=Path.Combine(options.GetRootPath(),name);
            if(MessageBox.Show(this,"將「"+name+"」資料夾及內容移到資源回收筒？","Explorer",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            FileSystem.DeleteDirectory(path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
            options.ActiveDirectory="";
            Navigate(options.GetSaveFolder(true));
        });

        private void Clear_Click(object sender,RoutedEventArgs e)=>Guard(()=>
        {
            var current=GetSaveFolderPath();
            var children=Directory.GetFileSystemEntries(current);
            if(children.Length==0)return;
            if(MessageBox.Show(this,"將目前資料夾內的 "+children.Length+" 個項目移到資源回收筒？\n"+current,
                "清空資料夾",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            foreach(var child in children)
            {
                if(Directory.Exists(child))FileSystem.DeleteDirectory(child,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
                else FileSystem.DeleteFile(child,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
            }
            RefreshFolderView();
        });

        private void Folders_SelectionChanged(object sender,SelectionChangedEventArgs e)
        {
            if(ready&&Folders.SelectedItem is string name)Guard(()=>Navigate(Path.Combine(options.GetRootPath(),name)));
        }
        private void Folders_RightClick(object sender,MouseButtonEventArgs e)
        {
            if(ItemsControl.ContainerFromElement(Folders,e.OriginalSource as DependencyObject) is ListBoxItem row)row.IsSelected=true;
        }
        private void MoveTab(int delta)
        {
            if(Folders.SelectedItem is not string name)return;
            var names=options.GetFolders().ToList();
            int index=names.IndexOf(name),next=index+delta;
            if(next<0||next>=names.Count)return;
            names.RemoveAt(index);names.Insert(next,name);
            options.FolderOrder=string.Join("\t",names);options.Save();RefreshTabs();
        }
        private void TabUp_Click(object sender,RoutedEventArgs e)=>Guard(()=>MoveTab(-1));
        private void TabDown_Click(object sender,RoutedEventArgs e)=>Guard(()=>MoveTab(1));
        private void Folders_MouseDown(object sender,MouseButtonEventArgs e)=>dragStart=e.GetPosition(Folders);
        private void Folders_MouseMove(object sender,MouseEventArgs e)
        {
            if(e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(Folders)-dragStart).Length>10&&Folders.SelectedItem is string name)
                DragDrop.DoDragDrop(Folders,new DataObject("Explorer.FolderTab",name),DragDropEffects.Move);
        }
        private void Folders_Drop(object sender,DragEventArgs e)=>Guard(()=>
        {
            if(e.Data.GetData("Explorer.FolderTab") is not string name)return;
            var target=(ItemsControl.ContainerFromElement(Folders,e.OriginalSource as DependencyObject) as ListBoxItem)?.Content as string;
            if(target==null||target==name)return;
            var names=options.GetFolders().ToList();int before=names.IndexOf(target);
            if(!names.Remove(name))return;
            names.Insert(Math.Min(before,names.Count),name);
            options.FolderOrder=string.Join("\t",names);options.Save();RefreshTabs();e.Handled=true;
        });
    }
}



