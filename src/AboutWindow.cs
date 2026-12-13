using System;
using System.Drawing;
using System.Windows.Forms;

// Help ▸ About DictaPad: the version, what kind of copy this is, the licence and a link to the project
// page. It follows the Dark/Light/System theme, including the title bar, and changes with it while open.
internal sealed class AboutWindow : Form
{
    private readonly TableLayoutPanel body;
    private readonly PictureBox picture;
    private readonly Label title, details;
    private readonly LinkLabel link;
    private readonly Button close;
    private Theme theme;

    internal AboutWindow(Theme initial)
    {
        theme = initial;
        Text = "About " + DictaPad.Name;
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

        float scale;
        using (Graphics g = CreateGraphics())
            scale = g.DpiX / 96f;
        Func<int, int> px = delegate (int logical) { return (int)Math.Round(logical * scale); };

        body = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(px(20), px(18), px(20), px(16)),
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        int iconSize = px(48);
        picture = new PictureBox
        {
            Image = IconArt.Draw(iconSize),
            Size = new Size(iconSize, iconSize),
            Margin = new Padding(0, px(2), px(16), 0),
        };
        body.Controls.Add(picture, 0, 0);
        body.SetRowSpan(picture, 3);

        title = new Label
        {
            AutoSize = true,
            Text = DictaPad.Name + " " + DictaPad.Version,
            Font = new Font("Segoe UI Semibold", 14f),
            Margin = new Padding(0, 0, 0, px(6)),
        };
        body.Controls.Add(title, 1, 0);

        details = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(px(320), 0),
            Text = "A floating keypad for fixing and sending dictated text with the mouse.\n\n"
                + (AppSettings.IsPortable ? "Portable copy" : "Installed copy") + ". MIT licence.",
            Margin = new Padding(0, 0, 0, px(8)),
        };
        body.Controls.Add(details, 1, 1);

        link = new LinkLabel
        {
            AutoSize = true,
            Text = Updater.ProjectPage.Replace("https://", ""),
            LinkBehavior = LinkBehavior.AlwaysUnderline,
            Margin = new Padding(0, 0, 0, px(16)),
        };
        link.LinkClicked += delegate { Updater.OpenPage(Updater.ProjectPage); };
        body.Controls.Add(link, 1, 2);

        close = new Button
        {
            Text = "Close",
            AutoSize = true,
            MinimumSize = new Size(px(88), px(30)),
            FlatStyle = FlatStyle.Flat,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
        };
        close.Click += delegate { Close(); };
        body.Controls.Add(close, 1, 3);

        Controls.Add(body);
        AcceptButton = close;
        CancelButton = close;
        ApplyTheme();
    }

    internal void SetTheme(Theme value)
    {
        theme = value;
        ApplyTheme();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.UseDarkTitleBar(Handle, theme.IsDark);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        close.Focus();
    }

    private void ApplyTheme()
    {
        BackColor = body.BackColor = theme.Key;
        title.ForeColor = details.ForeColor = theme.Text;
        link.LinkColor = link.ActiveLinkColor = link.VisitedLinkColor = theme.Link;
        close.BackColor = theme.Back;
        close.ForeColor = theme.StripText;
        close.FlatAppearance.BorderColor = theme.Line;
        close.FlatAppearance.MouseOverBackColor = theme.Hover;
        close.FlatAppearance.MouseDownBackColor = theme.Hover;
        if (IsHandleCreated)
        {
            Native.UseDarkTitleBar(Handle, theme.IsDark);
            // The title bar only repaints its new colour after the window frame is redrawn.
            Native.RedrawFrame(Handle);
        }
        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (picture.Image != null) picture.Image.Dispose();
            if (Icon != null) Icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
