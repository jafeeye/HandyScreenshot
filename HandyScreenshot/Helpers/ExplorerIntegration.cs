using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Explorer.Services;
using HandyScreenshot.Common;

namespace HandyScreenshot.Helpers
{
    internal static class ExplorerIntegration
    {
        public static Explorer.MainWindow? Current { get; private set; }
        private static readonly SemaphoreSlim SaveGate = new SemaphoreSlim(1, 1);
        private static readonly HashSet<Views.ImageEditorWindow> Editors = new();
        private static bool _startingCapture;
        private static async Task StartCaptureFromExplorer(Explorer.MainWindow owner)
        {
            if(_startingCapture)return;_startingCapture=true;
            try
            {
                if(Views.GifRecorderWindow.Current!=null){Views.GifRecorderWindow.Current.Activate();return;}
                var folder=owner.GetSaveFolderPath();
                ScreenshotHelper.EndCapture();owner.Hide();
                await Task.Delay(100);
                if(Current!=owner)return;
                ScreenshotHelper.StartExplorerCapture(folder,()=>
                {
                    if(Current!=owner)return;
                    owner.Show();owner.RefreshFolderView();owner.Activate();
                });
            }
            catch(Exception ex)
            {
                if(Current==owner){owner.Show();owner.Activate();}
                MessageBox.Show("無法開始截圖："+ex.Message,"Explorer",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
            finally{_startingCapture=false;}
        }
        public static async Task<string> SaveCaptureToFolderAsync(BitmapSource bitmap,string folder,ImageCompressionOptions? compression=null)
        {
            await SaveGate.WaitAsync();
            try
            {
                var options=compression??ImageCompressionOptions.Load();Directory.CreateDirectory(folder);
                var name=DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");var path=Path.Combine(folder,name+"."+options.Format);
                for(var i=1;File.Exists(path);i++)path=Path.Combine(folder,name+" ("+i+")."+options.Format);
                await ImageSaveService.SaveAsync(bitmap,path,options);Current?.RefreshFolderView();return path;
            }
            finally{SaveGate.Release();}
        }

        public static ExplorerStorageOptions ReadStorageOptions() => Current?.ReadStorageOptions() ?? ExplorerStorageOptions.Load();

        public static void ApplyStorageOptions(ExplorerStorageOptions options)
        {
            options.GetSaveFolder(true);
            if (Current != null) Current.ApplyStorageOptions(options);
            else options.Save();
        }

        public static async Task<string> SaveCaptureAsync(BitmapSource bitmap, ImageCompressionOptions? compression = null,
            ExplorerStorageOptions? storage = null)
        {
            await SaveGate.WaitAsync();
            try
            {
                var options = compression ?? ImageCompressionOptions.Load();
                var destination = storage ?? ReadStorageOptions();
                var path = storage == null && Current != null ? Current.GetSaveFilePath(options.Format) : destination.GetSaveFilePath(options.Format);
                await ImageSaveService.SaveAsync(bitmap, path, options);
                destination.Save();
                Current?.RefreshFolderView();
                return path;
            }
            finally { SaveGate.Release(); }
        }

        public static void Show() => ShowCore(() => new Explorer.MainWindow());

        private static void ShowCore(Func<Explorer.MainWindow> createWindow)
        {
            ScreenshotHelper.SuspendCapture();
            try
            {
                if (Current == null)
                {
                    var window = createWindow();
                    window.SettingsRequested += owner => (Application.Current as App)?.OpenSettings(owner, "storage");
                    window.CaptureRequested += async owner=>await StartCaptureFromExplorer(owner);
                    window.ImageEditRequested += (owner,paths) =>
                    {
                        var editor=new Views.ImageEditorWindow(paths,owner.GetSaveFolderPath()) { Topmost=owner.Topmost,WindowStartupLocation=WindowStartupLocation.CenterScreen };
                        Editors.Add(editor);
                        editor.Closed+=(_,_)=>{Editors.Remove(editor);if(Current==null&&Editors.Count==0)ScreenshotHelper.ResumeCapture();};
                        editor.ImageSaved+=_=>{if(Current!=null)Current.RefreshFolderView();};
                        editor.Show();
                    };
                    window.Closed += (_, _) =>
                    {
                        Current = null;
                        if(Editors.Count==0)ScreenshotHelper.ResumeCapture();
                    };
                    Current = window;
                    window.Show();
                }
                else Current.RestoreWindow();
                Current.Activate();
            }
            catch (Exception ex)
            {
                Current = null;
                ScreenshotHelper.ResumeCapture();
                MessageBox.Show("無法開啟 Explorer：" + ex.Message, "Explorer", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}

