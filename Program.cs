namespace RemoteView;

internal static class Program
{
    private const string InstanceName = "RemoteView.Instance";
    private const string ShowEventName = "RemoteView.Show";

    [STAThread]
    private static void Main(string[] args)
    {
        var hostMode = args.Contains("--host", StringComparer.OrdinalIgnoreCase);

        // Com o app na bandeja é fácil abrir de novo sem querer; nesse caso mostra o que já está aberto.
        using var instance = new Mutex(true, InstanceName, out var isFirst);
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!isFirst)
        {
            if (!hostMode)
            {
                showEvent.Set();
            }

            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        // Antes de abrir as portas, para o Windows não mostrar o aviso do firewall.
        if (!Firewall.OpenPorts())
        {
            MessageBox.Show(
                $"Não foi possível liberar as portas {Protocol.TcpPort} (TCP) e {Protocol.UdpPort} (UDP) no Firewall do Windows. Outros computadores podem não conseguir conectar.",
                "RemoteView", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        var form = new MainForm(hostMode);
        var registration = ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) =>
        {
            if (form.IsHandleCreated)
            {
                form.BeginInvoke(form.ShowMain);
            }
        }, null, Timeout.Infinite, false);

        Application.Run(form);
        registration.Unregister(null);
    }
}
