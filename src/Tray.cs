using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The tray icon and its menu. For now only Exit; step 6 adds the full menu from the design.
internal sealed class Tray : ApplicationContext
{
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;

    internal Tray()
    {
        menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));

        icon = new NotifyIcon
        {
            Icon = IconArt.Create(SystemInformation.SmallIconSize.Width),
            Text = DictaPad.Name + " " + DictaPad.Version,
            ContextMenuStrip = menu,
            Visible = true
        };
    }

    protected override void ExitThreadCore()
    {
        icon.Visible = false; // Otherwise the icon lingers in the tray until the pointer passes over it.
        icon.Icon.Dispose();
        icon.Dispose();
        menu.Dispose();
        base.ExitThreadCore();
    }
}

// Draws DictaPad's icon: a blue rounded square holding a tiny keypad, the tall key on the left
// standing for the 🎤 key that spans both rows.
internal static class IconArt
{
    private static readonly Color Blue = Color.FromArgb(30, 111, 217);

    internal static Bitmap Draw(int size)
    {
        var bitmap = new Bitmap(size, size);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = size / 16f; // Designed on a 16-pixel grid.
            using (var back = new SolidBrush(Blue))
                FillRounded(g, back, new RectangleF(0, 0, size, size), 3 * s);
            using (var key = new SolidBrush(Color.White))
            {
                FillRounded(g, key, new RectangleF(2 * s, 3 * s, 3.5f * s, 10 * s), 1 * s); // the tall key
                for (int row = 0; row < 2; row++)
                    for (int column = 0; column < 2; column++)
                        FillRounded(g, key, new RectangleF((6.5f + column * 4f) * s, (3 + row * 5.5f) * s, 3f * s, 4.5f * s), 1 * s);
            }
        }
        return bitmap;
    }

    internal static Icon Create(int size)
    {
        using (Bitmap bitmap = Draw(size))
        {
            IntPtr handle = bitmap.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { Native.DestroyIcon(handle); }
        }
    }

    private static void FillRounded(Graphics g, Brush brush, RectangleF r, float radius)
    {
        float d = radius * 2;
        using (var path = new GraphicsPath())
        {
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(brush, path);
        }
    }
}
