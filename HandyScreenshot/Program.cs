using System;
using System.Threading;
using System.Windows.Threading;
using HandyScreenshot.Helpers;

namespace HandyScreenshot
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            using var lockFile = new Mutex(true, @"Local\HandyScreenshot.NativeNotes.Instance", out var first);
            using var notes = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HandyScreenshot.NativeNotes.Show");
            using var capture = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HandyScreenshot.NativeNotes.Capture");
            if (!first)
            {
                (Array.IndexOf(args, "--paper-todo") >= 0 ? notes : capture).Set();
                return;
            }
            var app = new App();
            app.InitializeComponent();
            RegisteredWaitHandle Listen(WaitHandle signal, Action action) =>
                ThreadPool.RegisterWaitForSingleObject(signal, (_, _) =>
                    app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, action), null, Timeout.Infinite, false);
            var a = Listen(notes, () => DesktopNotes.Open());
            var b = Listen(capture, ScreenshotHelper.StartScreenshot);
            try { app.Run(); }
            finally { a.Unregister(null); b.Unregister(null); }
        }
    }
}
