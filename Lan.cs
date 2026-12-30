using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RemoteView;

internal static class Lan
{
    public static bool IsPrivate(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        if (bytes[0] == 10)
        {
            return true;
        }

        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
        {
            return true;
        }

        if (bytes[0] == 192 && bytes[1] == 168)
        {
            return true;
        }

        return bytes[0] == 169 && bytes[1] == 254;
    }

    public static bool IsPrivateEndpoint(EndPoint? endpoint)
    {
        return endpoint is IPEndPoint ip && IsPrivate(ip.Address);
    }

    public static List<IPAddress> LocalAddresses()
    {
        var result = new List<IPAddress>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var addr in nic.GetIPProperties().UnicastAddresses)
            {
                if (addr.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(addr.Address))
                {
                    result.Add(addr.Address);
                }
            }
        }

        return result.Distinct().ToList();
    }

    public static IPAddress? ResolvePrivate(string host)
    {
        if (IPAddress.TryParse(host, out var parsed))
        {
            return IsPrivate(parsed) ? parsed : null;
        }

        try
        {
            return Dns.GetHostAddresses(host)
                .FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(address));
        }
        catch
        {
            return null;
        }
    }

    public static string LocalAddressText()
    {
        var addresses = LocalAddresses();
        return addresses.Count == 0 ? "Sem IP de rede local" : string.Join("   ", addresses);
    }
}
