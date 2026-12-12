using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Draws DictaPad's icon: a blue rounded square holding a tiny keypad, the tall key on the left
// standing for the 🎤 key that spans both rows. The tray icon, the collapsed keypad and
// make-icon.ps1 (DictaPad.ico) all use this, so they can't drift apart.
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
                FillRounded(g, key, new RectangleF(2.5f * s, 3 * s, 3.5f * s, 10 * s), 1 * s); // the tall key
                for (int row = 0; row < 2; row++)
                    for (int column = 0; column < 2; column++)
                        FillRounded(g, key, new RectangleF((7f + column * 3.75f) * s, (3 + row * 5.5f) * s, 2.75f * s, 4.5f * s), 1 * s);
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
