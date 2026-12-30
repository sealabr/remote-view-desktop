using System.Drawing.Imaging;

namespace RemoteView;

internal static class ScreenCapture
{
    private static readonly ImageCodecInfo JpegCodec = ImageCodecInfo.GetImageEncoders()
        .First(c => c.FormatID == ImageFormat.Jpeg.Guid);

    public static Rectangle PrimaryBounds => Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);

    public static List<(string Name, Rectangle Bounds)> Monitors()
    {
        var list = new List<(string, Rectangle)>();
        var screens = Screen.AllScreens;
        for (var i = 0; i < screens.Length; i++)
        {
            var screen = screens[i];
            var label = screen.Primary ? $"Tela {i + 1} (principal)" : $"Tela {i + 1}";
            list.Add((label, screen.Bounds));
        }

        if (screens.Length > 1)
        {
            list.Add(("Todas as telas", SystemInformation.VirtualScreen));
        }

        return list;
    }

    public static bool CopyTo(DibSurface target, Rectangle bounds)
    {
        var screen = Native.GetDC(IntPtr.Zero);
        try
        {
            return Native.BitBlt(target.Dc, 0, 0, bounds.Width, bounds.Height, screen, bounds.X, bounds.Y, Native.SRCCOPY);
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
            Native.GdiFlush();
        }
    }

    public static byte[] ToJpeg(Bitmap bitmap, long quality)
    {
        using var stream = new MemoryStream();
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);
        bitmap.Save(stream, JpegCodec, parameters);
        return stream.ToArray();
    }
}

/// <summary>
/// Imagem 32 bits com acesso direto à memória. Deve ser criada, usada e descartada na mesma thread.
/// </summary>
internal sealed class DibSurface : IDisposable
{
    private readonly IntPtr _bitmap;
    private readonly IntPtr _previousObject;

    public DibSurface(int width, int height)
    {
        Width = width;
        Height = height;
        Dc = Native.CreateCompatibleDC(IntPtr.Zero);
        var header = Native.BITMAPINFOHEADER.TopDown32(width, height);
        _bitmap = Native.CreateDIBSection(Dc, ref header, 0, out var bits, IntPtr.Zero, 0);
        if (_bitmap == IntPtr.Zero)
        {
            Native.DeleteDC(Dc);
            throw new InvalidOperationException("Não foi possível criar a imagem de captura.");
        }

        Bits = bits;
        _previousObject = Native.SelectObject(Dc, _bitmap);
    }

    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;
    public IntPtr Dc { get; }
    public IntPtr Bits { get; }

    public void Dispose()
    {
        Native.SelectObject(Dc, _previousObject);
        Native.DeleteObject(_bitmap);
        Native.DeleteDC(Dc);
    }
}
