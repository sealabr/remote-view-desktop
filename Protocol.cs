using System.Net.Sockets;
using System.Text;

namespace RemoteView;

internal static class Protocol
{
    public const int TcpPort = 47821;
    public const int UdpPort = 47822;
    public const string DiscoveryPrefix = "RVDISC";
    public const int MaxPayload = 20_000_000;

    public const byte AuthChallenge = 1;
    public const byte AuthResponse = 2;
    public const byte AuthOk = 3;
    public const byte AuthFail = 4;
    public const byte Frame = 5;
    public const byte MouseMove = 6;
    public const byte MouseButton = 7;
    public const byte MouseWheel = 8;
    public const byte Key = 9;
    public const byte Clipboard = 10;
    public const byte Ping = 11;
    public const byte Pong = 12;
    public const byte ScreenInfo = 13;
    public const byte Disconnect = 14;
    public const byte Quality = 15;
    public const byte ConfirmWait = 16;
    public const byte Tiles = 17;
    public const byte FrameAck = 18;

    // Quadros enviados sem confirmação. Limita o atraso quando a rede ou o outro PC não acompanham.
    public const int MaxFramesInFlight = 3;

    public static void WriteMessage(NetworkStream stream, byte type, byte[] payload)
    {
        var header = new byte[5];
        header[0] = type;
        BitConverter.GetBytes(payload.Length).CopyTo(header, 1);
        stream.Write(header, 0, 5);
        if (payload.Length > 0)
        {
            stream.Write(payload, 0, payload.Length);
        }

        stream.Flush();
    }

    public static (byte Type, byte[] Payload) ReadMessage(NetworkStream stream)
    {
        var header = ReadExact(stream, 5);
        var length = BitConverter.ToInt32(header, 1);
        if (length < 0 || length > MaxPayload)
        {
            throw new InvalidDataException("Pacote inválido.");
        }

        var payload = length == 0 ? Array.Empty<byte>() : ReadExact(stream, length);
        return (header[0], payload);
    }

    public static byte[] ReadExact(NetworkStream stream, int count)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = stream.Read(buffer, offset, count - offset);
            if (read <= 0)
            {
                throw new IOException("Conexão encerrada.");
            }

            offset += read;
        }

        return buffer;
    }

    public static byte[] EncodeScreenInfo(int width, int height, string hostName)
    {
        var nameBytes = Encoding.UTF8.GetBytes(hostName);
        var payload = new byte[8 + 2 + nameBytes.Length];
        BitConverter.GetBytes(width).CopyTo(payload, 0);
        BitConverter.GetBytes(height).CopyTo(payload, 4);
        BitConverter.GetBytes((ushort)nameBytes.Length).CopyTo(payload, 8);
        Buffer.BlockCopy(nameBytes, 0, payload, 10, nameBytes.Length);
        return payload;
    }

    public static (int Width, int Height, string HostName) DecodeScreenInfo(byte[] payload)
    {
        var width = BitConverter.ToInt32(payload, 0);
        var height = BitConverter.ToInt32(payload, 4);
        var nameLen = BitConverter.ToUInt16(payload, 8);
        var hostName = Encoding.UTF8.GetString(payload, 10, nameLen);
        return (width, height, hostName);
    }

    public static byte[] EncodePoint(int x, int y)
    {
        var payload = new byte[8];
        BitConverter.GetBytes(x).CopyTo(payload, 0);
        BitConverter.GetBytes(y).CopyTo(payload, 4);
        return payload;
    }

    public static (int X, int Y) DecodePoint(byte[] payload)
    {
        return (BitConverter.ToInt32(payload, 0), BitConverter.ToInt32(payload, 4));
    }
}
