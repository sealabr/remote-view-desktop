using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace RemoteView;

/// <summary>Imagem da tela remota, atualizada com os blocos recebidos e desenhada pela janela da sessão.</summary>
internal sealed unsafe class FrameCanvas : IDisposable
{
    private const int MaxSide = 32768;

    private readonly object _gate = new();
    private IntPtr _bits;
    private int _width;
    private int _height;
    private bool _disposed;

    public Size Size
    {
        get
        {
            lock (_gate)
            {
                return new Size(_width, _height);
            }
        }
    }

    /// <summary>Aplica um pacote gerado por <see cref="FrameEncoder"/>.</summary>
    public void ApplyTiles(byte[] payload)
    {
        var width = BitConverter.ToInt32(payload, 0);
        var height = BitConverter.ToInt32(payload, 4);
        var count = BitConverter.ToInt32(payload, 8);
        if (count < 0 || count > payload.Length / 12)
        {
            throw new InvalidDataException("Quadro inválido.");
        }

        var tiles = new Tile[count];
        var offset = 12;
        for (var i = 0; i < count; i++)
        {
            var area = new Rectangle(
                BitConverter.ToUInt16(payload, offset),
                BitConverter.ToUInt16(payload, offset + 2),
                BitConverter.ToUInt16(payload, offset + 4),
                BitConverter.ToUInt16(payload, offset + 6));
            var length = BitConverter.ToInt32(payload, offset + 8);
            offset += 12;
            if (length < 0 || length > payload.Length - offset || area.Right > width || area.Bottom > height)
            {
                throw new InvalidDataException("Quadro inválido.");
            }

            tiles[i] = new Tile { Area = area, Offset = offset, Length = length };
            offset += length;
        }

        Apply(payload, width, height, tiles);
    }

    /// <summary>Aplica uma tela inteira em JPEG, enviada por versões anteriores do aplicativo.</summary>
    public void ApplyFullImage(byte[] payload)
    {
        int width, height;
        using (var stream = new MemoryStream(payload, false))
        using (var image = Image.FromStream(stream, false, false))
        {
            width = image.Width;
            height = image.Height;
        }

        Apply(payload, width, height, new[]
        {
            new Tile { Area = new Rectangle(0, 0, width, height), Offset = 0, Length = payload.Length }
        });
    }

    private void Apply(byte[] payload, int width, int height, Tile[] tiles)
    {
        try
        {
            // A decodificação fica fora do lock, para não segurar o desenho da janela.
            Parallel.ForEach(tiles, tile => tile.Decode(payload));
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                Resize(width, height);
                foreach (var tile in tiles)
                {
                    tile.CopyTo(_bits, _width * 4);
                }
            }
        }
        finally
        {
            foreach (var tile in tiles)
            {
                tile.Dispose();
            }
        }
    }

    private void Resize(int width, int height)
    {
        if (width == _width && height == _height)
        {
            return;
        }

        if (width <= 0 || height <= 0 || width > MaxSide || height > MaxSide)
        {
            throw new InvalidDataException("Tamanho de tela inválido.");
        }

        NativeMemory.Free((void*)_bits);
        _bits = IntPtr.Zero;
        _width = 0;
        _height = 0;
        _bits = (IntPtr)NativeMemory.AllocZeroed((nuint)width * (nuint)height, 4);
        _width = width;
        _height = height;
    }

    public void Draw(Graphics graphics, Rectangle target)
    {
        lock (_gate)
        {
            if (_bits == IntPtr.Zero || target.Width <= 0 || target.Height <= 0)
            {
                return;
            }

            if (target.Width > _width || target.Height > _height)
            {
                using var bitmap = new Bitmap(_width, _height, _width * 4, PixelFormat.Format32bppRgb, _bits);
                graphics.InterpolationMode = InterpolationMode.Bilinear;
                graphics.DrawImage(bitmap, target);
                return;
            }

            // Para reduzir ou copiar, o GDI é bem mais rápido e nítido que o Graphics.DrawImage.
            var hdc = graphics.GetHdc();
            try
            {
                var header = Native.BITMAPINFOHEADER.TopDown32(_width, _height);
                Native.SetStretchBltMode(hdc, Native.HALFTONE);
                Native.SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
                Native.StretchDIBits(hdc, target.X, target.Y, target.Width, target.Height,
                    0, 0, _width, _height, _bits, ref header, 0, Native.SRCCOPY);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            NativeMemory.Free((void*)_bits);
            _bits = IntPtr.Zero;
            _width = 0;
            _height = 0;
        }
    }

    private sealed class Tile : IDisposable
    {
        private MemoryStream? _stream;
        private Bitmap? _bitmap;
        private BitmapData? _data;

        public Rectangle Area { get; init; }
        public int Offset { get; init; }
        public int Length { get; init; }

        public void Decode(byte[] payload)
        {
            _stream = new MemoryStream(payload, Offset, Length, false);
            _bitmap = new Bitmap(_stream);
            if (_bitmap.Width != Area.Width || _bitmap.Height != Area.Height)
            {
                throw new InvalidDataException("Quadro inválido.");
            }

            _data = _bitmap.LockBits(new Rectangle(Point.Empty, Area.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        }

        public void CopyTo(IntPtr target, int stride)
        {
            var length = Area.Width * 4L;
            for (var y = 0; y < Area.Height; y++)
            {
                var source = (byte*)_data!.Scan0 + (long)y * _data.Stride;
                var destination = (byte*)target + (long)(Area.Y + y) * stride + Area.X * 4L;
                Buffer.MemoryCopy(source, destination, length, length);
            }
        }

        public void Dispose()
        {
            if (_data != null)
            {
                _bitmap!.UnlockBits(_data);
            }

            _bitmap?.Dispose();
            _stream?.Dispose();
        }
    }
}
