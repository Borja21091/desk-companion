using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Sprites;

/// <summary>Box: looks over the rim of a box. Carton: is inside an open box.</summary>
public enum Furniture { None, Bed, Box, Carton }

/// <summary>Turns packed frames into coloured images for one profile and keeps recent results.</summary>
public sealed class Compositor
{
    // Marking bits. Cats: tabby, tuxedo, bicolour, calico orange, calico black, tortoiseshell, points, belly.
    // Dogs: brindle, white, bicolour, spots, saddle, merle, mask, light.
    private const int B0 = 1, B1 = 2, B2 = 4, B3 = 8, B4 = 16, B5 = 32, B6 = 64, B7 = 128;
    private const int BoxSeat = 41, CartonSeat = 16;

    private readonly record struct Key(string Animation, int Frame, bool Mirror, Furniture Furniture, int Percent, int Clip);

    private readonly Dictionary<Key, LinkedListNode<(Key Key, PixelImage Image)>> _cache = [];
    private readonly LinkedList<(Key Key, PixelImage Image)> _order = new();
    private long _pixels;

    public CompanionProfile Profile { get; }
    public SpriteSet Set { get; }
    private readonly uint[,] _fur;       // [slot, region]
    private readonly uint[] _fixed;
    private readonly uint[] _fixedMirrored;
    private readonly uint[] _addOn;
    private readonly Dictionary<string, uint[]> _ownColours = []; // as FIXED in art/catdraw.py
    private readonly byte[] _region = new byte[256];
    private readonly bool[] _isFur;

    /// <summary>At most this many cached pixels (4 bytes each).</summary>
    public long CacheLimit { get; set; } = 5_000_000;

    public Compositor(CompanionProfile profile)
    {
        Profile = profile;
        Set = SpriteSet.For(profile);
        var c = profile.Coat;
        var ramps = new[] { c.Base, c.Pattern, c.Second, c.White, c.Belly }.Select(Palette.Ramp).ToArray();
        int n = Set.Slots.Length;
        _fur = new uint[n, 5];
        _isFur = new bool[n];
        _fixed = new uint[n];
        for (int r = 0; r < 5; r++)
        {
            for (int k = 0; k < 4; k++) _fur[Slot("fur" + k), r] = Palette.Pack(ramps[r][k + 1]);
            _fur[Slot("outline"), r] = Palette.Pack(ramps[r][0]);
            var (a, b) = (ramps[r][0], ramps[r][1]);
            _fur[Slot("crease"), r] = Palette.Pack(((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2));
        }
        foreach (var s in new[] { "fur0", "fur1", "fur2", "fur3", "outline", "crease" }) _isFur[Slot(s)] = true;

        void Fix(string slot, string colour, byte alpha = 255) => _fixed[Slot(slot)] = Palette.Pack(Palette.Parse(colour), alpha);
        Fix("ear0", "#b9686c"); Fix("ear1", "#e2999a"); Fix("pad", Set.IsDog ? "#c9606c" : "#d98a90");
        Fix("nose0", Set.IsDog ? "#1b191f" : "#b25a62"); Fix("nose1", Set.IsDog ? "#3d3944" : "#e08a8f");
        Fix("mouth", Set.IsDog ? "#2c1a20" : "#4a2630"); Fix("whisker", "#f4f1ea", 225); Fix("pupil", "#14121a");
        Fix("glint", "#ffffff"); Fix("lid", "#1d1820"); Fix("tongue", "#ea8893"); Fix("rim", "#ffffff");
        _fixedMirrored = (uint[])_fixed.Clone();
        foreach (var (slot, left, right) in new[] { ("irisL", profile.EyeLeft, profile.EyeRight), ("irisR", profile.EyeRight, profile.EyeLeft) })
            foreach (var (end, shade) in new[] { ("0", 2), ("1", 4) })
            {
                _fixed[Slot(slot + end)] = Palette.Pack(Palette.Ramp(left)[shade]);
                _fixedMirrored[Slot(slot + end)] = Palette.Pack(Palette.Ramp(right)[shade]); // keeps each eye on its own side
            }
        _addOn = AddOnColours(Set.Slots, profile.AddOnColourA, profile.AddOnColourB, profile.LensColour);
        _ownColours["santahat"] = AddOnColours(Set.Slots, "#c62f3f", "#f4f1ea", profile.LensColour);
        _ownColours["pumpkin"] = AddOnColours(Set.Slots, "#e2801f", "#4f7a34", profile.LensColour);
        for (int m = 0; m < 256; m++) _region[m] = (byte)Region(c.Kind, m, Set.IsDog);
    }

    private int Slot(string name) => Array.IndexOf(Set.Slots, name);

    internal static uint[] AddOnColours(string[] slots, string a, string b, string lens)
    {
        var map = new uint[slots.Length];
        var (ra, rb) = (Palette.Ramp(a), Palette.Ramp(b));
        void Set(string s, (int, int, int) c) => map[Array.IndexOf(slots, s)] = Palette.Pack(c);
        Set("a0", ra[1]); Set("a1", ra[3]); Set("a2", ra[4]); Set("b0", rb[1]); Set("b1", rb[3]); Set("b2", rb[4]); Set("aline", ra[0]);
        Set("lens", Palette.Parse(lens)); Set("lensglint", Palette.Parse("#e8f2ff"));
        return map;
    }

    // Regions: 0 base, 1 pattern, 2 second, 3 white, 4 belly. Later rules win.
    internal static int Region(CoatKind kind, int m, bool dog)
    {
        int r = 0;
        void If(int bit, int region) { if ((m & bit) != 0) r = region; }
        if (dog)
        {
            switch (kind)
            {
                case CoatKind.Light: If(B7, 4); break;
                case CoatKind.Tricolour: If(B4, 1); If(B1, 3); break;
                case CoatKind.Bicolour: If(B2, 3); break;
                case CoatKind.Saddle: If(B4, 1); If(B6, 1); break;
                case CoatKind.Spotted: If(B3, 1); break;
                case CoatKind.Brindle: If(B0, 1); break;
                case CoatKind.Merle: If(B5, 1); break;
                case CoatKind.WhiteMarkings: If(B1, 3); break;
                case CoatKind.Mask: If(B6, 1); break;
            }
            return r;
        }
        switch (kind)
        {
            case CoatKind.Tabby: If(B7, 4); If(B0, 1); break;
            case CoatKind.Tuxedo: If(B1, 3); break;
            case CoatKind.Bicolour: If(B2, 3); break;
            case CoatKind.Calico: If(B3, 1); If(B4, 2); break;
            case CoatKind.Tortoiseshell: If(B5, 1); break;
            case CoatKind.Colourpoint: If(B6, 1); break;
        }
        return r;
    }

    /// <summary>The coloured frame at its native size.</summary>
    public PixelImage Compose(string animation, int frame, bool mirror = false, Furniture furniture = Furniture.None, int clip = int.MaxValue)
    {
        var f = Set.Unpack(animation, frame);
        var im = new PixelImage(Set.Width, Set.Height);
        var fix = mirror ? _fixedMirrored : _fixed;
        for (int i = 0; i < im.Pixels.Length; i++)
        {
            int s = f.Slot[i];
            if (s != 0) im.Pixels[i] = _isFur[s] ? _fur[s, _region[f.Mark[i]]] : fix[s];
        }
        for (int a = 0; a < Set.AddOns.Length; a++)
        {
            if (!Profile.AddOns.Contains(Set.AddOns[a])) continue;
            var plane = f.AddOns[a];
            var colours = _ownColours.GetValueOrDefault(Set.AddOns[a], _addOn);
            for (int i = 0; i < plane.Length; i++)
                if (plane[i] != 0) im.Pixels[i] = colours[plane[i]];
        }
        if (mirror) im = im.Mirrored();
        if (furniture != Furniture.None) im = Place(im, furniture);
        if (clip < Set.Height) Array.Clear(im.Pixels, Math.Max(0, clip) * im.Width, (Set.Height - Math.Max(0, clip)) * im.Width);
        return im;
    }

    private PixelImage Place(PixelImage cat, Furniture furniture)
    {
        var p = PropSprites.Instance;
        bool bed = furniture == Furniture.Bed;
        PixelImage Part(int n) => bed ? p.Bed(Profile.Bed, Set.IsYoung, n, Profile.BedColourA, Profile.BedColourB) : p.Frame("box", n);
        var r = new PixelImage(Set.Width, Set.Height);
        var back = Part(0);
        int left = (Set.Width - back.Width) / 2, top = Set.GroundRow - back.Height;
        r.Draw(back, left, top);
        if (furniture == Furniture.Carton) // nothing may stick out through the sides of the box
        {
            cat = new PixelImage(cat.Width, cat.Height, (uint[])cat.Pixels.Clone());
            int rim = top + 22 + CartonSeat;
            for (int y = Math.Max(0, rim); y < cat.Height; y++)
                for (int x = 0; x < cat.Width; x++)
                    if (x < left + 11 || x > left + 101 || y >= Set.GroundRow) cat.Pixels[y * cat.Width + x] = 0;
        }
        r.Draw(cat, 0, -(bed ? p.Seat(Set.IsYoung) : furniture == Furniture.Carton ? CartonSeat : BoxSeat));
        r.Draw(Part(1), left, top);
        return r;
    }

    /// <summary>The coloured frame at the profile's size, from the cache when possible.</summary>
    public PixelImage Get(string animation, int frame, bool mirror, Furniture furniture, int percent, int clip = int.MaxValue)
    {
        var key = new Key(animation, frame, mirror, furniture, percent, Math.Min(clip, Set.Height));
        if (_cache.TryGetValue(key, out var node))
        {
            _order.Remove(node);
            _order.AddFirst(node);
            return node.Value.Image;
        }
        var im = Scaler.Scale(Compose(animation, frame, mirror, furniture, clip), percent);
        _cache[key] = _order.AddFirst((key, im));
        _pixels += im.Pixels.Length;
        while (_pixels > CacheLimit && _order.Count > 1)
        {
            var last = _order.Last!;
            _pixels -= last.Value.Image.Pixels.Length;
            _cache.Remove(last.Value.Key);
            _order.RemoveLast();
        }
        return im;
    }
}
