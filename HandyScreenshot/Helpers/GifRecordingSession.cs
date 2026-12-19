using System;
using System.Diagnostics;

namespace HandyScreenshot.Helpers
{
    public sealed class GifRecordingSession
    {
        private readonly object _sync = new object();
        private readonly Stopwatch _clock = new Stopwatch();
        private bool _paused;
        private bool _showKeys;
        private string _keyHint = "";
        private long _hintAt;
        private bool _hintHeld;
        public bool IsPaused { get { lock (_sync) return _paused; } }
        public long ElapsedMilliseconds { get { lock (_sync) return _clock.ElapsedMilliseconds; } }
        public bool ShowKeys
        {
            get { lock (_sync) return _showKeys; }
            set { lock (_sync) { _showKeys = value; if (!value) { _keyHint = ""; _hintHeld = false; } } }
        }
        public void Start() { lock (_sync) { _paused = false; _keyHint = ""; _clock.Restart(); } }
        public void Pause() { lock (_sync) { _paused = true; _keyHint = ""; _clock.Stop(); } }
        public void Resume() { lock (_sync) { _paused = false; _clock.Start(); } }
        public void Stop() { lock (_sync) _clock.Stop(); }
        public void SetKeyHint(string text, bool held = false)
        {
            lock (_sync)
            {
                if (!_showKeys) return;
                _keyHint = text;
                _hintHeld = held;
                _hintAt = Stopwatch.GetTimestamp();
            }
        }
        public void ReleaseKeyHint()
        {
            lock (_sync) { _hintHeld = false; _hintAt = Stopwatch.GetTimestamp(); }
        }
        public string GetKeyHint()
        {
            lock (_sync) return _showKeys && (_hintHeld || (Stopwatch.GetTimestamp() - _hintAt) * 1000.0 / Stopwatch.Frequency < 1500) ? _keyHint : "";
        }
    }
}
