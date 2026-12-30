using System.Drawing.Imaging;

namespace RemoteView;

/// <summary>
/// Captura a tela, compara com o último quadro enviado e gera um pacote só com os blocos que mudaram.
/// Deve ser usado e descartado na mesma thread.
/// </summary>
internal sealed class FrameEncoder : IDisposable
{
    // Múltiplo de 16, para as emendas entre blocos JPEG não aparecerem.
    private const int TileSize = 64;

    // Limita a altura de cada retângulo, para dividir a compressão entre os núcleos.
    private const int MaxRectRows = 4;

    // Blocos parados são reenviados com mais nitidez, aos poucos, para não atrapalhar o movimento.
    private const int SharpQuality = 85;
    private const int SharpDelayMs = 500;
    private const int SharpTilesPerFrame = 96;

    private static readonly ParallelOptions Parallelism = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1)
    };

    private DibSurface? _screen;
    private DibSurface? _scaled;
    private byte[] _previous = Array.Empty<byte>();
    private bool[] _changed = Array.Empty<bool>();
    private bool[] _sharpen = Array.Empty<bool>();
    private bool[] _blurred = Array.Empty<bool>();
    private long[] _changedAt = Array.Empty<long>();
    private int _width;
    private int _height;
    private int _columns;
    private int _rows;

    /// <summary>Retorna o próximo pacote, ou null se não há nada novo para enviar.</summary>
    public byte[]? Next(Rectangle bounds, double scale, int quality)
    {
        var frame = Grab(bounds, scale);
        if (frame == null)
        {
            return null;
        }

        var isNew = Prepare(frame);
        Parallel.For(0, _rows, Parallelism, row => CompareRow(frame, row, isNew));

        var now = Environment.TickCount64;
        var changedCount = 0;
        for (var i = 0; i < _changed.Length; i++)
        {
            if (_changed[i])
            {
                changedCount++;
                _changedAt[i] = now;
                _blurred[i] = quality < SharpQuality;
            }
        }

        var jobs = new List<(Rectangle Area, int Quality)>();
        CollectRects(_changed, quality, jobs);
        if (changedCount <= _changed.Length / 4 && MarkSharpen(now))
        {
            CollectRects(_sharpen, SharpQuality, jobs);
        }

        return jobs.Count == 0 ? null : BuildPacket(frame, jobs);
    }

    private DibSurface? Grab(Rectangle bounds, double scale)
    {
        Resize(ref _screen, bounds.Width, bounds.Height);
        if (!ScreenCapture.CopyTo(_screen!, bounds))
        {
            // Tela de bloqueio ou aviso do UAC: mantém o último quadro.
            return null;
        }

        if (scale >= 0.999)
        {
            return _screen;
        }

        Resize(ref _scaled,
            Math.Max(1, (int)Math.Round(bounds.Width * scale)),
            Math.Max(1, (int)Math.Round(bounds.Height * scale)));
        Native.SetStretchBltMode(_scaled!.Dc, Native.HALFTONE);
        Native.SetBrushOrgEx(_scaled.Dc, 0, 0, IntPtr.Zero);
        Native.StretchBlt(_scaled.Dc, 0, 0, _scaled.Width, _scaled.Height,
            _screen!.Dc, 0, 0, _screen.Width, _screen.Height, Native.SRCCOPY);
        Native.GdiFlush();
        return _scaled;
    }

    private static void Resize(ref DibSurface? surface, int width, int height)
    {
        if (surface != null && surface.Width == width && surface.Height == height)
        {
            return;
        }

        surface?.Dispose();
        surface = null;
        surface = new DibSurface(width, height);
    }

    private bool Prepare(DibSurface frame)
    {
        if (frame.Width == _width && frame.Height == _height)
        {
            return false;
        }

        _width = frame.Width;
        _height = frame.Height;
        _columns = (_width + TileSize - 1) / TileSize;
        _rows = (_height + TileSize - 1) / TileSize;
        _previous = new byte[frame.Stride * _height];
        _changed = new bool[_columns * _rows];
        _sharpen = new bool[_columns * _rows];
        _blurred = new bool[_columns * _rows];
        _changedAt = new long[_columns * _rows];
        return true;
    }

    private unsafe void CompareRow(DibSurface frame, int row, bool isNew)
    {
        var stride = frame.Stride;
        var current = new ReadOnlySpan<byte>((void*)frame.Bits, stride * _height);
        var previous = _previous.AsSpan();
        var top = row * TileSize;
        var bottom = Math.Min(_height, top + TileSize);

        for (var column = 0; column < _columns; column++)
        {
            var left = column * TileSize * 4;
            var length = Math.Min(stride - left, TileSize * 4);
            var changed = isNew;
            for (var y = top; y < bottom; y++)
            {
                var source = current.Slice(y * stride + left, length);
                var target = previous.Slice(y * stride + left, length);
                if (changed || !source.SequenceEqual(target))
                {
                    changed = true;
                    source.CopyTo(target);
                }
            }

            _changed[row * _columns + column] = changed;
        }
    }

    private bool MarkSharpen(long now)
    {
        var count = 0;
        for (var i = 0; i < _blurred.Length && count < SharpTilesPerFrame; i++)
        {
            if (_blurred[i] && now - _changedAt[i] >= SharpDelayMs)
            {
                _blurred[i] = false;
                _sharpen[i] = true;
                count++;
            }
        }

        return count > 0;
    }

    /// <summary>Junta blocos vizinhos em retângulos e limpa as marcas usadas.</summary>
    private void CollectRects(bool[] marks, int quality, List<(Rectangle, int)> jobs)
    {
        for (var row = 0; row < _rows; row++)
        {
            for (var column = 0; column < _columns; column++)
            {
                if (!marks[row * _columns + column])
                {
                    continue;
                }

                var endColumn = column + 1;
                while (endColumn < _columns && marks[row * _columns + endColumn])
                {
                    endColumn++;
                }

                var width = endColumn - column;
                var endRow = row + 1;
                while (endRow < _rows && endRow - row < MaxRectRows &&
                       marks.AsSpan(endRow * _columns + column, width).IndexOf(false) < 0)
                {
                    endRow++;
                }

                for (var y = row; y < endRow; y++)
                {
                    marks.AsSpan(y * _columns + column, width).Clear();
                }

                jobs.Add((Rectangle.FromLTRB(
                    column * TileSize,
                    row * TileSize,
                    Math.Min(_width, endColumn * TileSize),
                    Math.Min(_height, endRow * TileSize)), quality));
            }
        }
    }

    private static byte[] BuildPacket(DibSurface frame, List<(Rectangle Area, int Quality)> jobs)
    {
        var images = new byte[jobs.Count][];
        Parallel.For(0, jobs.Count, Parallelism, i =>
        {
            var (area, quality) = jobs[i];
            var start = frame.Bits + area.Y * frame.Stride + area.X * 4;
            using var bitmap = new Bitmap(area.Width, area.Height, frame.Stride, PixelFormat.Format32bppRgb, start);
            images[i] = ScreenCapture.ToJpeg(bitmap, quality);
        });

        using var stream = new MemoryStream(12 + images.Sum(image => image.Length + 12));
        using var writer = new BinaryWriter(stream);
        writer.Write(frame.Width);
        writer.Write(frame.Height);
        writer.Write(jobs.Count);
        for (var i = 0; i < jobs.Count; i++)
        {
            var area = jobs[i].Area;
            writer.Write((ushort)area.X);
            writer.Write((ushort)area.Y);
            writer.Write((ushort)area.Width);
            writer.Write((ushort)area.Height);
            writer.Write(images[i].Length);
            writer.Write(images[i]);
        }

        writer.Flush();
        return stream.ToArray();
    }

    public void Dispose()
    {
        _screen?.Dispose();
        _scaled?.Dispose();
    }
}
