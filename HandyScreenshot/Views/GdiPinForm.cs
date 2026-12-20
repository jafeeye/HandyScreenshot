using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using HandyScreenshot.Helpers;
using Microsoft.Win32;
using static HandyScreenshot.Interop.NativeMethods;
using Bitmap = System.Drawing.Bitmap;
using Color = System.Drawing.Color;
using Form = System.Windows.Forms.Form;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace HandyScreenshot.Views
{
    /// <summary>
    /// A lightweight GDI+ top-level pin window. The WPF screenshot image is copied
    /// once into a GDI bitmap and WPF does not retain a per-pin composition tree.
    /// </summary>
    internal sealed class GdiPinForm : Form
    {
        private static readonly List<GdiPinForm> SelectedPins = new();
        private readonly Bitmap _image;
        private readonly PinCanvas _picture;
        private readonly CheckBox _selectionBox;
        private readonly ContextMenuStrip _contextMenu;
        private readonly ToolStripMenuItem _topmostItem;
        private readonly ToolStripMenuItem _horizontalItem;
        private readonly ToolStripMenuItem _horizontalStretchItem;
        private readonly ToolStripMenuItem _verticalItem;
        private readonly ToolStripMenuItem _verticalStretchItem;
        private readonly ToolStripMenuItem _clearSelectionItem;
        private bool _saving;
        private bool _disposedImage;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }
        private const uint WM_NCLBUTTONDOWN = 0x00A1;
        private static readonly IntPtr HTCAPTION = new(2);
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        public GdiPinForm(BitmapSource source, int left, int top)
        {
            _image = CreateGdiBitmap(source);
            _picture = new PinCanvas
            {
                Dock = DockStyle.Fill,
                Image = _image,
                BackColor = Color.Black,
                ContextMenuStrip = null
            };

            _selectionBox = new CheckBox
            {
                AutoSize = true,
                Text = string.Empty,
                BackColor = Color.White,
                Location = new Point(7, 7),
                Visible = false,
                UseVisualStyleBackColor = false,
                AccessibleName = "選取釘選圖片"
            };
            _selectionBox.CheckedChanged += (_, _) =>
            {
                if (_selectionBox.Checked)
                {
                    if (!SelectedPins.Contains(this)) SelectedPins.Add(this);
                }
                else SelectedPins.Remove(this);
                _picture.Selected = _selectionBox.Checked;
                _picture.Invalidate();
            };
            _picture.MouseDown += Picture_MouseDown;
            _picture.MouseEnter += (_, _) => _selectionBox.Visible = true;
            _picture.MouseLeave += (_, _) => HideSelectionIfOutside();
            _picture.MouseWheel += Picture_MouseWheel;

            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.Add("複製", null, async (_, _) => await CopyAsync());
            _contextMenu.Items.Add("另存新檔…", null, async (_, _) => await SaveAsync());
            _contextMenu.Items.Add("加入拼圖畫布", null, (_, _) => PuzzleBoardForm.AddImage(_image));
            _contextMenu.Items.Add(new ToolStripSeparator());
            _horizontalItem = AddArrangeItem("選取圖片水平並排", true, false);
            _horizontalStretchItem = AddArrangeItem("水平並排並拉伸至第一張大小", true, true);
            _verticalItem = AddArrangeItem("選取圖片垂直並排", false, false);
            _verticalStretchItem = AddArrangeItem("垂直並排並拉伸至第一張大小", false, true);
            _clearSelectionItem = new ToolStripMenuItem("取消所有選取", null, (_, _) => ClearSelection());
            _contextMenu.Items.Add(_clearSelectionItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            var opacity = new ToolStripMenuItem("不透明度");
            foreach (var value in new[] { 100, 80, 50 })
            {
                var item = new ToolStripMenuItem(value + "%") { Tag = value };
                item.Click += (_, _) => Opacity = (int)item.Tag / 100.0;
                opacity.DropDownItems.Add(item);
            }
            _contextMenu.Items.Add(opacity);
            _topmostItem = new ToolStripMenuItem("最上層顯示") { CheckOnClick = true, Checked = true };
            _topmostItem.CheckedChanged += (_, _) => TopMost = _topmostItem.Checked;
            _contextMenu.Items.Add(_topmostItem);
            _contextMenu.Items.Add("重設大小", null, (_, _) => SetPhysicalBounds(left, top, _image.Width, _image.Height));
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add("關閉", null, (_, _) => Close());
            _contextMenu.Opening += (_, _) => UpdateMenuState();
            _picture.ContextMenuStrip = _contextMenu;

            Controls.Add(_picture);
            Controls.Add(_selectionBox);
            _selectionBox.BringToFront();
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            Text = "HandyScreenshot Pin";
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(_image.Width, _image.Height);
            MinimumSize = new Size(1, 1);
            BackColor = Color.Black;
            DoubleBuffered = true;

            // Set the HWND in physical pixels so the image is exactly pixel-sized
            // regardless of the current display's WPF DPI scale.
            SetPhysicalBounds(left, top, _image.Width, _image.Height);
            FormClosed += (_, _) =>
            {
                SelectedPins.Remove(this);
                _picture.Image = null;
                if (!_disposedImage) { _image.Dispose(); _disposedImage = true; }
                _contextMenu.Dispose();
            };
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.W) { Close(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.C) { _ = CopyAsync(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { _ = SaveAsync(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        private ToolStripMenuItem AddArrangeItem(string text, bool horizontal, bool stretch)
        {
            var item = new ToolStripMenuItem(text) { Enabled = false };
            item.Click += (_, _) => ArrangeSelected(horizontal, stretch);
            _contextMenu.Items.Add(item);
            return item;
        }

        private void UpdateMenuState()
        {
            _topmostItem.Checked = TopMost;
            var canArrange = _selectionBox.Checked && SelectedPins.Count >= 2;
            _horizontalItem.Enabled = canArrange;
            _horizontalStretchItem.Enabled = canArrange;
            _verticalItem.Enabled = canArrange;
            _verticalStretchItem.Enabled = canArrange;
            _clearSelectionItem.Enabled = SelectedPins.Count > 0;
        }

        private void Picture_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks > 1) { Close(); return; }
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, IntPtr.Zero);
        }

        private void Picture_MouseWheel(object? sender, MouseEventArgs e) => Zoom(e.Delta);

        private void Zoom(int delta)
        {
            if (delta == 0 || IsDisposed) return;
            var bounds = GetPhysicalBounds();
            var factor = delta > 0 ? 1.1 : 0.9;
            var width = Math.Max(1, (int)Math.Round(bounds.Width * factor));
            var height = Math.Max(1, (int)Math.Round(bounds.Height * factor));
            factor = Math.Max(factor, Math.Max(50.0 / bounds.Width, 50.0 / bounds.Height));
            width = Math.Max(50, (int)Math.Round(bounds.Width * factor));
            height = Math.Max(50, (int)Math.Round(bounds.Height * factor));
            SetPhysicalBounds(bounds.Left, bounds.Top, width, height);
        }

        private void SetPhysicalBounds(int left, int top, int width, int height)
        {
            if (!IsHandleCreated) CreateHandle();
            SetWindowPos(Handle, IntPtr.Zero, left, top, Math.Max(1, width), Math.Max(1, height), SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private Rectangle GetPhysicalBounds()
        {
            if (GetWindowRect(Handle, out var rect)) return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return Bounds;
        }

        private async System.Threading.Tasks.Task CopyAsync()
        {
            if (_saving || IsDisposed) return;
            _saving = true;
            try { await ClipboardService.CopyImageAsync(CreateWpfBitmap(_image)); }
            catch (Exception ex) { System.Windows.MessageBox.Show("圖片仍保留在釘圖視窗，請重試複製或另存圖片。\n" + ex.Message, "圖片複製失敗", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _saving = false; }
        }

        private async System.Threading.Tasks.Task SaveAsync()
        {
            if (_saving || IsDisposed) return;
            var dialog = ImageSaveService.CreateDialog();
            if (dialog.ShowDialog() != true) return;
            _saving = true;
            Enabled = false;
            Cursor = Cursors.WaitCursor;
            try { await ImageSaveService.SaveAsync(CreateWpfBitmap(_image), dialog.FileName); }
            catch (Exception ex) { System.Windows.MessageBox.Show("儲存失敗：" + ex.Message, "圖片儲存", MessageBoxButton.OK, MessageBoxImage.Warning); }
            finally { _saving = false; Enabled = true; Cursor = Cursors.Default; }
        }

        private static Bitmap CreateGdiBitmap(BitmapSource source)
        {
            var converted = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            converted.Freeze();
            var bitmap = new Bitmap(source.PixelWidth, source.PixelHeight, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { converted.CopyPixels(new System.Windows.Int32Rect(0, 0, bitmap.Width, bitmap.Height), data.Scan0, Math.Abs(data.Stride) * bitmap.Height, data.Stride); }
            catch { bitmap.UnlockBits(data); bitmap.Dispose(); throw; }
            bitmap.UnlockBits(data);
            return bitmap;
        }

        private static BitmapSource CreateWpfBitmap(Bitmap bitmap)
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var length = checked(Math.Abs(data.Stride) * bitmap.Height);
                var pixels = new byte[length];
                Marshal.Copy(data.Scan0, pixels, 0, length);
                var source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96,
                    System.Windows.Media.PixelFormats.Bgra32, null, pixels, data.Stride);
                source.Freeze();
                return source;
            }
            finally { bitmap.UnlockBits(data); }
        }

        private void HideSelectionIfOutside()
        {
            if (!_selectionBox.Checked && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
                _selectionBox.Visible = false;
        }

        private void ClearSelection()
        {
            foreach (var pin in SelectedPins.ToArray()) pin._selectionBox.Checked = false;
        }

        private void ArrangeSelected(bool horizontal, bool stretch)
        {
            if (!_selectionBox.Checked || SelectedPins.Count < 2) return;
            var pins = SelectedPins.ToArray();
            var first = pins[0].GetPhysicalBounds();
            var left = first.Left;
            var top = first.Top;
            foreach (var pin in pins)
            {
                var bounds = pin.GetPhysicalBounds();
                var width = stretch ? first.Width : bounds.Width;
                var height = stretch ? first.Height : bounds.Height;
                pin.SetPhysicalBounds(left, top, width, height);
                if (horizontal) left += width + 8;
                else top += height + 8;
            }
        }

        private sealed class PinCanvas : Control
        {
            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public Image? Image { get; set; }
            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public bool Selected { get; set; }
            public PinCanvas() { DoubleBuffered = true; ResizeRedraw = true; TabStop = true; }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Image != null)
                {
                    e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(Image, ClientRectangle);
                }
                e.Graphics.PageUnit = GraphicsUnit.Pixel;
                var width = Selected ? 3 : 1;
                using var pen = new Pen(Color.FromArgb(45, 140, 255), width);
                var inset = width / 2f;
                e.Graphics.DrawRectangle(pen, inset, inset, Math.Max(0, ClientSize.Width - width), Math.Max(0, ClientSize.Height - width));
            }
        }
    }
}
