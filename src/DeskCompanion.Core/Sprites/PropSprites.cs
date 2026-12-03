using System.IO.Compression;
using System.Text.Json;
using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Sprites;

/// <summary>Toys, treats, particles, and beds.</summary>
public sealed class PropSprites
{
    private sealed record Info(string Name, int Frames, int Ms, int Width, int Height);
    private sealed record Meta(Info[] Props, string[] Beds, int BedWidth, int BedHeight, Dictionary<string, int> BedSeat);

    private readonly Dictionary<string, (PixelImage[] Frames, double Ms)> _props = [];
    private readonly Dictionary<(string, bool, int), byte[]> _beds = [];
    private readonly Dictionary<string, int> _seat;

    public static PropSprites Instance { get; } = new();

    public int BedWidth { get; }
    public int BedHeight { get; }

    private PropSprites()
    {
        var m = JsonSerializer.Deserialize<Meta>(SpriteSet.Resource("props.json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        using var z = new ZLibStream(new MemoryStream(SpriteSet.Resource("props.bin")), CompressionMode.Decompress);
        foreach (var p in m.Props)
        {
            var frames = new PixelImage[p.Frames];
            var raw = new byte[p.Width * p.Height * 4];
            for (int f = 0; f < p.Frames; f++)
            {
                z.ReadExactly(raw);
                var im = new PixelImage(p.Width, p.Height);
                for (int i = 0; i < im.Pixels.Length; i++)
                    if (raw[i * 4 + 3] > 0)
                        im.Pixels[i] = Palette.Pack((raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2]), raw[i * 4 + 3]);
                frames[f] = im;
            }
            _props[p.Name] = (frames, p.Ms);
        }
        (BedWidth, BedHeight, _seat) = (m.BedWidth, m.BedHeight, m.BedSeat);
        foreach (var bed in m.Beds)
            foreach (bool young in new[] { false, true })
                for (int part = 0; part < 2; part++)
                {
                    var b = new byte[BedWidth * BedHeight];
                    z.ReadExactly(b);
                    _beds[(bed, young, part)] = b;
                }
    }

    public PixelImage Frame(string name, int frame) => _props[name].Frames[frame];
    public int Count(string name) => _props[name].Frames.Length;
    public double FrameMs(string name) => _props[name].Ms;
    public int Seat(bool young) => _seat[young ? "young" : "adult"];

    /// <summary>part 0 is behind the companion, part 1 in front of it.</summary>
    public PixelImage Bed(BedStyle style, bool young, int part, string colourA, string colourB)
    {
        var slots = _beds[(style == BedStyle.Basket ? "basket" : "cushion", young, part)];
        var map = Compositor.AddOnColours(SpriteSet.Get("cat").Slots, colourA, colourB, "#000000");
        var im = new PixelImage(BedWidth, BedHeight);
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != 0) im.Pixels[i] = map[slots[i]];
        return im;
    }
}
