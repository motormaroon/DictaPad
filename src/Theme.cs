using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

// Colours for the keypad and the tray menu. Every text colour is 7:1 contrast or better against the
// background it sits on (checked by --self-test). In Windows' high-contrast mode the system colours win.
internal sealed class Theme
{
    internal static readonly string[] Names = { "Dark", "Light", "System" };
    internal const int DarkChoice = 0, LightChoice = 1, SystemChoice = 2;

    internal bool IsDark, IsHighContrast;
    internal Color Back;                    // the window, between keys, and the top strip
    internal Color StripText;               // grip, collapse and close marks
    internal Color Key, Text;               // a key at rest
    internal Color Hover, HoverText;        // under the pointer
    internal Color Pressed, PressedText;    // while clicked
    internal Color Accent, AccentText;      // microphone, active Awake and open fold-out
    internal Color Line;                    // key and window outlines
    internal Color Link;                    // links and highlighted labels on the Key colour
    internal Color MenuDisabledText;

    internal static readonly Theme Dark = new Theme
    {
        IsDark = true,
        Back = Color.FromArgb(15, 21, 33),
        StripText = Color.FromArgb(190, 205, 227),
        Key = Color.FromArgb(41, 52, 72), Text = Color.White,
        Hover = Color.FromArgb(62, 82, 114), HoverText = Color.White,
        Pressed = Color.FromArgb(23, 67, 142), PressedText = Color.White,
        Accent = Color.FromArgb(136, 192, 255), AccentText = Color.FromArgb(8, 32, 69),
        Line = Color.FromArgb(60, 74, 96),
        Link = Color.FromArgb(154, 209, 255),
        MenuDisabledText = Color.FromArgb(189, 202, 222),
    };

    internal static readonly Theme Light = new Theme
    {
        IsDark = false,
        Back = Color.FromArgb(226, 233, 244),
        StripText = Color.FromArgb(47, 63, 86),
        Key = Color.White, Text = Color.FromArgb(22, 37, 62),
        Hover = Color.FromArgb(212, 230, 255), HoverText = Color.Black,
        Pressed = Color.FromArgb(23, 67, 142), PressedText = Color.White,
        Accent = Color.FromArgb(136, 192, 255), AccentText = Color.FromArgb(8, 32, 69),
        Line = Color.FromArgb(189, 202, 222),
        Link = Color.FromArgb(23, 67, 142),
        MenuDisabledText = Color.FromArgb(110, 110, 110),
    };

    private static Theme HighContrast()
    {
        return new Theme
        {
            IsDark = Luminance(SystemColors.Window) < 0.5, IsHighContrast = true,
            Back = SystemColors.Window, StripText = SystemColors.WindowText,
            Key = SystemColors.ButtonFace, Text = SystemColors.ControlText,
            Hover = SystemColors.Highlight, HoverText = SystemColors.HighlightText,
            Pressed = SystemColors.Highlight, PressedText = SystemColors.HighlightText,
            Accent = SystemColors.Highlight, AccentText = SystemColors.HighlightText,
            Line = SystemColors.WindowText,
            Link = SystemColors.HotTrack,
            MenuDisabledText = SystemColors.GrayText,
        };
    }

    // The theme in use. Windows that aren't the keypad (About, messages) follow it, and change with it.
    private static Theme current = Dark;
    internal static event EventHandler CurrentChanged;
    internal static Theme Current
    {
        get { return current; }
        set
        {
            current = value;
            EventHandler handler = CurrentChanged;
            if (handler != null) handler(null, EventArgs.Empty);
        }
    }

    // The theme to draw with for a choice (Dark, Light or System).
    internal static Theme Resolve(int choice)
    {
        if (SystemInformation.HighContrast)
            return HighContrast();
        if (choice == LightChoice)
            return Light;
        if (choice == SystemChoice)
            return SystemUsesLightApps() ? Light : Dark;
        return Dark;
    }

    // Windows' "Choose your default app mode" setting; light when it can't be read.
    internal static bool SystemUsesLightApps()
    {
        try
        {
            object value = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return !(value is int) || (int)value != 0;
        }
        catch (Exception) { return true; }
    }

    // WCAG contrast ratio between two colours, 1 to 21.
    internal static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    private static double Channel(int value)
    {
        double v = value / 255.0;
        return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }
}

// Draws the tray menu in the keypad's colours.
internal sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly Theme theme;

    internal ThemedMenuRenderer(Theme theme) : base(new ThemedMenuColors(theme))
    {
        this.theme = theme;
        RoundedEdges = false;
    }

    // The highlight under the pointer, painted here rather than left to the colour table: Windows can
    // otherwise draw its own light-blue selection, which leaves white text unreadable in Dark.
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!(e.Item.Selected || e.Item.Pressed) || !e.Item.Enabled)
        {
            base.OnRenderMenuItemBackground(e);
            return;
        }
        var r = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
        using (var brush = new SolidBrush(theme.Hover))
            e.Graphics.FillRectangle(brush, r);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled)
            e.TextColor = theme.MenuDisabledText;
        else if (e.Item.Selected)
            e.TextColor = theme.HoverText;
        else
            e.TextColor = theme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item != null && e.Item.Selected ? theme.HoverText : theme.Text;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        // A plain tick in the text colour, without the blue box Windows draws by default.
        Rectangle r = e.ImageRectangle;
        Color colour = e.Item.Selected ? theme.HoverText : theme.Text;
        using (var pen = new Pen(colour, Math.Max(1.5f, r.Height / 8f)))
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new[]
            {
                new PointF(r.Left + r.Width * 0.2f, r.Top + r.Height * 0.52f),
                new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.74f),
                new PointF(r.Left + r.Width * 0.82f, r.Top + r.Height * 0.28f),
            });
        }
    }
}

internal sealed class ThemedMenuColors : ProfessionalColorTable
{
    private readonly Theme theme;

    internal ThemedMenuColors(Theme theme)
    {
        this.theme = theme;
        UseSystemColors = false;
    }

    public override Color ToolStripDropDownBackground { get { return theme.Key; } }
    public override Color ImageMarginGradientBegin { get { return theme.Key; } }
    public override Color ImageMarginGradientMiddle { get { return theme.Key; } }
    public override Color ImageMarginGradientEnd { get { return theme.Key; } }
    public override Color MenuBorder { get { return theme.Line; } }
    public override Color MenuItemBorder { get { return theme.Hover; } }
    public override Color MenuItemSelected { get { return theme.Hover; } }
    public override Color MenuItemSelectedGradientBegin { get { return theme.Hover; } }
    public override Color MenuItemSelectedGradientEnd { get { return theme.Hover; } }
    public override Color MenuItemPressedGradientBegin { get { return theme.Hover; } }
    public override Color MenuItemPressedGradientEnd { get { return theme.Hover; } }
    public override Color SeparatorDark { get { return theme.Line; } }
    public override Color SeparatorLight { get { return theme.Key; } }
    public override Color CheckBackground { get { return theme.Key; } }
    public override Color CheckSelectedBackground { get { return theme.Hover; } }
    public override Color CheckPressedBackground { get { return theme.Hover; } }
}
