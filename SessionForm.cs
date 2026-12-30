namespace RemoteView;

internal sealed class SessionForm : Form
{
    private readonly ViewerSession _session;
    private readonly RemoteScreen _view = new();
    private readonly HashSet<Keys> _pressedKeys = new();
    private readonly FlowLayoutPanel _bar = new();
    private readonly Label _status = Theme.Label("", Theme.SmallFont, Theme.Muted);
    private readonly BarButton _handle = new("▼", Theme.Accent);
    private readonly Label _stats = Theme.Label("", Theme.SmallFont, Theme.Muted);
    private readonly System.Windows.Forms.Timer _statsTimer = new() { Interval = 1000 };
    private readonly BarButton _qualityButton = new("", Theme.Card);
    private readonly BarButton _speedButton = new("", Theme.Card);
    private readonly BarButton _scaleButton = new("", Theme.Card);
    private readonly BarButton _fullscreenButton = new("Tela cheia", Theme.Card);
    private readonly BarButton _disconnectButton = new("Desconectar", Theme.Danger);
    private int _quality;
    private int _speed = 1;
    private int _scale;
    private FormWindowState _stateBeforeFullscreen;
    private int _paintPending;
    private bool _fullscreen;
    private Rectangle _imageRect;

    public SessionForm(ViewerSession session)
    {
        _session = session;
        Text = $"RemoteView  ·  {session.RemoteHostName}";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 800);
        MinimumSize = new Size(800, 500);
        BackColor = Color.Black;
        Icon = Theme.AppIcon;
        KeyPreview = true;
        DoubleBuffered = true;

        BuildUi();
        WireEvents();

        _session.FrameUpdated += OnFrameUpdated;
        _session.ScreenChanged += (_, _) => { };
        _session.Disconnected += () =>
        {
            if (IsHandleCreated)
            {
                BeginInvoke(Close);
            }
        };

        SendQuality();
    }

    private void BuildUi()
    {
        _status.Text = $"{_session.RemoteHostName}  ·  {_session.RemoteWidth}x{_session.RemoteHeight}";
        _status.Anchor = AnchorStyles.Left;
        _status.Margin = new Padding(6, 3, 10, 3);

        // Largura fixa, para a barra não se mexer quando os números mudam.
        _stats.AutoSize = false;
        _stats.Size = new Size(LogicalToDeviceUnits(150), LogicalToDeviceUnits(20));
        _stats.TextAlign = ContentAlignment.MiddleLeft;
        _stats.Anchor = AnchorStyles.Left;

        // A barra flutua sobre a imagem e começa escondida, para não ocupar espaço da tela remota.
        _bar.AutoSize = true;
        _bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _bar.WrapContents = false;
        _bar.BackColor = Theme.Panel;
        _bar.Padding = new Padding(4);
        _bar.Visible = false;
        _bar.Controls.Add(_status);
        _bar.Controls.Add(_stats);
        _bar.Controls.Add(_qualityButton);
        _bar.Controls.Add(_speedButton);
        _bar.Controls.Add(_scaleButton);
        _bar.Controls.Add(_fullscreenButton);
        _bar.Controls.Add(_disconnectButton);

        _handle.AutoSize = false;
        _handle.Padding = Padding.Empty;
        _handle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _handle.Size = new Size(LogicalToDeviceUnits(80), LogicalToDeviceUnits(26));
        _handle.ForeColor = Color.White;

        // A borda branca mantém a seta visível mesmo sobre uma tela remota azul.
        _handle.FlatAppearance.BorderSize = 1;
        _handle.FlatAppearance.BorderColor = Color.White;
        _handle.FlatAppearance.MouseOverBackColor = Theme.AccentHover;

        _view.Dock = DockStyle.Fill;
        _view.BackColor = Color.Black;
        _view.SizeMode = PictureBoxSizeMode.Normal;
        _view.Cursor = Cursors.Default;

        // Os primeiros ficam por cima.
        Controls.Add(_handle);
        Controls.Add(_bar);
        Controls.Add(_view);
        PlaceBar();
    }

    private void ToggleBar()
    {
        _bar.Visible = !_bar.Visible;
        _handle.Text = _bar.Visible ? "▲" : "▼";
        PlaceBar();
    }

    private void PlaceBar()
    {
        if (WindowState == FormWindowState.Minimized)
        {
            return;
        }

        _bar.Location = new Point(Math.Max(0, (ClientSize.Width - _bar.Width) / 2), 0);
        _handle.Location = new Point((ClientSize.Width - _handle.Width) / 2, _bar.Visible ? _bar.Height : 0);
    }

    private void WireEvents()
    {
        _view.Paint += ViewOnPaint;
        _view.MouseMove += (_, e) => SendMouse(e, moveOnly: true);
        _view.MouseDown += (_, e) =>
        {
            _view.Focus();
            SendMouse(e, moveOnly: false, down: true);
        };
        _view.MouseUp += (_, e) => SendMouse(e, moveOnly: false, down: false);
        _view.MouseWheel += (_, e) =>
        {
            if (TryMap(e.Location, out var x, out var y))
            {
                _session.SendWheel(e.Delta, x, y);
            }
        };
        _view.MouseEnter += (_, _) => _view.Focus();
        Shown += (_, _) => _view.Focus();
        Deactivate += (_, _) => ReleaseKeys();

        KeyDown += (_, e) => SendKey(e, true);
        KeyUp += (_, e) => SendKey(e, false);

        _handle.Click += (_, _) => ToggleBar();
        _qualityButton.Click += (_, _) =>
        {
            _quality = (_quality + 1) % 3;
            SendQuality();
        };
        _speedButton.Click += (_, _) =>
        {
            _speed = (_speed + 1) % 3;
            SendQuality();
        };
        _scaleButton.Click += (_, _) =>
        {
            _scale = (_scale + 1) % 3;
            SendQuality();
        };
        _fullscreenButton.Click += (_, _) => ToggleFullscreen();
        _bar.SizeChanged += (_, _) => PlaceBar();
        Resize += (_, _) => PlaceBar();
        _statsTimer.Tick += (_, _) => ShowStats();
        _statsTimer.Start();
        _disconnectButton.Click += (_, _) => Close();
        FormClosed += (_, _) =>
        {
            _statsTimer.Dispose();
            _session.FrameUpdated -= OnFrameUpdated;
            _session.Dispose();
        };
    }

    private void OnFrameUpdated()
    {
        // Vários quadros podem chegar antes de a janela desenhar; só o mais recente importa.
        if (!IsHandleCreated || Interlocked.Exchange(ref _paintPending, 1) == 1)
        {
            return;
        }

        BeginInvoke(() =>
        {
            Interlocked.Exchange(ref _paintPending, 0);
            _view.Invalidate();
        });
    }

    private void ShowStats()
    {
        var (frames, bytes) = _session.TakeStats();
        _stats.Text = frames == 0
            ? "Tela parada"
            : $"{frames} quadros/s  ·  {bytes * 8 / 1_000_000.0:0.0} Mb/s";
    }

    private void ViewOnPaint(object? sender, PaintEventArgs e)
    {
        _imageRect = FitRect(_session.Canvas.Size, _view.ClientSize);
        _session.Canvas.Draw(e.Graphics, _imageRect);
    }

    private void SendMouse(MouseEventArgs e, bool moveOnly, bool down = false)
    {
        // Soltar o botão fora da imagem também precisa chegar ao outro PC.
        var clamp = !moveOnly && !down || moveOnly && e.Button != MouseButtons.None;
        if (!TryMap(e.Location, out var x, out var y, clamp))
        {
            return;
        }

        if (moveOnly)
        {
            _session.SendMouseMove(x, y);
            return;
        }

        byte button = e.Button switch
        {
            MouseButtons.Right => 1,
            MouseButtons.Middle => 2,
            _ => 0
        };
        _session.SendMouseButton(button, down, x, y);
    }

    private void SendKey(KeyEventArgs e, bool down)
    {
        if (e.KeyCode == Keys.F11 && down)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        if (e.KeyCode == Keys.Escape && down && _fullscreen)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        var extended = e.KeyCode is Keys.Up or Keys.Down or Keys.Left or Keys.Right
            or Keys.Insert or Keys.Delete or Keys.Home or Keys.End
            or Keys.PageUp or Keys.PageDown or Keys.RControlKey or Keys.RMenu;
        if (down)
        {
            _pressedKeys.Add(e.KeyCode);
        }
        else
        {
            _pressedKeys.Remove(e.KeyCode);
        }

        _session.SendKey((int)e.KeyCode, down, extended);
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    private void ReleaseKeys()
    {
        foreach (var key in _pressedKeys)
        {
            _session.SendKey((int)key, false, false);
        }

        _pressedKeys.Clear();
    }

    private bool TryMap(Point point, out int x, out int y, bool clamp = false)
    {
        x = 0;
        y = 0;
        if (_imageRect.Width <= 0 || _imageRect.Height <= 0)
        {
            return false;
        }

        if (clamp)
        {
            point = new Point(
                Math.Clamp(point.X, _imageRect.Left, _imageRect.Right - 1),
                Math.Clamp(point.Y, _imageRect.Top, _imageRect.Bottom - 1));
        }

        if (!_imageRect.Contains(point))
        {
            return false;
        }

        var relX = (point.X - _imageRect.X) / (double)_imageRect.Width;
        var relY = (point.Y - _imageRect.Y) / (double)_imageRect.Height;
        x = (int)Math.Round(relX * Math.Max(0, _session.RemoteWidth - 1));
        y = (int)Math.Round(relY * Math.Max(0, _session.RemoteHeight - 1));
        return true;
    }

    private void SendQuality()
    {
        var (qualityName, jpeg) = _quality switch
        {
            1 => ("média", (byte)55),
            2 => ("alta", (byte)80),
            _ => ("baixa", (byte)35)
        };
        var (speedName, fps) = _speed switch
        {
            1 => ("alta", (byte)30),
            2 => ("máxima", (byte)60),
            _ => ("normal", (byte)15)
        };
        byte scale = _scale switch
        {
            1 => 75,
            2 => 50,
            _ => 100
        };

        _qualityButton.Text = $"Qualidade: {qualityName}";
        _speedButton.Text = $"Velocidade: {speedName}";
        _scaleButton.Text = $"Escala: {scale}%";
        _session.SendQuality(jpeg, fps, scale);
    }

    private void ToggleFullscreen()
    {
        _fullscreen = !_fullscreen;
        if (_fullscreen)
        {
            _stateBeforeFullscreen = WindowState;

            // Partindo de maximizada, a janela não cobriria a barra de tarefas.
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            _fullscreenButton.Text = "Sair da tela cheia";
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = _stateBeforeFullscreen;
            _fullscreenButton.Text = "Tela cheia";
        }
    }

    private static Rectangle FitRect(Size image, Size view)
    {
        if (image.Width <= 0 || image.Height <= 0 || view.Width <= 0 || view.Height <= 0)
        {
            return Rectangle.Empty;
        }

        var scale = Math.Min(view.Width / (double)image.Width, view.Height / (double)image.Height);
        var width = Math.Max(1, (int)Math.Round(image.Width * scale));
        var height = Math.Max(1, (int)Math.Round(image.Height * scale));
        var x = (view.Width - width) / 2;
        var y = (view.Height - height) / 2;
        return new Rectangle(x, y, width, height);
    }

    // PictureBox não recebe Tab e setas; esta versão aceita foco e todas as teclas.
    private sealed class RemoteScreen : PictureBox
    {
        public RemoteScreen()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            TabStop = true;
        }

        protected override bool IsInputKey(Keys keyData) => true;
    }

    // Botão que não rouba o foco, para o teclado continuar indo para o outro PC.
    private sealed class BarButton : Button
    {
        public BarButton(string text, Color backColor)
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Text = text;
            Font = Theme.SmallFont;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = backColor;
            ForeColor = Theme.Text;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(6, 2, 6, 2);
            Margin = new Padding(3);
            Anchor = AnchorStyles.Left;
        }
    }
}
