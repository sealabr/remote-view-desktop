using System.Diagnostics;

namespace RemoteView;

internal static class Firewall
{
    private const string TcpRule = "RemoteView TCP";
    private const string UdpRule = "RemoteView UDP";

    /// <summary>
    /// Libera as portas do aplicativo para a rede local, em qualquer perfil de rede.
    /// Precisa de administrador.
    /// </summary>
    public static bool OpenPorts()
    {
        var program = Environment.ProcessPath;
        if (program == null)
        {
            return false;
        }

        // Um bloqueio criado pelo aviso do Windows vence qualquer permissão, então as regras deste executável saem antes.
        Run("delete", "rule", "name=all", "dir=in", $"program={program}");
        Run("delete", "rule", $"name={TcpRule}");
        Run("delete", "rule", $"name={UdpRule}");

        var tcp = Allow(TcpRule, "TCP", Protocol.TcpPort, program);
        var udp = Allow(UdpRule, "UDP", Protocol.UdpPort, program);
        return tcp && udp;
    }

    private static bool Allow(string name, string protocol, int port, string program) =>
        Run("add", "rule", $"name={name}", "dir=in", "action=allow", $"protocol={protocol}",
            $"localport={port}", "remoteip=localsubnet", "profile=any", $"program={program}");

    private static bool Run(params string[] arguments)
    {
        try
        {
            var info = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            info.ArgumentList.Add("advfirewall");
            info.ArgumentList.Add("firewall");
            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            using var process = Process.Start(info);
            return process != null && process.WaitForExit(10000) && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
