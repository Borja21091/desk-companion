using System.IO.Compression;
using System.Text.Json;
using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Sprites;

/// <summary>Toys, treats, particles, and beds.</summary>
public sealed class PropSprites
{
    private sealed record Info(string Name, int Frames, int Ms, int Width, int Height);
    private sealed record ChuteInfo(int Width, int Height, int Frames, int GripY);
    private sealed record Meta(Info[] Props, string[] Beds, int BedWidth, int BedHeight, Dictionary<string, int> BedSeat, ChuteInfo Chute);

    private readonly Dictionary<string, (PixelImage[] Frames, double Ms)> _props = [];
    private readonly Dictionary<(string, bool, int), byte[]> _beds = [];
    private readonly Dictionary<string, int> _seat;
    private readonly byte[][] _chute;
    private readonly int _chuteW, _chuteH;
    private readonly Dictionary<(int, string, string), PixelImage> _chuteColoured = [];

    public static PropSprites Instance { get; } = new();

    public int BedWidth { get; }
    public int BedHeight { get; }
    public int ChuteFrames => _chute.Length;
    /// <summary>The row in the companion's frames (adult) where the paws hold the lines; the canopy's bottom row.</summary>
    public int ChuteGripY { get; }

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
        _chute = new byte[m.Chute.Frames][];
        for (int f = 0; f < _chute.Length; f++)
        {
            _chute[f] = new byte[m.Chute.Width * m.Chute.Height];
            z.ReadExactly(_chute[f]);
        }
        (_chuteW, _chuteH, ChuteGripY) = (m.Chute.Width, m.Chute.Height, m.Chute.GripY);
    }

    public PixelImage Frame(string name, int frame) => _props[name].Frames[frame];
    public int Count(string name) => _props[name].Frames.Length;
    public double FrameMs(string name) => _props[name].Ms;
    public int Seat(bool young) => _seat[young ? "young" : "adult"];

    /// <summary>The parachute canopy in the add-on colours: frame 0 packed, 1 opening, then open and billowing.</summary>
    public PixelImage Chute(int frame, string colourA, string colourB)
    {
        frame = Math.Clamp(frame, 0, _chute.Length - 1);
        lock (_chuteColoured)
        {
            if (_chuteColoured.TryGetValue((frame, colourA, colourB), out var done)) return done;
            if (_chuteColoured.Count > 64) _chuteColoured.Clear();
            var map = Compositor.AddOnColours(SpriteSet.Get("cat").Slots, colourA, colourB, "#000000");
            var im = new PixelImage(_chuteW, _chuteH);
            var slots = _chute[frame];
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != 0) im.Pixels[i] = map[slots[i]];
            return _chuteColoured[(frame, colourA, colourB)] = im;
        }
    }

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
