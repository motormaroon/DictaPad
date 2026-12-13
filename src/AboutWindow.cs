using System;
using System.Drawing;
using System.Windows.Forms;

// Help ▸ About DictaPad: the version, what kind of copy this is, the licence and a link to the project page.
internal sealed class AboutWindow : ThemedWindow
{
    private readonly PictureBox picture;
    private readonly Label title, details;
    private readonly LinkLabel link;
    private readonly Button close;

    internal AboutWindow() : base("About " + DictaPad.Name)
    {
        Body.ColumnCount = 2;
        Body.RowCount = 4;
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        int iconSize = Px(48);
        picture = new PictureBox
        {
            Image = IconArt.Draw(iconSize),
            Size = new Size(iconSize, iconSize),
            Margin = new Padding(0, Px(2), Px(16), 0),
        };
        Body.Controls.Add(picture, 0, 0);
        Body.SetRowSpan(picture, 3);

        title = new Label
        {
            AutoSize = true,
            Text = DictaPad.Name + " " + DictaPad.Version,
            Font = new Font("Segoe UI Semibold", 14f),
            Margin = new Padding(0, 0, 0, Px(6)),
        };
        Body.Controls.Add(title, 1, 0);

        details = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(Px(320), 0),
            Text = "A floating keypad for fixing and sending dictated text with the mouse.\n\n"
                + (AppSettings.IsPortable ? "Portable copy" : "Installed copy") + ". MIT licence.",
            Margin = new Padding(0, 0, 0, Px(8)),
        };
        Body.Controls.Add(details, 1, 1);

        link = new LinkLabel
        {
            AutoSize = true,
            Text = Updater.ProjectPage.Replace("https://", ""),
            LinkBehavior = LinkBehavior.AlwaysUnderline,
            Margin = new Padding(0, 0, 0, Px(16)),
        };
        link.LinkClicked += delegate { Updater.OpenPage(Updater.ProjectPage); };
        Body.Controls.Add(link, 1, 2);

        close = MakeButton("Close", false);
        close.Anchor = AnchorStyles.Right;
        close.Margin = new Padding(0);
        close.Click += delegate { Close(); };
        Body.Controls.Add(close, 1, 3);

        AcceptButton = close;
        CancelButton = close;
        Restyle();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        close.Focus();
    }

    protected override void ApplyTheme(Theme theme)
    {
        title.ForeColor = details.ForeColor = theme.Text;
        link.LinkColor = link.ActiveLinkColor = link.VisitedLinkColor = theme.Link;
        StyleButton(close, theme);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && picture.Image != null)
            picture.Image.Dispose();
        base.Dispose(disposing);
    }
}
