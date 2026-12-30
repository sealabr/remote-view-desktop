namespace RemoteView;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(18, 22, 28);
    public static readonly Color Panel = Color.FromArgb(28, 34, 42);
    public static readonly Color Card = Color.FromArgb(36, 43, 54);
    public static readonly Color Border = Color.FromArgb(55, 65, 81);
    public static readonly Color Text = Color.FromArgb(236, 240, 245);
    public static readonly Color Muted = Color.FromArgb(148, 163, 184);
    public static readonly Color Accent = Color.FromArgb(14, 142, 233);
    public static readonly Color AccentHover = Color.FromArgb(56, 163, 240);
    public static readonly Color Success = Color.FromArgb(34, 197, 94);
    public static readonly Color Danger = Color.FromArgb(239, 68, 68);
    public static readonly Color InputBg = Color.FromArgb(22, 27, 34);

    public static readonly Font TitleFont = new("Segoe UI Semibold", 16f);
    public static readonly Font HeaderFont = new("Segoe UI Semibold", 11f);
    public static readonly Font BodyFont = new("Segoe UI", 9.5f);
    public static readonly Font SmallFont = new("Segoe UI", 8.5f);
    public static readonly Font MonoFont = new("Consolas", 14f, FontStyle.Bold);

    public static readonly Icon AppIcon = LoadAppIcon();

    public static Button PrimaryButton(string text)
    {
        var button = BaseButton(text);
        button.BackColor = Accent;
        button.ForeColor = Color.White;
        button.FlatAppearance.MouseOverBackColor = AccentHover;
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(10, 120, 200);
        return button;
    }

    public static Button SecondaryButton(string text)
    {
        var button = BaseButton(text);
        button.BackColor = Card;
        button.ForeColor = Text;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 56, 70);
        return button;
    }

    public static Button DangerButton(string text)
    {
        var button = BaseButton(text);
        button.BackColor = Danger;
        button.ForeColor = Color.White;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(220, 80, 80);
        return button;
    }

    public static TextBox Input()
    {
        return new TextBox
        {
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = InputBg,
            ForeColor = Text,
            Font = BodyFont
        };
    }

    public static Label Label(string text, Font? font = null, Color? color = null)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? BodyFont,
            ForeColor = color ?? Text,
            BackColor = Color.Transparent
        };
    }

    private static Icon LoadAppIcon()
    {
        using var stream = typeof(Theme).Assembly.GetManifestResourceStream("app.ico")!;
        return new Icon(stream);
    }

    private static Button BaseButton(string text)
    {
        return new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Font = HeaderFont,
            Height = 36,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
    }
}
