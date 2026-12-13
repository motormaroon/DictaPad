using System;
using System.Drawing;
using System.Windows.Forms;

// DictaPad's messages and questions (update checks, errors), in place of Windows' MessageBox,
// which is always light. Follows the Dark/Light/System theme like the rest of DictaPad.
internal sealed class MessageWindow : ThemedWindow
{
    internal enum Kind { Information, Warning, Question }

    private readonly PictureBox picture;
    private readonly Label message;
    private readonly Button yes, no;

    private MessageWindow(string text, Kind kind, string yesText, string noText) : base(DictaPad.Name)
    {
        TopMost = true; // a tray app's message must not open behind other windows
        Body.ColumnCount = 2;
        Body.RowCount = 2;
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        int iconSize = Px(32);
        Icon system = kind == Kind.Warning ? SystemIcons.Warning : kind == Kind.Question ? SystemIcons.Question : SystemIcons.Information;
        using (var sized = new Icon(system, iconSize, iconSize))
            picture = new PictureBox
            {
                Image = sized.ToBitmap(),
                Size = new Size(iconSize, iconSize),
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(0, 0, Px(14), 0),
            };
        Body.Controls.Add(picture, 0, 0);

        message = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(Px(360), 0),
            Text = text,
            Margin = new Padding(0, Px(4), 0, Px(18)),
        };
        Body.Controls.Add(message, 1, 0);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
        };
        yes = MakeButton(yesText, noText != null);
        yes.DialogResult = DialogResult.Yes;
        buttons.Controls.Add(yes);
        if (noText != null)
        {
            no = MakeButton(noText, false);
            no.DialogResult = DialogResult.No;
            buttons.Controls.Add(no);
        }
        Body.Controls.Add(buttons, 0, 1);
        Body.SetColumnSpan(buttons, 2);

        AcceptButton = yes;
        CancelButton = no ?? yes;
        Restyle();
    }

    // A message with one OK button.
    internal static void Inform(string text, Kind kind)
    {
        using (var window = new MessageWindow(text, kind, "OK", null))
            window.ShowDialog();
    }

    // A question; true when the first button (yesText) was chosen.
    internal static bool Ask(string text, string yesText, string noText)
    {
        using (var window = new MessageWindow(text, Kind.Question, yesText, noText))
            return window.ShowDialog() == DialogResult.Yes;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        yes.Focus();
    }

    protected override void ApplyTheme(Theme theme)
    {
        message.ForeColor = theme.Text;
        StyleButton(yes, theme);
        if (no != null)
            StyleButton(no, theme);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && picture.Image != null)
            picture.Image.Dispose();
        base.Dispose(disposing);
    }
}
