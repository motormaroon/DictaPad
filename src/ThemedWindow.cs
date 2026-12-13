using System;
using System.Drawing;
using System.Windows.Forms;

// The base for DictaPad's ordinary windows (About and messages): a fixed dialog that follows
// Theme.Current, title bar included, and changes with it while open. Subclasses lay out their
// controls in Body and say how to colour them in ApplyTheme.
internal abstract class ThemedWindow : Form
{
    protected readonly TableLayoutPanel Body;
    protected readonly float DpiScale;

    protected ThemedWindow(string title)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9.75f);
        Icon = IconArt.Create(32);

        using (Graphics g = CreateGraphics())
            DpiScale = g.DpiX / 96f;

        Body = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Px(20), Px(18), Px(20), Px(16)),
        };
        Controls.Add(Body);
        Theme.CurrentChanged += OnThemeChanged;
    }

    protected int Px(int logical)
    {
        return (int)Math.Round(logical * DpiScale);
    }

    // A button in DictaPad's colours. The primary one (the default) is filled with the accent blue.
    protected Button MakeButton(string text, bool primary)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(Px(88), Px(30)),
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(Px(8), 0, 0, 0),
            Tag = primary,
        };
        return button;
    }

    protected static void StyleButton(Button button, Theme theme)
    {
        bool primary = button.Tag is bool && (bool)button.Tag;
        button.BackColor = primary ? theme.Pressed : theme.Back;
        button.ForeColor = primary ? theme.PressedText : theme.StripText;
        button.FlatAppearance.BorderColor = primary ? theme.Pressed : theme.Line;
        button.FlatAppearance.MouseOverBackColor = primary ? theme.Pressed : theme.Hover;
        button.FlatAppearance.MouseDownBackColor = primary ? theme.Pressed : theme.Hover;
        button.FlatAppearance.BorderSize = 1;
    }

    // Colours the window and calls ApplyTheme for the subclass's own controls.
    protected void Restyle()
    {
        Theme theme = Theme.Current;
        BackColor = Body.BackColor = theme.Key;
        ApplyTheme(theme);
        if (IsHandleCreated)
        {
            Native.UseDarkTitleBar(Handle, theme.IsDark);
            // The title bar only repaints its new colour after the window frame is redrawn.
            Native.RedrawFrame(Handle);
        }
        Invalidate(true);
    }

    protected abstract void ApplyTheme(Theme theme);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.UseDarkTitleBar(Handle, Theme.Current.IsDark);
    }

    private void OnThemeChanged(object sender, EventArgs e)
    {
        if (!IsDisposed)
            Restyle();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.CurrentChanged -= OnThemeChanged;
            if (Icon != null) Icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
