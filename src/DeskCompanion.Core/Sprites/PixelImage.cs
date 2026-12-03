namespace DeskCompanion.Core.Sprites;

/// <summary>Premultiplied 32-bit pixels, 0xAARRGGBB, top row first.</summary>
public sealed class PixelImage(int width, int height, uint[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public uint[] Pixels { get; } = pixels;

    public PixelImage(int width, int height) : this(width, height, new uint[width * height]) { }

    public byte AlphaAt(int x, int y) =>
        x < 0 || y < 0 || x >= Width || y >= Height ? (byte)0 : (byte)(Pixels[y * Width + x] >> 24);

    /// <summary>Copies the opaque pixels of <paramref name="top"/> over this image.</summary>
    public void Draw(PixelImage top, int left, int upper)
    {
        for (int y = 0; y < top.Height; y++)
        {
            int ty = y + upper;
            if (ty < 0 || ty >= Height) continue;
            for (int x = 0; x < top.Width; x++)
            {
                int tx = x + left;
                if (tx < 0 || tx >= Width) continue;
                uint s = top.Pixels[y * top.Width + x];
                uint a = s >> 24;
                if (a == 0) continue;
                ref uint d = ref Pixels[ty * Width + tx];
                d = a == 255 ? s : Over(s, d);
            }
        }
    }

    public PixelImage Mirrored()
    {
        var r = new PixelImage(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                r.Pixels[y * Width + x] = Pixels[y * Width + Width - 1 - x];
        return r;
    }

    private static uint Over(uint s, uint d)
    {
        uint k = 255 - (s >> 24), r = 0;
        for (int sh = 0; sh < 32; sh += 8)
            r |= Math.Min(255, (s >> sh & 255) + ((d >> sh & 255) * k + 127) / 255) << sh;
        return r;
    }
}
