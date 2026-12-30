namespace RemoteView;

internal sealed class MainForm : Form
{
    private readonly HostService _host = new();
    private readonly DiscoveryService _discovery = new();
    private readonly Label _hostNameLabel = Theme.Label(Environment.MachineName, Theme.MonoFont, Theme.Accent);
    private readonly Label _ipLabel = Theme.Label("", Theme.BodyFont, Theme.Muted);
    private readonly Label _hostStatus = Theme.Label("Iniciando...", Theme.BodyFont, Theme.Muted);
    private readonly Label _viewerStatus = Theme.Label("Pronto para conectar", Theme.BodyFont, Theme.Muted);
    private readonly Button _hostButton = Theme.DangerButton("Ficar indisponível");
    private readonly Button _disconnectHostButton = Theme.DangerButton("Encerrar sessão");
    private readonly Button _connectButton = Theme.PrimaryButton("Conectar");
    private readonly Button _copyKeyButton = Theme.SecondaryButton("Copiar chave interna");
    private readonly Button _pasteKeyButton = Theme.SecondaryButton("Colar chave interna");
    private readonly TextBox _remoteHostBox = Theme.Input();
    private readonly ComboBox _monitorBox = new();
    private readonly ListBox _hostsList = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 1500 };
    private readonly NotifyIcon _tray = new();
    private readonly ToolStripMenuItem _trayEndSession = new("Encerrar sessão") { Enabled = false };
    private readonly bool _hostMode;
    private SessionForm? _sessionForm;
    private bool _startHidden;
    private bool _exiting;

    public MainForm(bool hostMode)
    {
        _hostMode = hostMode;
        _startHidden = hostMode;
        Text = "RemoteView";
        Icon = Theme.AppIcon;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1020, 700);
        Size = new Size(1100, 740);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.BodyFont;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        _ = InternalKey.Key;
        BuildUi();
        BuildTray();
        WireEvents();
        RefreshLocalInfo();
        FillMonitors();

        _discovery.HostsChanged += () =>
        {
            if (IsHandleCreated)
            {
                BeginInvoke(RefreshHostList);
            }
        };
        _discovery.StartListening();

        _host.StatusChanged = status =>
        {
            if (IsHandleCreated)
            {
                BeginInvoke(() =>
                {
                    _hostStatus.Text = status;
                    _hostStatus.ForeColor = _host.IsConnected ? Theme.Success : Theme.Muted;
                    _disconnectHostButton.Enabled = _host.IsConnected;
                    _trayEndSession.Enabled = _host.IsConnected;
                    _tray.Text = $"RemoteView - {status}";
                    if (_host.IsConnected)
                    {
                        Hide();
                        _tray.ShowBalloonTip(3000, "RemoteView", status, ToolTipIcon.Info);
                    }
                });
            }
        };

        _uiTimer.Tick += (_, _) => RefreshLocalInfo();
        _uiTimer.Start();
        Shown += (_, _) => StartAvailable();
    }

    public void ShowMain()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        Activate();
    }

    // No modo host a janela não aparece ao abrir, mas o acesso remoto já inicia.
    protected override void SetVisibleCore(bool value)
    {
        if (value && _startHidden)
        {
            _startHidden = false;
            value = false;
            if (!IsHandleCreated)
            {
                CreateHandle();
            }

            BeginInvoke(StartAvailable);
        }

        base.SetVisibleCore(value);
    }

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir RemoteView", null, (_, _) => ShowMain());
        menu.Items.Add(_trayEndSession);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) =>
        {
            _exiting = true;
            Close();
        });
        _trayEndSession.Click += (_, _) => _host.DisconnectClient();

        _tray.Icon = Theme.AppIcon;
        _tray.Text = "RemoteView";
        _tray.ContextMenuStrip = menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowMain();
            }
        };
        _tray.Visible = true;
    }

    private void BuildUi()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 72,
            BackColor = Theme.Panel,
            Padding = new Padding(24, 14, 24, 10)
        };

        var title = Theme.Label("RemoteView", Theme.TitleFont);
        title.Location = new Point(24, 12);
        var subtitle = Theme.Label("Acesso remoto somente na rede local  ·  Windows 10", Theme.SmallFont, Theme.Muted);
        subtitle.Location = new Point(26, 42);
        header.Controls.Add(title);
        header.Controls.Add(subtitle);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(18),
            BackColor = Theme.Bg
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));

        body.Controls.Add(BuildHostCard(), 0, 0);
        body.Controls.Add(BuildViewerCard(), 1, 0);

        Controls.Add(body);
        Controls.Add(header);
    }

    private Control BuildHostCard()
    {
        var card = CreateCard();
        var layout = CreateCardLayout();
        layout.RowCount = 13;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 12));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(Theme.Label("Este computador", Theme.HeaderFont), 0, 0);
        var subtitle = Theme.Label("O outro PC conecta pelo hostname, sem senha.", Theme.SmallFont, Theme.Muted);
        subtitle.MaximumSize = new Size(460, 0);
        subtitle.Margin = new Padding(0, 4, 0, 0);
        layout.Controls.Add(subtitle, 0, 1);

        layout.Controls.Add(Theme.Label("Hostname", Theme.SmallFont, Theme.Muted), 0, 3);
        _hostNameLabel.Margin = new Padding(0, 2, 0, 4);
        layout.Controls.Add(_hostNameLabel, 0, 4);
        _ipLabel.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(_ipLabel, 0, 5);

        layout.Controls.Add(Theme.Label("Tela compartilhada", Theme.SmallFont, Theme.Muted), 0, 6);
        _monitorBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _monitorBox.Dock = DockStyle.Fill;
        _monitorBox.BackColor = Theme.InputBg;
        _monitorBox.ForeColor = Theme.Text;
        _monitorBox.FlatStyle = FlatStyle.Flat;
        layout.Controls.Add(_monitorBox, 0, 7);

        _hostButton.Dock = DockStyle.Fill;
        _hostButton.Margin = new Padding(0, 8, 0, 4);
        layout.Controls.Add(_hostButton, 0, 8);

        _disconnectHostButton.Dock = DockStyle.Fill;
        _disconnectHostButton.Enabled = false;
        _disconnectHostButton.Margin = new Padding(0, 4, 0, 4);
        layout.Controls.Add(_disconnectHostButton, 0, 9);

        _hostStatus.Margin = new Padding(0, 8, 0, 8);
        layout.Controls.Add(_hostStatus, 0, 10);

        var keyRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _copyKeyButton.Dock = DockStyle.Fill;
        _pasteKeyButton.Dock = DockStyle.Fill;
        _copyKeyButton.Font = Theme.SmallFont;
        _pasteKeyButton.Font = Theme.SmallFont;
        _copyKeyButton.Margin = new Padding(0, 0, 4, 0);
        _pasteKeyButton.Margin = new Padding(4, 0, 0, 0);
        keyRow.Controls.Add(_copyKeyButton, 0, 0);
        keyRow.Controls.Add(_pasteKeyButton, 1, 0);
        layout.Controls.Add(keyRow, 0, 11);

        var hint = Theme.Label("A chave interna fica só neste aplicativo. Copie uma vez para o outro PC se ele foi instalado separado. As portas do firewall são liberadas automaticamente para a rede local.", Theme.SmallFont, Theme.Muted);
        hint.MaximumSize = new Size(460, 0);
        layout.Controls.Add(hint, 0, 12);

        card.Controls.Add(layout);
        return card;
    }

    private Control BuildViewerCard()
    {
        var card = CreateCard();
        var layout = CreateCardLayout();
        layout.RowCount = 7;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        layout.Controls.Add(Theme.Label("Controlar computador remoto", Theme.HeaderFont), 0, 0);
        var subtitle = Theme.Label("Escolha o hostname disponível na rede e conecte direto.", Theme.SmallFont, Theme.Muted);
        subtitle.MaximumSize = new Size(500, 0);
        subtitle.Margin = new Padding(0, 4, 0, 10);
        layout.Controls.Add(subtitle, 0, 1);

        layout.Controls.Add(Theme.Label("Computadores disponíveis", Theme.SmallFont, Theme.Muted), 0, 2);
        _hostsList.Dock = DockStyle.Fill;
        _hostsList.BackColor = Theme.InputBg;
        _hostsList.ForeColor = Theme.Text;
        _hostsList.BorderStyle = BorderStyle.FixedSingle;
        _hostsList.Font = Theme.BodyFont;
        _hostsList.Margin = new Padding(0, 4, 0, 12);
        layout.Controls.Add(_hostsList, 0, 3);

        layout.Controls.Add(Theme.Label("Hostname", Theme.SmallFont, Theme.Muted), 0, 4);
        _remoteHostBox.Dock = DockStyle.Fill;
        layout.Controls.Add(_remoteHostBox, 0, 5);

        _connectButton.Dock = DockStyle.Fill;
        _connectButton.Margin = new Padding(0, 8, 0, 4);
        layout.Controls.Add(_connectButton, 0, 6);

        card.Controls.Add(layout);

        var statusHost = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Color.Transparent };
        _viewerStatus.Dock = DockStyle.Fill;
        statusHost.Controls.Add(_viewerStatus);
        card.Controls.Add(statusHost);
        return card;
    }

    private void WireEvents()
    {
        _hostButton.Click += (_, _) => ToggleHost();
        _disconnectHostButton.Click += (_, _) => _host.DisconnectClient();
        _copyKeyButton.Click += (_, _) =>
        {
            Clipboard.SetText(InternalKey.Export());
            _hostStatus.Text = "Chave interna copiada";
        };
        _pasteKeyButton.Click += (_, _) => PasteInternalKey();
        _monitorBox.SelectedIndexChanged += (_, _) => ApplyMonitor();
        _hostsList.SelectedIndexChanged += (_, _) =>
        {
            if (_hostsList.SelectedItem is HostListItem item)
            {
                _remoteHostBox.Text = item.Host.HostName;
            }
        };
        _hostsList.DoubleClick += async (_, _) => await ConnectAsync();
        _connectButton.Click += async (_, _) => await ConnectAsync();
        FormClosing += (_, e) =>
        {
            if (_hostMode && !_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            _exiting = true;
            _uiTimer.Stop();
            _sessionForm?.Close();
            _host.Dispose();
            _discovery.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
        };
    }

    private void StartAvailable()
    {
        if (_host.IsRunning)
        {
            return;
        }

        ApplyMonitor();
        try
        {
            _host.Start();
            _discovery.StartAnnouncing();
            _hostButton.Text = "Ficar indisponível";
            _hostButton.BackColor = Theme.Danger;
        }
        catch (Exception ex)
        {
            _hostButton.Text = "Ficar disponível";
            _hostButton.BackColor = Theme.Accent;
            MessageBox.Show(this, "Não foi possível iniciar o acesso remoto.\n" + ex.Message, "RemoteView",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ToggleHost()
    {
        if (_host.IsRunning)
        {
            _host.Stop();
            _discovery.StopAnnouncing();
            _hostButton.Text = "Ficar disponível";
            _hostButton.BackColor = Theme.Accent;
            return;
        }

        StartAvailable();
    }

    private async Task ConnectAsync()
    {
        if (_sessionForm != null)
        {
            if (_sessionForm.WindowState == FormWindowState.Minimized)
            {
                _sessionForm.WindowState = FormWindowState.Normal;
            }

            _sessionForm.Activate();
            return;
        }

        var hostName = _remoteHostBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(hostName))
        {
            MessageBox.Show(this, "Informe o hostname do computador remoto.", "RemoteView",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var target = ResolveTarget(hostName);
        _connectButton.Enabled = false;
        _viewerStatus.Text = "Conectando...";
        _viewerStatus.ForeColor = Theme.Muted;

        var session = new ViewerSession();
        session.StatusChanged += status =>
        {
            if (IsHandleCreated)
            {
                BeginInvoke(() => _viewerStatus.Text = status);
            }
        };

        try
        {
            await session.ConnectAsync(target);
            _sessionForm = new SessionForm(session);
            _sessionForm.FormClosed += (_, _) =>
            {
                _sessionForm = null;
                _viewerStatus.Text = "Sessão encerrada";
                _viewerStatus.ForeColor = Theme.Muted;
                if (!_exiting)
                {
                    ShowMain();
                }
            };
            _sessionForm.Show();
            Hide();
            _sessionForm.Activate();
            _viewerStatus.Text = $"Conectado a {session.RemoteHostName}";
            _viewerStatus.ForeColor = Theme.Success;
        }
        catch (Exception ex)
        {
            session.Dispose();
            _viewerStatus.Text = "Falha na conexão";
            _viewerStatus.ForeColor = Theme.Danger;
            MessageBox.Show(this, ex.Message, "RemoteView", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _connectButton.Enabled = true;
        }
    }

    private string ResolveTarget(string hostName)
    {
        var discovered = _discovery.Hosts.FirstOrDefault(h =>
            h.HostName.Equals(hostName, StringComparison.OrdinalIgnoreCase));
        return discovered?.Address ?? hostName;
    }

    private void PasteInternalKey()
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                throw new InvalidOperationException("Copie a chave interna no outro computador e cole aqui.");
            }

            InternalKey.Import(Clipboard.GetText());
            _hostStatus.Text = "Chave interna atualizada";
            RefreshHostList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "RemoteView", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RefreshLocalInfo()
    {
        _ipLabel.Text = Lan.LocalAddressText();
    }

    private void RefreshHostList()
    {
        var selected = (_hostsList.SelectedItem as HostListItem)?.Host.HostName;
        _hostsList.BeginUpdate();
        _hostsList.Items.Clear();
        foreach (var host in _discovery.Hosts)
        {
            _hostsList.Items.Add(new HostListItem(host));
        }
        _hostsList.EndUpdate();

        if (selected != null)
        {
            for (var i = 0; i < _hostsList.Items.Count; i++)
            {
                if (_hostsList.Items[i] is HostListItem item &&
                    item.Host.HostName.Equals(selected, StringComparison.OrdinalIgnoreCase))
                {
                    _hostsList.SelectedIndex = i;
                    break;
                }
            }
        }
    }

    private void FillMonitors()
    {
        _monitorBox.Items.Clear();
        foreach (var monitor in ScreenCapture.Monitors())
        {
            _monitorBox.Items.Add(new MonitorItem(monitor.Name, monitor.Bounds));
        }

        if (_monitorBox.Items.Count > 0)
        {
            _monitorBox.SelectedIndex = 0;
        }
    }

    private void ApplyMonitor()
    {
        if (_monitorBox.SelectedItem is MonitorItem item)
        {
            _host.CaptureBounds = item.Bounds;
        }
    }

    private static Panel CreateCard()
    {
        return new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Card,
            Margin = new Padding(8),
            Padding = new Padding(20)
        };
    }

    private static TableLayoutPanel CreateCardLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return layout;
    }

    private sealed class HostListItem
    {
        public DiscoveredHost Host { get; }
        public HostListItem(DiscoveredHost host) => Host = host;
        public override string ToString() => Host.HostName;
    }

    private sealed class MonitorItem
    {
        public Rectangle Bounds { get; }
        private readonly string _name;
        public MonitorItem(string name, Rectangle bounds)
        {
            _name = name;
            Bounds = bounds;
        }

        public override string ToString() => _name;
    }
}
