using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Writes DictaPad.ico from IconArt (the same drawing as the tray icon), with every size Windows
// asks for. Run through make-icon.ps1.
internal static class MakeIcon
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

    private static int Main(string[] args)
    {
        var images = new List<byte[]>();
        foreach (int size in Sizes)
            using (Bitmap bitmap = IconArt.Draw(size))
            using (var stream = new MemoryStream())
            {
                bitmap.Save(stream, ImageFormat.Png); // PNG entries: supported by Windows Vista and later
                images.Add(stream.ToArray());
            }

        using (var file = new BinaryWriter(File.Create(args[0])))
        {
            file.Write((short)0);            // reserved
            file.Write((short)1);            // type: icon
            file.Write((short)Sizes.Length);
            int offset = 6 + 16 * Sizes.Length;
            for (int i = 0; i < Sizes.Length; i++)
            {
                file.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                file.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));
                file.Write((byte)0);         // no palette
                file.Write((byte)0);         // reserved
                file.Write((short)1);        // colour planes
                file.Write((short)32);       // bits per pixel
                file.Write(images[i].Length);
                file.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images)
                file.Write(image);
        }
        return 0;
    }
}
