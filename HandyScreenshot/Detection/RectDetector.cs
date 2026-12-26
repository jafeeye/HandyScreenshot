using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Automation;
using HandyScreenshot.Common;
using Condition = System.Windows.Automation.Condition;

namespace HandyScreenshot.Detection
{
    public class RectDetector
    {
        private sealed class CachedRect
        {
            public ReadOnlyRect PhysicalRect { get; }
            public IReadOnlyList<CachedRect> Children { get; }
            public bool IsDesktop { get; }

            public CachedRect(ReadOnlyRect physicalRect, IReadOnlyList<CachedRect>? children = null, bool isDesktop = false)
            {
                IsDesktop = isDesktop;
                PhysicalRect = physicalRect;
                Children = children ?? Array.Empty<CachedRect>();
            }
        }

        private static readonly IReadOnlyList<CachedRect> EmptyChildren = Array.Empty<CachedRect>();
        // Chromium exposes the document through several intermediate panes
        // (window -> render host -> document -> web controls).  The old limits
        // stopped before reaching those controls on many pages.
        private const int MaximumDepth = 6;
        private const int MaximumElements = 600;
        private static readonly object SnapshotLock = new();
        private static IReadOnlyList<CachedRect> _sharedElementSnapshot = EmptyChildren;
        private static ReadOnlyRect _sharedBounds = ReadOnlyRect.Empty;
        private static DateTime _sharedSnapshotAtUtc = DateTime.MinValue;
        private static readonly TimeSpan SnapshotCacheDuration = TimeSpan.FromSeconds(15);
        private static int _snapshotInProgress;

        // Published once from the UIA worker. Mouse events only read this immutable tree;
        // no COM/UI Automation calls are made from the WPF dispatcher thread.
        private IReadOnlyList<CachedRect> _elementSnapshot = EmptyChildren;
        private IReadOnlyList<CachedRect> _windowSnapshot = EmptyChildren;
        private IReadOnlyList<CachedRect> _desktopIconSnapshot = EmptyChildren;
        private CancellationTokenSource? _trackingCancellation;

        [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int GetCloaked(IntPtr hwnd, uint attribute, out int value, int size);

        private static bool IsCandidateWindow(IntPtr hwnd)
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
            return GetCloaked(hwnd, 14, out var cloaked, sizeof(int)) != 0 || cloaked == 0;
        }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, char[] className, int maxCount);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hWnd, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? className, string? title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string? className, string? title);
        [DllImport("dwmapi.dll", PreserveSig = true)] private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint attribute, out NativeRect rect, int rectSize);
        private const uint DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint command);
        [DllImport("user32.dll")] private static extern bool PtInRect(ref NativeRect rect, NativePoint point);
        private const uint GW_HWNDFIRST = 0;
        private const uint GW_HWNDNEXT = 2;
        [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
        private const uint GA_ROOT = 2;

        public void Snapshot(ReadOnlyRect physicalFullScreenRect)
        {
            var visited = 0;
            var snapshot = GetChildren(AutomationElement.RootElement, physicalFullScreenRect, 0, ref visited);
            Interlocked.Exchange(ref _elementSnapshot, snapshot);
            lock (SnapshotLock)
            {
                _sharedElementSnapshot = snapshot;
                _sharedBounds = physicalFullScreenRect;
                _sharedSnapshotAtUtc = DateTime.UtcNow;
            }
        }

        public void BeginSnapshot(ReadOnlyRect physicalFullScreenRect)
        {
            PrepareWindowSnapshot(physicalFullScreenRect);
            // Desktop icons are kept separately. They are behind every normal
            // application window in Z-order and must never win merely because
            // their rectangle is smaller.
            _desktopIconSnapshot = CaptureDesktopIcons(physicalFullScreenRect).ToArray();
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "HandyScreenshot-detection.log"),
                    $"{DateTime.Now:O} desktopCandidates={_desktopIconSnapshot.Count} windows={_windowSnapshot.Count}\n");
            }
            catch { }
            StartPointTracking(physicalFullScreenRect);
            // Target only the window under the pointer. A concurrent recursive
            // desktop scan activates providers in every running application.
        }

        private IReadOnlyList<CachedRect> CaptureDesktopIcons(ReadOnlyRect screen)
        {
            var list = new List<CachedRect>();
            try
            {
                var roots = new List<IntPtr>();
                EnumWindows((hwnd, _) =>
                {
                    var name = new char[128];
                    var count = GetClassName(hwnd, name, name.Length);
                    var type = new string(name, 0, Math.Max(0, count));
                    if (type == "Progman" || type == "WorkerW") roots.Add(hwnd);
                    return true;
                }, IntPtr.Zero);
                foreach (var root in roots)
                {
                    if (root == IntPtr.Zero) continue;
                    EnumChildWindows(root, (child, _) =>
                    {
                        var chars = new char[64];
                        var length = GetClassName(child, chars, chars.Length);
                        var className = new string(chars, 0, Math.Max(0, length));
                        if (!className.Equals("SysListView32", StringComparison.OrdinalIgnoreCase)) return true;
                        try
                        {
                            var nativeIcons = DesktopIconReader.Read(child);
                            foreach (var icon in nativeIcons)
                            {
                                var clipped = icon.Intersect(screen);
                                if (!clipped.IsEmpty) list.Add(new CachedRect(clipped));
                            }
                            if (nativeIcons.Count > 0) return true;
                            var element = AutomationElement.FromHandle(child);
                            var visited = 0;
                            var items = GetChildren(element, screen, 0, ref visited);
                            AddDesktopLeaves(items, list);
                        }
                        catch { }
                        return true;
                    }, IntPtr.Zero);
                }
            }
            catch { }
            return list;
        }

        private static void AddDesktopLeaves(IReadOnlyList<CachedRect> items, List<CachedRect> result)
        {
            foreach (var item in items)
            {
                if (item.Children.Count == 0) result.Add(item);
                else AddDesktopLeaves(item.Children, result);
            }
        }

        private void StartPointTracking(ReadOnlyRect screen)
        {
            if (Interlocked.CompareExchange(ref _snapshotInProgress, 1, 0) != 0) return;
            _trackingCancellation?.Cancel();
            var cancellation = new CancellationTokenSource();
            _trackingCancellation = cancellation;
            _ = Task.Run(async () =>
            {
                try
                {
                IntPtr lastWindow = IntPtr.Zero;
                var lastX = int.MinValue;
                var lastY = int.MinValue;
                while (!cancellation.IsCancellationRequested)
                {
                    try
                    {
                        if (GetCursorPos(out var point) && screen.Contains(point.X, point.Y))
                        {
                            // WindowFromPoint sees our full-screen capture overlay first.
                            // Walk the z-order and select the first visible window that
                            // belongs to another process, so Chrome remains detectable
                            // while the overlay is covering the screen.
                            var hwnd = FindExternalWindowAtPoint(point);
                            GetWindowThreadProcessId(hwnd, out var processId);
                            if (point.X != lastX || point.Y != lastY)
                            {
                                lastX = point.X;
                                lastY = point.Y;
                                // Clear the previous element before resolving the
                                // current point; stale icon rectangles must not
                                // survive when the cursor moves away.
                                Volatile.Write(ref _elementSnapshot, EmptyChildren);
                            }
                            if (hwnd != IntPtr.Zero && hwnd != lastWindow)
                            {
                                lastWindow = hwnd;
                                var threadId = GetWindowThreadProcessId(hwnd, out processId);
                                if (threadId != 0 && processId != (uint)Environment.ProcessId && IsWindowVisible(hwnd))
                                {
                                    var element = AutomationElement.FromHandle(hwnd);
                                    var visited = 0;
                                    var snapshot = GetChildren(element, screen, 0, ref visited);
                                    if (!cancellation.IsCancellationRequested) Volatile.Write(ref _elementSnapshot, snapshot);
                                }
                            }
                            if (point.X == lastX && point.Y == lastY)
                            {
                                try
                                {
                                    var rect = GetElementRectAtPoint(point.X, point.Y, screen);
                                    if (!cancellation.IsCancellationRequested && !rect.IsEmpty) Volatile.Write(ref _elementSnapshot, new[] { new CachedRect(rect) });
                                }
                                catch { /* some shell providers reject FromPoint */ }
                            }
                        }
                        await Task.Delay(150, cancellation.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { break; }
                    catch { await Task.Delay(120, cancellation.Token).ConfigureAwait(false); }
                }
                }
                finally { Volatile.Write(ref _snapshotInProgress, 0); }
            });
        }

        private static IntPtr FindExternalWindowAtPoint(NativePoint point)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((candidate, _) =>
            {
                if (!IsCandidateWindow(candidate)) return true;
                GetWindowThreadProcessId(candidate, out var pid);
                if (pid == (uint)Environment.ProcessId) return true;
                if (!TryGetVisibleWindowRect(candidate, out var native)) return true;
                if (native.Right <= native.Left || native.Bottom <= native.Top) return true;
                if (point.X >= native.Left && point.X < native.Right &&
                    point.Y >= native.Top && point.Y < native.Bottom)
                {
                    found = candidate;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static bool TryGetVisibleWindowRect(IntPtr hwnd, out NativeRect rect)
        {
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<NativeRect>()) == 0 &&
                rect.Right > rect.Left && rect.Bottom > rect.Top)
                return true;
            return GetWindowRect(hwnd, out rect);
        }

        public void Dispose()
        {
            _trackingCancellation?.Cancel();
            _trackingCancellation?.Dispose();
            _trackingCancellation = null;
            Volatile.Write(ref _elementSnapshot, EmptyChildren);
            _windowSnapshot = EmptyChildren;
            _desktopIconSnapshot = EmptyChildren;
            lock (SnapshotLock) { _sharedElementSnapshot = EmptyChildren; }
        }

        /// <summary>
        /// Captures only top-level Win32 rectangles. This is intentionally fast
        /// and is called before the overlay is shown, so AutoDetect works on the
        /// very first mouse move while the detailed UIA scan is still pending.
        /// </summary>
        public void PrepareWindowSnapshot(ReadOnlyRect physicalFullScreenRect)
        {
            _windowSnapshot = CaptureTopLevelWindows(physicalFullScreenRect);
        }

        public ReadOnlyRect GetByPhysicalPoint(int physicalX, int physicalY)
        {
            var snapshot = Volatile.Read(ref _elementSnapshot);
            var detailed = GetAdjustRect(snapshot, physicalX, physicalY)?.PhysicalRect;
            // EnumWindows preserves front-to-back order. Only the frontmost
            // external window can supply eligible elements at this point.
            var front = _windowSnapshot.FirstOrDefault(item => item.PhysicalRect.Contains(physicalX, physicalY));
            var topLevel = front?.PhysicalRect;
            var desktopIcon = GetSmallestContaining(_desktopIconSnapshot, physicalX, physicalY)?.PhysicalRect;
            // A desktop icon is eligible only when no application window is
            // covering the point. The shell's full-monitor window is not an
            // application window, so a desktop icon may replace that fallback.
            if (front?.IsDesktop == true && desktopIcon.HasValue)
                return desktopIcon.Value;
            if (detailed.HasValue && topLevel.HasValue &&
                !ContainsRect(topLevel.Value, detailed.Value))
                return topLevel.Value;
            if (detailed.HasValue && topLevel.HasValue &&
                (detailed.Value.Width * (long)detailed.Value.Height > topLevel.Value.Width * (long)topLevel.Value.Height * 3 ||
                 (detailed.Value.Width >= topLevel.Value.Width && detailed.Value.Height >= topLevel.Value.Height)))
                return topLevel.Value;
            return detailed ?? topLevel ?? ReadOnlyRect.Empty;
        }

        private static bool IsShellFallback(ReadOnlyRect rect, ReadOnlyRect screen)
        {
            var screenArea = Math.Max(1L, (long)screen.Width * screen.Height);
            return (long)rect.Width * rect.Height >= screenArea * 9 / 10;
        }

        private static bool ContainsRect(ReadOnlyRect outer, ReadOnlyRect inner) =>
            inner.X >= outer.X && inner.Y >= outer.Y &&
            inner.X + inner.Width <= outer.X + outer.Width &&
            inner.Y + inner.Height <= outer.Y + outer.Height;

        private static CachedRect? GetSmallestContaining(IReadOnlyList<CachedRect> elements, int x, int y)
        {
            CachedRect? best = null;
            foreach (var item in elements)
                if (item.PhysicalRect.Contains(x, y) && (best == null || item.PhysicalRect.Width * (long)item.PhysicalRect.Height < best.PhysicalRect.Width * (long)best.PhysicalRect.Height)) best = item;
            return best;
        }

        private static ReadOnlyRect GetElementRectAtPoint(int x, int y, ReadOnlyRect screen)
        {
            var point = new System.Windows.Point(x, y);
            var candidates = new List<ReadOnlyRect>();
            try
            {
                var element = AutomationElement.FromPoint(point);
                AddElementRect(element, screen, candidates);
                foreach (var walker in new[]
                {
                    TreeWalker.ControlViewWalker,
                    TreeWalker.ContentViewWalker,
                    TreeWalker.RawViewWalker
                })
                {
                    var current = element;
                    for (var depth = 0; depth < 4 && current != null; depth++)
                    {
                        AddElementRect(current, screen, candidates);
                        current = walker.GetParent(current);
                    }
                }
            }
            catch { }
            return candidates
                .Where(rect => rect.Contains(x, y))
                .OrderBy(rect => rect.Width * (long)rect.Height)
                .FirstOrDefault(ReadOnlyRect.Empty);
        }

        private static void AddElementRect(AutomationElement element, ReadOnlyRect screen, List<ReadOnlyRect> result)
        {
            try
            {
                if (element.Current.ProcessId == Environment.ProcessId) return;
                var bounds = element.Current.BoundingRectangle;
                var rect = new ReadOnlyRect((int)Math.Floor(bounds.X), (int)Math.Floor(bounds.Y),
                    (int)Math.Ceiling(bounds.Width), (int)Math.Ceiling(bounds.Height)).Intersect(screen);
                if (!rect.IsEmpty && rect.Width > 2 && rect.Height > 2) result.Add(rect);
            }
            catch { }
        }

        private static IReadOnlyList<CachedRect> CaptureTopLevelWindows(ReadOnlyRect screen)
        {
            var currentPid = (uint)Environment.ProcessId;
            var result = new List<CachedRect>();
            try
            {
                EnumWindows((hWnd, _) =>
                {
                    if (!IsCandidateWindow(hWnd)) return true;
                    GetWindowThreadProcessId(hWnd, out var pid);
                    if (pid == currentPid || !TryGetVisibleWindowRect(hWnd, out var raw)) return true;
                    var rect = new ReadOnlyRect(raw.Left, raw.Top, raw.Right - raw.Left, raw.Bottom - raw.Top).Intersect(screen);
                    var chars = new char[128];
                    var length = GetClassName(hWnd, chars, chars.Length);
                    var className = new string(chars, 0, Math.Max(0, length));
                    var desktop = className == "Progman" || className == "WorkerW";
                    if (!rect.IsEmpty && rect.Width > 4 && rect.Height > 4) result.Add(new CachedRect(rect, isDesktop: desktop));
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return result;
        }

        private static CachedRect? GetAdjustRect(IReadOnlyList<CachedRect> elements, int physicalX, int physicalY)
        {
            CachedRect? result = null;
            while (true)
            {
                CachedRect? containing = null;
                foreach (var element in elements)
                {
                    if (element.PhysicalRect.Contains(physicalX, physicalY))
                    {
                        containing = element;
                        break;
                    }
                }

                if (containing == null) break;
                result = containing;
                if (containing.Children.Count == 0) break;
                elements = containing.Children;
            }
            return result;
        }

        private static IReadOnlyList<CachedRect> GetChildren(AutomationElement parentElement,
            ReadOnlyRect physicalParentRect, int depth, ref int visited)
        {
            if (depth >= MaximumDepth || visited >= MaximumElements) return EmptyChildren;
            try
            {
                // Do not apply WindowVisualState/ControlView conditions here.
                // Chromium's document and custom web controls do not expose that
                // property consistently; a provider can throw for the whole query,
                // which previously made the complete Chrome subtree disappear.
                var elements = parentElement.FindAll(TreeScope.Children, Condition.TrueCondition);
                var result = new List<CachedRect>(Math.Min(elements.Count, 128));
                foreach (AutomationElement element in elements)
                {
                    if (visited >= MaximumElements) break;
                    visited++;

                    ReadOnlyRect rect;
                    try
                    {
                        var bounds = element.Current.BoundingRectangle;
                        if (bounds.IsEmpty || double.IsNaN(bounds.X) || double.IsNaN(bounds.Y) ||
                            double.IsInfinity(bounds.X) || double.IsInfinity(bounds.Y) ||
                            bounds.Width <= 0 || bounds.Height <= 0)
                            continue;
                        rect = new ReadOnlyRect((int)Math.Floor(bounds.X), (int)Math.Floor(bounds.Y),
                            (int)Math.Ceiling(bounds.Width), (int)Math.Ceiling(bounds.Height))
                            .Intersect(physicalParentRect);
                    }
                    catch { continue; }

                    if (rect == ReadOnlyRect.Empty || rect.Width <= 0 || rect.Height <= 0) continue;
                    var children = depth + 1 < MaximumDepth && visited < MaximumElements
                        ? GetChildren(element, rect, depth + 1, ref visited)
                        : EmptyChildren;
                    result.Add(new CachedRect(rect, children));
                }
                return result.Count == 0 ? EmptyChildren : result.ToArray();
            }
            catch
            {
                // UIA providers can reject calls or disappear while being inspected.
                // Detection is optional; never let a provider failure affect capture.
                return EmptyChildren;
            }
        }
    }
}
