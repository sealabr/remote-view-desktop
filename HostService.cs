using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace RemoteView;

internal sealed class HostService : IDisposable
{
    private readonly object _gate = new();
    private readonly object _writeGate = new();
    private TcpListener? _listener;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private InputInjector? _injector;
    private Rectangle _captureBounds = ScreenCapture.PrimaryBounds;
    private int _jpegQuality = 35;
    private int _fps = 30;
    private double _scale = 1.0;
    private string _lastClipboard = "";

    public bool IsRunning { get; private set; }
    public bool IsConnected { get; private set; }
    public string? RemoteName { get; private set; }

    public Action<string>? StatusChanged { get; set; }

    public Rectangle CaptureBounds
    {
        get => _captureBounds;
        set
        {
            _captureBounds = value;
            _injector?.SetBounds(value);
        }
    }

    public void Start()
    {
        if (IsRunning)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, Protocol.TcpPort);
        _listener.Start();
        IsRunning = true;
        StatusChanged?.Invoke("Aguardando conexão na rede local");
        _ = Task.Run(() => AcceptLoop(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        DisconnectClient();
        try { _listener?.Stop(); } catch { }
        _listener = null;
        IsRunning = false;
        StatusChanged?.Invoke("Acesso remoto desligado");
    }

    public void DisconnectClient()
    {
        lock (_gate)
        {
            try { _stream?.Close(); } catch { }
            try { _client?.Close(); } catch { }
            _stream = null;
            _client = null;
            IsConnected = false;
            RemoteName = null;
        }
    }

    private async Task AcceptLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _listener != null)
        {
            TcpClient? incoming = null;
            try
            {
                incoming = await _listener.AcceptTcpClientAsync(token);
                if (!Lan.IsPrivateEndpoint(incoming.Client.RemoteEndPoint))
                {
                    incoming.Close();
                    continue;
                }

                if (IsConnected)
                {
                    incoming.Close();
                    continue;
                }

                _ = Task.Run(() => HandleClient(incoming, token), token);
            }
            catch (OperationCanceledException)
            {
                incoming?.Close();
                break;
            }
            catch
            {
                incoming?.Close();
                if (token.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private void HandleClient(TcpClient client, CancellationToken token)
    {
        client.NoDelay = true;
        var stream = client.GetStream();
        stream.ReadTimeout = 15000;
        stream.WriteTimeout = 15000;

        try
        {
            var nonce = RandomNumberGenerator.GetBytes(16);
            Protocol.WriteMessage(stream, Protocol.AuthChallenge, nonce);
            var (type, payload) = Protocol.ReadMessage(stream);
            if (type != Protocol.AuthResponse || !InternalKey.Matches(nonce, payload))
            {
                Protocol.WriteMessage(stream, Protocol.AuthFail, Encoding.UTF8.GetBytes("Chave interna diferente."));
                client.Close();
                return;
            }

            var remote = client.Client.RemoteEndPoint as IPEndPoint;
            var remoteLabel = remote?.Address.ToString() ?? "computador remoto";
            var bounds = CaptureBounds;
            Protocol.WriteMessage(stream, Protocol.AuthOk, Protocol.EncodeScreenInfo(bounds.Width, bounds.Height, Environment.MachineName));

            lock (_gate)
            {
                _client = client;
                _stream = stream;
                _injector = new InputInjector(bounds);
                IsConnected = true;
                RemoteName = remoteLabel;
            }

            stream.ReadTimeout = Timeout.Infinite;
            StatusChanged?.Invoke($"Conectado: {remoteLabel}");

            var credits = new SemaphoreSlim(Protocol.MaxFramesInFlight, Protocol.MaxFramesInFlight);
            var receiveTask = Task.Run(() => ReceiveLoop(stream, credits, token), token);
            _ = Task.Run(() => ClipboardLoop(stream, token), token);
            CaptureLoop(stream, credits, token);
            receiveTask.Wait(1000);
        }
        catch
        {
            // session ended
        }
        finally
        {
            try { client.Close(); } catch { }
            lock (_gate)
            {
                if (_client == client)
                {
                    _client = null;
                    _stream = null;
                    IsConnected = false;
                    RemoteName = null;
                }
            }

            if (IsRunning)
            {
                StatusChanged?.Invoke("Aguardando conexão na rede local");
            }
        }
    }

    private bool IsCurrent(NetworkStream stream)
    {
        lock (_gate)
        {
            return IsConnected && ReferenceEquals(_stream, stream);
        }
    }

    private void CaptureLoop(NetworkStream stream, SemaphoreSlim credits, CancellationToken token)
    {
        // O envio roda em paralelo: enquanto um quadro sai pela rede, o próximo já é capturado.
        var queue = new BlockingCollection<byte[]>(1);
        var sender = Task.Run(() => SendLoop(stream, queue));
        var lastInfo = CaptureBounds;
        var clock = Stopwatch.StartNew();
        var next = 0.0;

        // Sem isso o Thread.Sleep arredonda para cerca de 15 ms e derruba os quadros por segundo.
        Native.timeBeginPeriod(1);
        try
        {
            using var encoder = new FrameEncoder();
            while (!token.IsCancellationRequested && !sender.IsCompleted && IsCurrent(stream))
            {
                var bounds = CaptureBounds;
                if (bounds != lastInfo)
                {
                    Write(stream, Protocol.ScreenInfo,
                        Protocol.EncodeScreenInfo(bounds.Width, bounds.Height, Environment.MachineName));
                    lastInfo = bounds;
                    _injector?.SetBounds(bounds);
                }

                // Espera o outro PC acompanhar antes de capturar, para enviar sempre a tela mais recente.
                if (!credits.Wait(200, token))
                {
                    continue;
                }

                var packet = encoder.Next(bounds, _scale, _jpegQuality);
                if (packet == null)
                {
                    credits.Release();
                }
                else
                {
                    while (!queue.TryAdd(packet, 200) && !sender.IsCompleted)
                    {
                    }
                }

                next += 1000.0 / Math.Max(1, _fps);
                var now = clock.Elapsed.TotalMilliseconds;
                if (next > now)
                {
                    Thread.Sleep((int)(next - now));
                }
                else
                {
                    next = now;
                }
            }
        }
        catch
        {
            // session ended
        }
        finally
        {
            Native.timeEndPeriod(1);
            queue.CompleteAdding();
        }
    }

    private void SendLoop(NetworkStream stream, BlockingCollection<byte[]> queue)
    {
        try
        {
            foreach (var packet in queue.GetConsumingEnumerable())
            {
                Write(stream, Protocol.Tiles, packet);
            }
        }
        catch
        {
            // viewer disconnected
        }
    }

    // Separado da captura: ler a área de transferência pode demorar e travaria a imagem.
    private void ClipboardLoop(NetworkStream stream, CancellationToken token)
    {
        while (!token.IsCancellationRequested && IsCurrent(stream))
        {
            SyncClipboard(stream);
            Thread.Sleep(800);
        }
    }

    private void ReceiveLoop(NetworkStream stream, SemaphoreSlim credits, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && IsConnected)
            {
                var (type, payload) = Protocol.ReadMessage(stream);
                switch (type)
                {
                    case Protocol.MouseMove:
                    {
                        var (x, y) = Protocol.DecodePoint(payload);
                        _injector?.Move(x, y);
                        break;
                    }
                    case Protocol.MouseButton:
                    {
                        var button = payload[0];
                        var down = payload[1] == 1;
                        var x = BitConverter.ToInt32(payload, 2);
                        var y = BitConverter.ToInt32(payload, 6);
                        _injector?.Button(button, down, x, y);
                        break;
                    }
                    case Protocol.MouseWheel:
                    {
                        var delta = BitConverter.ToInt32(payload, 0);
                        var x = BitConverter.ToInt32(payload, 4);
                        var y = BitConverter.ToInt32(payload, 8);
                        _injector?.Wheel(delta, x, y);
                        break;
                    }
                    case Protocol.Key:
                    {
                        var down = payload[0] == 1;
                        var vk = BitConverter.ToInt32(payload, 1);
                        var extended = payload[5] == 1;
                        _injector?.Key(vk, down, extended);
                        break;
                    }
                    case Protocol.Clipboard:
                    {
                        var text = Encoding.UTF8.GetString(payload);
                        _lastClipboard = text;
                        SetClipboard(text);
                        break;
                    }
                    case Protocol.Quality:
                    {
                        _jpegQuality = Math.Clamp(payload[0], (byte)25, (byte)90);
                        _fps = Math.Clamp(payload[1], (byte)4, (byte)60);
                        _scale = payload[2] switch
                        {
                            50 => 0.5,
                            75 => 0.75,
                            _ => 1.0
                        };
                        break;
                    }
                    case Protocol.FrameAck:
                        credits.Release();
                        break;
                    case Protocol.Ping:
                        Write(stream, Protocol.Pong, Array.Empty<byte>());
                        break;
                    case Protocol.Disconnect:
                        return;
                }
            }
        }
        catch
        {
            // viewer disconnected
        }
        finally
        {
            DisconnectClient();
        }
    }

    private void SyncClipboard(NetworkStream stream)
    {
        try
        {
            var text = GetClipboard();
            if (string.IsNullOrEmpty(text) || text == _lastClipboard)
            {
                return;
            }

            _lastClipboard = text;
            var bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length > 1_000_000)
            {
                return;
            }

            lock (_gate)
            {
                if (_stream != stream)
                {
                    return;
                }
            }

            Write(stream, Protocol.Clipboard, bytes);
        }
        catch
        {
            // clipboard can be locked by another process
        }
    }

    private void Write(NetworkStream stream, byte type, byte[] payload)
    {
        lock (_writeGate)
        {
            Protocol.WriteMessage(stream, type, payload);
        }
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
        Stop();
        _cts?.Dispose();
    }
}
