using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

// Renders the README pictures of the keypad, off screen (nothing appears, the running DictaPad is
// not touched), with the keypad's own drawing code. Build and run (see README, "Build it"):
//   Screenshots.exe [output folder]     default: the folder Screenshots.exe is in
internal static class Screenshots
{
    private const int Dpi = 144; // drawn at 150% so the pictures stay sharp on high-DPI screens

    [STAThread]
    private static int Main(string[] args)
    {
        string folder = args.Length > 0 ? args[0] : Path.GetDirectoryName(Application.ExecutablePath);
        Directory.CreateDirectory(folder);
        Native.UsePerMonitorDpi();

        Save(folder, "keypad-dark.png", Theme.Dark, false, "↶", KeyLayout.TwoRows);
        Save(folder, "keypad-fold-light.png", Theme.Light, true, null, KeyLayout.TwoRows);
        Save(folder, "keypad-three-rows-dark.png", Theme.Dark, false, null, KeyLayout.ThreeRows);
        return 0;
    }

    private static void Save(string folder, string name, Theme theme, bool fold, string hover, KeyLayout layout)
    {
        using (var keypad = new Keypad(new AppSettings()))
        {
            keypad.SetTheme(theme);
            keypad.SnapshotLayout(Dpi, hover, fold, layout);
            using (var bitmap = new Bitmap(keypad.SnapshotSize.Width, keypad.SnapshotSize.Height))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                    keypad.PaintKeypad(g);
                bitmap.Save(Path.Combine(folder, name), ImageFormat.Png);
            }
        }
    }
}
