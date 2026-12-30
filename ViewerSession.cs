using System.Net.Sockets;
using System.Text;

namespace RemoteView;

internal sealed class ViewerSession : IDisposable
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private readonly object _writeGate = new();
    private string _lastClipboard = "";
    private int _frameCount;
    private long _byteCount;

    public FrameCanvas Canvas { get; } = new();
    public int RemoteWidth { get; private set; }
    public int RemoteHeight { get; private set; }
    public string RemoteHostName { get; private set; } = "";
    public bool IsConnected { get; private set; }

    public event Action? FrameUpdated;
    public event Action<string>? StatusChanged;
    public event Action? Disconnected;
    public event Action<int, int>? ScreenChanged;

    public async Task ConnectAsync(string host)
    {
        var ip = Lan.ResolvePrivate(host);
        if (ip == null)
        {
            throw new InvalidOperationException($"Não encontrei {host} na rede local.");
        }

        _cts = new CancellationTokenSource();
        _client = new TcpClient { NoDelay = true };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token, timeout.Token);
        await _client.ConnectAsync(ip, Protocol.TcpPort, linked.Token);

        if (!Lan.IsPrivateEndpoint(_client.Client.RemoteEndPoint))
        {
            throw new InvalidOperationException("A conexão só é permitida na rede local.");
        }

        _stream = _client.GetStream();
        var (type, payload) = Protocol.ReadMessage(_stream);
        if (type != Protocol.AuthChallenge || payload.Length != 16)
        {
            throw new InvalidOperationException("O computador remoto não respondeu como RemoteView.");
        }

        Protocol.WriteMessage(_stream, Protocol.AuthResponse, InternalKey.Sign(payload));

        while (true)
        {
            (type, payload) = Protocol.ReadMessage(_stream);
            if (type == Protocol.ConfirmWait)
            {
                StatusChanged?.Invoke("Aguardando autorização no computador remoto...");
                continue;
            }

            if (type == Protocol.AuthFail)
            {
                throw new InvalidOperationException(Encoding.UTF8.GetString(payload));
            }

            if (type == Protocol.AuthOk)
            {
                var info = Protocol.DecodeScreenInfo(payload);
                RemoteWidth = info.Width;
                RemoteHeight = info.Height;
                RemoteHostName = info.HostName;
                break;
            }

            throw new InvalidOperationException("Falha na autenticação.");
        }

        IsConnected = true;
        StatusChanged?.Invoke($"Conectado a {RemoteHostName}");
        _ = Task.Run(() => ReceiveLoop(_cts.Token));
        _ = Task.Run(() => ClipboardLoop(_cts.Token));
    }

    /// <summary>Quadros e bytes recebidos desde a última chamada.</summary>
    public (int Frames, long Bytes) TakeStats() =>
        (Interlocked.Exchange(ref _frameCount, 0), Interlocked.Exchange(ref _byteCount, 0));

    public void SendMouseMove(int x, int y) => Send(Protocol.MouseMove, Protocol.EncodePoint(x, y));

    public void SendMouseButton(byte button, bool down, int x, int y)
    {
        var payload = new byte[10];
        payload[0] = button;
        payload[1] = (byte)(down ? 1 : 0);
        BitConverter.GetBytes(x).CopyTo(payload, 2);
        BitConverter.GetBytes(y).CopyTo(payload, 6);
        Send(Protocol.MouseButton, payload);
    }

    public void SendWheel(int delta, int x, int y)
    {
        var payload = new byte[12];
        BitConverter.GetBytes(delta).CopyTo(payload, 0);
        BitConverter.GetBytes(x).CopyTo(payload, 4);
        BitConverter.GetBytes(y).CopyTo(payload, 8);
        Send(Protocol.MouseWheel, payload);
    }

    public void SendKey(int vk, bool down, bool extended)
    {
        var payload = new byte[6];
        payload[0] = (byte)(down ? 1 : 0);
        BitConverter.GetBytes(vk).CopyTo(payload, 1);
        payload[5] = (byte)(extended ? 1 : 0);
        Send(Protocol.Key, payload);
    }

    public void SendQuality(byte jpeg, byte fps, byte scale)
    {
        Send(Protocol.Quality, new[] { jpeg, fps, scale });
    }

    public void Disconnect()
    {
        try
        {
            if (_stream != null && IsConnected)
            {
                Protocol.WriteMessage(_stream, Protocol.Disconnect, Array.Empty<byte>());
            }
        }
        catch
        {
        }

        Close();
    }

    private void ReceiveLoop(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && _stream != null)
            {
                var (type, payload) = Protocol.ReadMessage(_stream);
                switch (type)
                {
                    case Protocol.Tiles:
                        Canvas.ApplyTiles(payload);
                        Send(Protocol.FrameAck, Array.Empty<byte>());
                        CountFrame(payload.Length);
                        break;
                    case Protocol.Frame:
                        Canvas.ApplyFullImage(payload);
                        CountFrame(payload.Length);
                        break;
                    case Protocol.ScreenInfo:
                    {
                        var info = Protocol.DecodeScreenInfo(payload);
                        RemoteWidth = info.Width;
                        RemoteHeight = info.Height;
                        ScreenChanged?.Invoke(info.Width, info.Height);
                        break;
                    }
                    case Protocol.Clipboard:
                    {
                        var text = Encoding.UTF8.GetString(payload);
                        _lastClipboard = text;
                        SetClipboard(text);
                        break;
                    }
                    case Protocol.Pong:
                        break;
                    case Protocol.Disconnect:
                        return;
                }
            }
        }
        catch
        {
        }
        finally
        {
            Close();
            Disconnected?.Invoke();
        }
    }

    private void CountFrame(int bytes)
    {
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, bytes);
        FrameUpdated?.Invoke();
    }

    private async Task ClipboardLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested && IsConnected)
        {
            try
            {
                var text = GetClipboard();
                if (!string.IsNullOrEmpty(text) && text != _lastClipboard)
                {
                    _lastClipboard = text;
                    var bytes = Encoding.UTF8.GetBytes(text);
                    if (bytes.Length <= 1_000_000)
                    {
                        Send(Protocol.Clipboard, bytes);
                    }
                }
            }
            catch
            {
            }

            try
            {
                await Task.Delay(800, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void Send(byte type, byte[] payload)
    {
        lock (_writeGate)
        {
            if (_stream == null || !IsConnected)
            {
                return;
            }

            try
            {
                Protocol.WriteMessage(_stream, type, payload);
            }
            catch
            {
                Close();
            }
        }
    }

    private void Close()
    {
        IsConnected = false;
        try { _cts?.Cancel(); } catch { }
        try { _stream?.Close(); } catch { }
        try { _client?.Close(); } catch { }
        _stream = null;
        _client = null;
    }

    private static string GetClipboard()
    {
        var text = "";
        var thread = new Thread(() =>
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    text = Clipboard.GetText();
                }
            }
            catch
            {
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(300);
        return text;
    }

    private static void SetClipboard(string text)
    {
        var thread = new Thread(() =>
        {
            try { Clipboard.SetText(text); } catch { }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(300);
    }

    public void Dispose()
    {
        Disconnect();
        Canvas.Dispose();
        _cts?.Dispose();
    }
}
