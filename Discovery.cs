using System.Net;
using System.Net.Sockets;
using System.Text;

namespace RemoteView;

internal sealed class DiscoveredHost
{
    public required string HostName { get; init; }
    public required string Address { get; init; }
    public required int Port { get; init; }
    public DateTime LastSeen { get; set; }
}

internal sealed class DiscoveryService : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DiscoveredHost> _hosts = new();
    private UdpClient? _listener;
    private UdpClient? _announcer;
    private CancellationTokenSource? _cts;
    private bool _announce;

    public event Action? HostsChanged;

    public IReadOnlyList<DiscoveredHost> Hosts
    {
        get
        {
            lock (_gate)
            {
                var cutoff = DateTime.UtcNow.AddSeconds(-6);
                return _hosts.Values.Where(h => h.LastSeen >= cutoff)
                    .OrderBy(h => h.HostName)
                    .ToList();
            }
        }
    }

    public void StartListening()
    {
        if (_listener != null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listener = new UdpClient();
        _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _listener.Client.Bind(new IPEndPoint(IPAddress.Any, Protocol.UdpPort));
        _listener.EnableBroadcast = true;
        _ = Task.Run(() => ListenLoop(_cts.Token));
        _ = Task.Run(() => ExpireLoop(_cts.Token));
    }

    public void StartAnnouncing()
    {
        StartListening();
        if (_announce)
        {
            return;
        }

        _announce = true;
        _announcer = new UdpClient { EnableBroadcast = true };
        _ = Task.Run(() => AnnounceLoop(_cts!.Token));
    }

    public void StopAnnouncing()
    {
        _announce = false;
        _announcer?.Dispose();
        _announcer = null;
    }

    private async Task ListenLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _listener != null)
        {
            try
            {
                var result = await _listener.ReceiveAsync(token);
                if (!Lan.IsPrivate(result.RemoteEndPoint.Address))
                {
                    continue;
                }

                var text = Encoding.UTF8.GetString(result.Buffer);
                var parts = text.Split('|');
                if (parts.Length < 4 || parts[0] != Protocol.DiscoveryPrefix)
                {
                    continue;
                }

                var hostName = parts[1];
                var port = int.Parse(parts[2]);
                var fingerprint = parts.Length >= 5 ? parts[4] : "";
                if (!string.Equals(fingerprint, InternalKey.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var address = result.RemoteEndPoint.Address.ToString();
                if (Lan.LocalAddresses().Any(a => a.ToString() == address))
                {
                    continue;
                }

                var key = address + ":" + port;
                lock (_gate)
                {
                    _hosts[key] = new DiscoveredHost
                    {
                        HostName = hostName,
                        Address = address,
                        Port = port,
                        LastSeen = DateTime.UtcNow
                    };
                }

                HostsChanged?.Invoke();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task AnnounceLoop(CancellationToken token)
    {
        var payload = Encoding.UTF8.GetBytes($"{Protocol.DiscoveryPrefix}|{Environment.MachineName}|{Protocol.TcpPort}|2|{InternalKey.Fingerprint}");
        while (!token.IsCancellationRequested && _announce)
        {
            try
            {
                _announcer?.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, Protocol.UdpPort));
            }
            catch
            {
                // broadcast can fail on adapters without IPv4
            }

            try
            {
                await Task.Delay(2000, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ExpireLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(2000, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            HostsChanged?.Invoke();
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        StopAnnouncing();
        _listener?.Dispose();
        _listener = null;
        _cts?.Dispose();
    }
}
