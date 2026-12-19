using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace HandyScreenshot.Helpers
{
    // Encode one frame at a time with GDI+, then store its palette locally in the
    // animation. Frames are streamed to disk instead of accumulating in memory.
    public sealed class GifWriter : IDisposable
    {
        private readonly BinaryWriter _writer;
        private readonly int _width;
        private readonly int _height;
        private bool _disposed;
        public int FrameCount { get; private set; }

        public GifWriter(string path, int width, int height)
        {
            if (width < 1 || height < 1 || width > ushort.MaxValue || height > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(width), "錄影範圍大小無效。");
            _width = width;
            _height = height;
            _writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
            _writer.Write(Encoding.ASCII.GetBytes("GIF89a"));
            _writer.Write((ushort)width);
            _writer.Write((ushort)height);
            _writer.Write(new byte[] { 0x70, 0, 0 }); // No global color table.
            _writer.Write(new byte[] { 0x21, 0xFF, 11 });
            _writer.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            _writer.Write(new byte[] { 3, 1, 0, 0, 0 }); // Loop forever.
        }

        public void AddFrame(Bitmap bitmap, int delayMilliseconds)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(GifWriter));
            if (bitmap.Width != _width || bitmap.Height != _height)
                throw new ArgumentException("錄影影格大小必須一致。", nameof(bitmap));

            using var buffer = new MemoryStream();
            bitmap.Save(buffer, ImageFormat.Gif);
            buffer.Position = 6;
            using var reader = new BinaryReader(buffer);
            reader.ReadUInt16(); reader.ReadUInt16();
            var screenFlags = reader.ReadByte();
            reader.ReadByte(); reader.ReadByte();
            var paletteBits = screenFlags & 7;
            var palette = (screenFlags & 0x80) != 0
                ? reader.ReadBytes(3 * (1 << (paletteBits + 1))) : Array.Empty<byte>();

            while (buffer.Position < buffer.Length)
            {
                var marker = reader.ReadByte();
                if (marker == 0x21)
                {
                    reader.ReadByte();
                    SkipBlocks(reader);
                    continue;
                }
                if (marker != 0x2C) break;

                var descriptor = reader.ReadBytes(9);
                if (descriptor.Length != 9) throw new InvalidDataException("GIF 影格資料不完整。");
                if ((descriptor[8] & 0x80) != 0)
                {
                    paletteBits = descriptor[8] & 7;
                    palette = reader.ReadBytes(3 * (1 << (paletteBits + 1)));
                }
                if (palette.Length == 0) throw new InvalidDataException("GIF 影格缺少色盤。");
                descriptor[8] = (byte)((descriptor[8] & 0x78) | 0x80 | paletteBits);
                var delay = (ushort)Math.Clamp((int)Math.Round(delayMilliseconds / 10.0), 1, ushort.MaxValue);
                _writer.Write(new byte[] { 0x21, 0xF9, 4, 4 }); // Keep opaque frame until replaced.
                _writer.Write(delay);
                _writer.Write(new byte[] { 0, 0, 0x2C });
                _writer.Write(descriptor);
                _writer.Write(palette);
                _writer.Write(reader.ReadByte()); // LZW minimum code size.
                byte count;
                do
                {
                    count = reader.ReadByte();
                    _writer.Write(count);
                    _writer.Write(reader.ReadBytes(count));
                } while (count != 0);
                FrameCount++;
                return;
            }
            throw new InvalidDataException("無法編碼 GIF 影格。");
        }

        private static void SkipBlocks(BinaryReader reader)
        {
            byte count;
            while ((count = reader.ReadByte()) != 0) reader.ReadBytes(count);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _writer.Write((byte)0x3B); }
            finally { _writer.Dispose(); }
        }
    }
}
