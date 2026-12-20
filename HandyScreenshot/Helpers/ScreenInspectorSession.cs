using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using HandyScreenshot.Views;

namespace HandyScreenshot.Helpers
{
    internal sealed class ScreenInspectorSession
    {
        public static ScreenInspectorSession? Current { get; private set; }
        private readonly List<ScreenInspectorWindow> _windows = new();
        private readonly List<Color> _paletteColors = new();
        private readonly Window _owner;
        private readonly bool _resumeCapture;
        private bool _closing;
        private readonly Action? _completed;
        public bool IsColorPicker { get; }
        public bool IsFrozen { get; private set; }
        public Color? SelectedColor { get; set; }
        public IReadOnlyList<Color> PaletteColors => _paletteColors;

        public void AddSelectedColorToPalette()
        {
            if (SelectedColor is not Color color) return;
            _paletteColors.Add(color);
            foreach (var window in _windows) window.RefreshPalette();
        }

        public void PickColor(bool rgb = false)
        {
            if (SelectedColor is not Color color) return;
            Clipboard.SetText(rgb ? ScreenSampling.Rgb(color) : ScreenSampling.Hex(color));
            Close();
        }

        private ScreenInspectorSession(Window owner, bool colorPicker, bool resume, Action? completed)
        { _owner = owner; IsColorPicker = colorPicker; _resumeCapture = resume; _completed = completed; }

        public static void Start(Window owner, bool colorPicker, Action? completed = null)
        {
            Current?.Close();
            var sources = ScreenshotHelper.GetCaptureSources();
            if (sources.Length == 0) sources = MonitorHelper.GetMonitorInfos().Select(m => (m, ScreenshotHelper.CaptureScreen(m.PhysicalScreenRect))).ToArray();
            var session = new ScreenInspectorSession(owner, colorPicker, ScreenshotHelper.SuspendCapture(), completed);
            Current = session;
            try
            {
                foreach (var source in sources)
                {
                    var window = new ScreenInspectorWindow(session, source.Monitor, source.Image);
                    session._windows.Add(window);
                    window.Closed += (_, _) => { if (!session._closing) session.Close(); };
                    window.Show();
                }
            }
            catch { session.Close(); throw; }
        }

        public void ToggleFrozen()
        {
            IsFrozen = !IsFrozen;
            foreach (var window in _windows) window.RefreshHint();
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            foreach (var window in _windows.ToArray()) window.Close();
            _windows.Clear();
            if (Current == this) Current = null;
            if (_resumeCapture) ScreenshotHelper.ResumeCapture();
            if (_owner.IsVisible) _owner.Activate();
            _completed?.Invoke();
        }
    }
}
