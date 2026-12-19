using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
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

            public CachedRect(ReadOnlyRect physicalRect, IReadOnlyList<CachedRect>? children = null)
            {
                PhysicalRect = physicalRect;
                Children = children ?? Array.Empty<CachedRect>();
            }
        }

        private static readonly IReadOnlyList<CachedRect> EmptyChildren = Array.Empty<CachedRect>();
        private static readonly Condition ChildrenCondition =
            new NotCondition(new PropertyCondition(WindowPattern.WindowVisualStateProperty,
                WindowVisualState.Minimized));
        private const int MaximumDepth = 8;
        private const int MaximumElements = 2500;
        private static int _snapshotInProgress;

        // Published once from the UIA worker. Mouse events only read this immutable tree;
        // no COM/UI Automation calls are made from the WPF dispatcher thread.
        private IReadOnlyList<CachedRect> _elementSnapshot = EmptyChildren;

        public void Snapshot(ReadOnlyRect physicalFullScreenRect)
        {
            var visited = 0;
            var snapshot = GetChildren(AutomationElement.RootElement, physicalFullScreenRect, 0, ref visited);
            Interlocked.Exchange(ref _elementSnapshot, snapshot);
        }

        public void BeginSnapshot(ReadOnlyRect physicalFullScreenRect)
        {
            // A third-party UIA provider can stall a worker indefinitely. Do not
            // start another scanner on every capture while that provider recovers.
            if (Interlocked.CompareExchange(ref _snapshotInProgress, 1, 0) != 0) return;
            var thread = new Thread(() =>
            {
                try { Snapshot(physicalFullScreenRect); }
                catch { /* element detection is optional; rectangle capture still works */ }
                finally { Volatile.Write(ref _snapshotInProgress, 0); }
            }) { IsBackground = true, Name = "HandyScreenshot UIA", Priority = ThreadPriority.BelowNormal };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public ReadOnlyRect GetByPhysicalPoint(int physicalX, int physicalY)
        {
            var snapshot = Volatile.Read(ref _elementSnapshot);
            return GetAdjustRect(snapshot, physicalX, physicalY)?.PhysicalRect ?? ReadOnlyRect.Empty;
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
                var elements = parentElement.FindAll(TreeScope.Children, ChildrenCondition);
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
