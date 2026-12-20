using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Bitmap = System.Drawing.Bitmap;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace HandyScreenshot.Views
{
    /// <summary>A lightweight reference-board canvas for arranging image copies.</summary>
    internal sealed class PuzzleBoardForm : Form
    {
        private static PuzzleBoardForm? _instance;
        private readonly BoardCanvas _canvas;
        private readonly List<BoardImage> _images = new();
        private readonly ContextMenuStrip _menu = new();
        private bool _disposed;

        private PuzzleBoardForm()
        {
            Text = "拼圖畫布";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(640, 420);
            Size = new Size(1100, 760);
            BackColor = Color.FromArgb(26, 26, 26);
            KeyPreview = true;
            AllowDrop = true;
            _canvas = new BoardCanvas(this) { Dock = DockStyle.Fill, BackColor = Color.FromArgb(25, 25, 25) };
            Controls.Add(_canvas);
            _menu.Items.Add("貼上圖片（Ctrl+V）", null, (_, _) => PasteFromClipboard());
            _menu.Items.Add("加入圖片檔…", null, (_, _) => AddFiles());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("排列：自動整理", null, (_, _) => ArrangeImages());
            _menu.Items.Add("清空畫布", null, (_, _) => ClearImages());
            _canvas.ContextMenuStrip = _menu;
            DragEnter += Board_DragEnter;
            DragDrop += Board_DragDrop;
            _canvas.DragEnter += Board_DragEnter;
            _canvas.DragDrop += Board_DragDrop;
            FormClosed += (_, _) =>
            {
                _disposed = true;
                foreach (var image in _images) image.Bitmap.Dispose();
                _images.Clear();
                _menu.Dispose();
                if (ReferenceEquals(_instance, this)) _instance = null;
            };
        }

        public static void AddImage(Bitmap source)
        {
            if (source == null) return;
            var board = _instance;
            if (board == null || board.IsDisposed)
            {
                board = new PuzzleBoardForm();
                _instance = board;
                board.Show();
            }
            else
            {
                if (!board.Visible) board.Show();
                if (board.WindowState == FormWindowState.Minimized) board.WindowState = FormWindowState.Normal;
                board.Activate();
            }
            board.AddBitmapCopy(source);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.V) { PasteFromClipboard(); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete) { RemoveSelected(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.O) { AddFiles(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        private void AddBitmapCopy(Bitmap source)
        {
            if (_disposed) return;
            var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(copy))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.DrawImageUnscaled(source, 0, 0);
            }
            AddOwnedBitmap(copy, new Point(40 + (_images.Count * 24) % 260, 40 + (_images.Count * 24) % 220));
        }

        private void AddOwnedBitmap(Bitmap bitmap, Point position)
        {
            var maxWidth = Math.Max(120, _canvas.ClientSize.Width / 2);
            var maxHeight = Math.Max(100, _canvas.ClientSize.Height / 2);
            var scale = Math.Min(1.0, Math.Min((double)maxWidth / bitmap.Width, (double)maxHeight / bitmap.Height));
            var display = new Size(Math.Max(1, (int)(bitmap.Width * scale)), Math.Max(1, (int)(bitmap.Height * scale)));
            _images.Add(new BoardImage(bitmap, new Rectangle(position, display)));
            _canvas.Invalidate();
        }

        private void PasteFromClipboard()
        {
            try
            {
                if (!Clipboard.ContainsImage()) return;
                using var image = Clipboard.GetImage();
                if (image == null) return;
                using var temporary = new Bitmap(image);
                AddBitmapCopy(temporary);
                Activate();
            }
            catch (Exception ex) { MessageBox.Show(this, "無法貼上圖片：" + ex.Message, "拼圖畫布", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void AddFiles()
        {
            using var dialog = new OpenFileDialog { Title = "加入圖片", Filter = "圖片檔|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有檔案|*.*", Multiselect = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            foreach (var path in dialog.FileNames)
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var source = Image.FromStream(stream);
                    using var bitmap = new Bitmap(source);
                    AddBitmapCopy(bitmap);
                }
                catch (Exception ex) { MessageBox.Show(this, $"無法載入圖片：{Path.GetFileName(path)}\n{ex.Message}", "拼圖畫布", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        private void Board_DragEnter(object? sender, DragEventArgs e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

        private void Board_DragDrop(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files) return;
            foreach (var path in files.Where(File.Exists))
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var source = Image.FromStream(stream);
                    using var bitmap = new Bitmap(source);
                    AddBitmapCopy(bitmap);
                }
                catch { }
            }
        }

        private void ArrangeImages()
        {
            var x = 24; var y = 24; var rowHeight = 0;
            foreach (var item in _images)
            {
                if (x + item.Bounds.Width > _canvas.ClientSize.Width - 20 && x > 24) { x = 24; y += rowHeight + 22; rowHeight = 0; }
                item.Bounds = new Rectangle(x, y, item.Bounds.Width, item.Bounds.Height);
                x += item.Bounds.Width + 18;
                rowHeight = Math.Max(rowHeight, item.Bounds.Height);
            }
            _canvas.Invalidate();
        }

        private void RemoveSelected()
        {
            var selected = _images.Where(item => item.Selected).ToArray();
            foreach (var item in selected) { _images.Remove(item); item.Bitmap.Dispose(); }
            _canvas.Invalidate();
        }

        private void ClearImages()
        {
            foreach (var image in _images) image.Bitmap.Dispose();
            _images.Clear();
            _canvas.Invalidate();
        }

        private sealed class BoardImage
        {
            public Bitmap Bitmap { get; }
            public Rectangle Bounds { get; set; }
            public bool Selected { get; set; }
            public BoardImage(Bitmap bitmap, Rectangle bounds) { Bitmap = bitmap; Bounds = bounds; }
        }

        private sealed class BoardCanvas : Control
        {
            private readonly PuzzleBoardForm _owner;
            private BoardImage? _dragging;
            private Point _dragOffset;
            private Point _mouseDown;
            private bool _dragMoved;
            public BoardCanvas(PuzzleBoardForm owner) { _owner = owner; DoubleBuffered = true; ResizeRedraw = true; TabStop = true; }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.None;
                using (var grid = new Pen(Color.FromArgb(35, 255, 255, 255)))
                {
                    for (var x = 0; x < ClientSize.Width; x += 40) e.Graphics.DrawLine(grid, x, 0, x, ClientSize.Height);
                    for (var y = 0; y < ClientSize.Height; y += 40) e.Graphics.DrawLine(grid, 0, y, ClientSize.Width, y);
                }
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                foreach (var item in _owner._images)
                {
                    var bounds = item.Bounds;
                    using var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
                    e.Graphics.FillRectangle(shadow, bounds.X + 5, bounds.Y + 6, bounds.Width, bounds.Height);
                    e.Graphics.DrawImage(item.Bitmap, bounds);
                    using var border = new Pen(item.Selected ? Color.FromArgb(45, 140, 255) : Color.FromArgb(75, 75, 75), item.Selected ? 2 : 1);
                    e.Graphics.DrawRectangle(border, bounds.X, bounds.Y, Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                Focus();
                if (e.Button != MouseButtons.Left) return;
                _mouseDown = e.Location;
                _dragging = _owner._images.LastOrDefault(item => item.Bounds.Contains(e.Location));
                foreach (var image in _owner._images) image.Selected = ReferenceEquals(image, _dragging);
                if (_dragging != null)
                {
                    _dragOffset = new Point(e.X - _dragging.Bounds.X, e.Y - _dragging.Bounds.Y);
                    _owner._images.Remove(_dragging); _owner._images.Add(_dragging);
                }
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (_dragging == null || e.Button != MouseButtons.Left) return;
                if (!_dragMoved && Math.Abs(e.X - _mouseDown.X) + Math.Abs(e.Y - _mouseDown.Y) > 3) _dragMoved = true;
                if (_dragMoved) { _dragging.Bounds = new Rectangle(e.X - _dragOffset.X, e.Y - _dragOffset.Y, _dragging.Bounds.Width, _dragging.Bounds.Height); Invalidate(); }
            }

            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = null; _dragMoved = false; }
        }
    }
}
