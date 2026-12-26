using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HandyScreenshot.Common;
using HandyScreenshot.Helpers;
using static HandyScreenshot.Interop.NativeMethods;

namespace HandyScreenshot.Views
{
    public partial class RulerWindow : Window
    {
        public static RulerWindow? Current { get; private set; }
        private static readonly List<RulerWindow> Windows = new();
        private int _lengthPixels = 600;
        private bool _dragging;
        private double _rotationAngle;
        private bool _rotating, _updatingRotation;
        private Point _rotationCenter;
        private double _rotationStartAngle, _rotationStartPointerAngle;

        public static void ShowRuler(ReadOnlyRect selection)
        {
            if (Current != null) { Current.Activate(); return; }
            CreateRuler(selection.X, selection.Y);
        }
        private static RulerWindow CreateRuler(int x, int y, RulerWindow? source = null)
        {
            var window = new RulerWindow();
            if (source != null)
            {
                window._lengthPixels=source._lengthPixels;
                window._rotationAngle=source._rotationAngle;
                window.RulerSurface.UseCentimeters=source.RulerSurface.UseCentimeters;
                window.CentimeterMenu.IsChecked=source.RulerSurface.UseCentimeters;
            }
            var monitors = MonitorHelper.GetMonitorInfos();
            var monitor = monitors.FirstOrDefault(m => m.PhysicalScreenRect.Contains(x, y))
                ?? monitors.First(m => m.IsPrimaryScreen);
            window.ApplySize(monitor.ScaleX, monitor.ScaleY);
            window.Place(x, y, monitor);
            Current = window;
            window.Show();
            window.Activate();
            return window;
        }

        public static bool OwnsInput(int x, int y)
        {
            return Windows.Any(window => window.IsVisible && (window._dragging || window._rotating || window.IsMouseCaptureWithin || window.ContextMenu?.IsOpen == true || new Rect(window.RulerBody.RenderSize).Contains(window.RulerBody.PointFromScreen(new Point(x, y)))));
        }

        public RulerWindow()
        {
            InitializeComponent();
            Width = 600; Height = 72;
            Windows.Add(this);
            Activated += (_, _) => Current=this;
            RulerSurface.PositionChanged += pixel => UpdateLabel(pixel);
            Closed += (_, _) => { Windows.Remove(this); if (Current == this) Current = Windows.LastOrDefault(); };
            Loaded += (_, _) => ResizeLength(0);
            LocationChanged += (_, _) => RulerSurface.InvalidateVisual();
        }

        private void UpdateLabel(int? pixel = null) => PositionText.Text = RulerSurface.UseCentimeters
            ? $"{(pixel ?? _lengthPixels) / RulerSurface.PixelsPerCentimeter:0.00} cm · {_rotationAngle:0.#}°"
            : $"{pixel ?? _lengthPixels} px · {_rotationAngle:0.#}°";

        private void Centimeter_Click(object sender, RoutedEventArgs e)
        {
            RulerSurface.UseCentimeters = CentimeterMenu.IsChecked;
            RulerSurface.InvalidateVisual();
            UpdateLabel();
        }

        private MonitorInfo CurrentMonitor()
        {
            var monitors = MonitorHelper.GetMonitorInfos();
            var origin = PointToScreen(new Point(ActualWidth / 2, ActualHeight / 2));
            return monitors.FirstOrDefault(m => m.PhysicalScreenRect.Contains((int)origin.X, (int)origin.Y))
                ?? monitors.First(m => m.IsPrimaryScreen);
        }

        private void ApplySize(double scaleX, double scaleY)
        {
            var angle=_rotationAngle*Math.PI/180;
            var cos=Math.Abs(Math.Cos(angle)); var sin=Math.Abs(Math.Sin(angle));
            var axisScale=Math.Sqrt(Math.Pow(Math.Cos(angle)/scaleX,2)+Math.Pow(Math.Sin(angle)/scaleY,2));
            RulerBody.Width=_lengthPixels/axisScale; RulerBody.Height=72;
            RulerSurface.AxisPixelsPerDip=axisScale;
            RulerRotation.Angle=_rotationAngle;
            Width=RulerBody.Width*cos+RulerBody.Height*sin;
            Height=RulerBody.Width*sin+RulerBody.Height*cos;
            var sector=(int)Math.Floor((_rotationAngle+22.5)/45)%4;
            LengthGrip.Cursor=sector==0 ? Cursors.SizeWE : sector==1 ? Cursors.SizeNWSE : sector==2 ? Cursors.SizeNS : Cursors.SizeNESW;
            RulerSurface.InvalidateVisual();
            UpdateLabel();
        }

        private void Place(int x, int y, MonitorInfo monitor)
        {
            var work = monitor.PhysicalWorkArea;
            var width = (int)Math.Ceiling(Width / monitor.ScaleX);
            var height = (int)Math.Ceiling(Height / monitor.ScaleY);
            x = Math.Clamp(x, work.X, Math.Max(work.X, work.X + work.Width - width));
            y = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Y + work.Height - height));
            SetWindowPos(this.GetHandle(), IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void ResizeLength(int delta)
        {
            var monitor = CurrentMonitor();
            var angle=_rotationAngle*Math.PI/180; var cos=Math.Abs(Math.Cos(angle)); var sin=Math.Abs(Math.Sin(angle));
            var axisScale=Math.Sqrt(Math.Pow(Math.Cos(angle)/monitor.ScaleX,2)+Math.Pow(Math.Sin(angle)/monitor.ScaleY,2));
            var availableX=cos<.0001 ? double.PositiveInfinity : (monitor.PhysicalWorkArea.Width*monitor.ScaleX-72*sin)/cos;
            var availableY=sin<.0001 ? double.PositiveInfinity : (monitor.PhysicalWorkArea.Height*monitor.ScaleY-72*cos)/sin;
            var maximum = Math.Max(1,(int)Math.Floor(Math.Min(availableX,availableY)*axisScale));
            var minimum = (int)Math.Ceiling(240*axisScale);
            _lengthPixels = Math.Clamp(_lengthPixels + delta, Math.Min(minimum, maximum), maximum);
            var origin = PointToScreen(new Point());
            ApplySize(monitor.ScaleX, monitor.ScaleY);
            Place((int)Math.Round(origin.X), (int)Math.Round(origin.Y), monitor);
        }

        private void VerticalRuler_Click(object sender, RoutedEventArgs e)
        {
            SetRotation(Math.Abs(_rotationAngle%180-90)<.1 ? 0 : 90);
        }
        private void ResetRotation_Click(object sender, RoutedEventArgs e) => SetRotation(0);
        private void SetRotation(double angle)
        {
            var center=RulerBody.PointToScreen(new Point(RulerBody.ActualWidth/2,RulerBody.ActualHeight/2));
            ApplyRotation(angle,center);
        }
        private void ApplyRotation(double angle,Point center)
        {
            _rotationAngle=((angle%360)+360)%360;
            ResizeLength(0);
            UpdateLayout();
            var after=RulerBody.PointToScreen(new Point(RulerBody.ActualWidth/2,RulerBody.ActualHeight/2));
            var origin=PointToScreen(new Point());
            SetWindowPos(this.GetHandle(),IntPtr.Zero,(int)Math.Round(origin.X+center.X-after.X),(int)Math.Round(origin.Y+center.Y-after.Y),0,0,SWP_NOSIZE|SWP_NOZORDER|SWP_NOACTIVATE);
        }
        private void Rotation_Started(object sender,DragStartedEventArgs e)
        {
            _rotationCenter=RulerBody.PointToScreen(new Point(RulerBody.ActualWidth/2,RulerBody.ActualHeight/2));
            var mouse=Win32Helper.GetPhysicalMousePosition();
            _rotationStartPointerAngle=Math.Atan2(mouse.Y-_rotationCenter.Y,mouse.X-_rotationCenter.X)*180/Math.PI;
            _rotationStartAngle=_rotationAngle; _rotating=true;
        }
        private void RotateToward(Point mouse)
        {
            if(!_rotating || _updatingRotation || (mouse-_rotationCenter).Length<12)return;
            var pointerAngle=Math.Atan2(mouse.Y-_rotationCenter.Y,mouse.X-_rotationCenter.X)*180/Math.PI;
            var delta=pointerAngle-_rotationStartPointerAngle;
            _updatingRotation=true;
            try { ApplyRotation(_rotationStartAngle+delta,_rotationCenter); }
            finally { _updatingRotation=false; }
        }
        private void Rotation_Delta(object sender,DragDeltaEventArgs e)
        {
            var mouse=Win32Helper.GetPhysicalMousePosition(); RotateToward(new Point(mouse.X,mouse.Y));
        }
        private void Rotation_Completed(object sender,DragCompletedEventArgs e)
        {
            _rotating=false;
            if(e.Canceled)ApplyRotation(_rotationStartAngle,_rotationCenter);
        }
        private void AddRuler_Click(object sender, RoutedEventArgs e)
        {
            var origin=PointToScreen(new Point());
            CreateRuler((int)origin.X+24,(int)origin.Y+24,this);
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            if (IsLoaded) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (IsLoaded) ResizeLength(0);
            }));
        }

        private void DragRuler(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            _dragging=true; try { DragMove(); } finally { _dragging=false; } e.Handled=true;
        }

        private void Resize_Delta(object sender, DragDeltaEventArgs e)
        {
            ResizeLength((int)Math.Round(e.HorizontalChange*RulerSurface.AxisPixelsPerDip));
        }
        private void Resize_Wheel(object sender, MouseWheelEventArgs e) { ResizeLength(e.Delta > 0 ? 50 : -50); e.Handled = true; }
        private void Close_Click(object sender, RoutedEventArgs e) => Close();
        private void Ruler_KeyDown(object sender, KeyEventArgs e)
        {
            if(e.Key!=Key.Escape)return;
            e.Handled=true;
            if(_rotating)RotationGrip.CancelDrag(); else Close();
        }
    }
}
