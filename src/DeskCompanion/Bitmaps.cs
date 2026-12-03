using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion;

internal static class Bitmaps
{
    public static WriteableBitmap From(PixelImage im)
    {
        var b = new WriteableBitmap(new PixelSize(im.Width, im.Height), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Premul);
        using var f = b.Lock();
        var row = new int[im.Width];
        for (int y = 0; y < im.Height; y++)
        {
            for (int x = 0; x < im.Width; x++) row[x] = (int)im.Pixels[y * im.Width + x];
            Marshal.Copy(row, 0, f.Address + y * f.RowBytes, im.Width);
        }
        return b;
    }
}
