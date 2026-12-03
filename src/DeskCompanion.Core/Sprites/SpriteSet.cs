using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Sprites;

public sealed record Anchor(int[] Head, int[] Mouth, double Tilt);

public sealed record AnimationInfo(string Name, int Frames, int Ms, bool Loop, Anchor[] Anchors)
{
    public int First { get; init; }
    public double Duration => Frames * Ms / 1000.0;
}

/// <summary>One unpacked frame: what each pixel is, its markings, and one slot plane per add-on.</summary>
public sealed record Frame(byte[] Slot, byte[] Mark, byte[][] AddOns);

/// <summary>All animations of one species, age, and ear type. Frames stay packed until they are needed.</summary>
public sealed class SpriteSet
{
    private sealed record Meta(int Width, int Height, int Ground, string[] Slots, string[] Addons, int Corner, string Species,
        string Age, int[] Offsets, AnimationInfo[] Animations);

    private static readonly Dictionary<string, SpriteSet> Loaded = [];
    private readonly byte[] _data;
    private readonly int[] _offsets;
    private readonly Dictionary<string, AnimationInfo> _animations = [];

    public int Width { get; }
    public int Height { get; }
    /// <summary>The first pixel row below the feet.</summary>
    public int GroundRow { get; }
    /// <summary>Where a window's corner is in the frame, for the corner animations.</summary>
    public int CornerX { get; }
    public bool IsDog { get; }
    public bool IsYoung { get; }
    public string[] Slots { get; }
    public string[] AddOns { get; }
    public IReadOnlyDictionary<string, AnimationInfo> Animations => _animations;

    private SpriteSet(string name)
    {
        var m = JsonSerializer.Deserialize<Meta>(Resource(name + ".json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        _data = Resource(name + ".bin");
        _offsets = m.Offsets;
        (Width, Height, GroundRow, CornerX) = (m.Width, m.Height, m.Ground + 1, m.Corner);
        (IsDog, IsYoung, Slots, AddOns) = (m.Species == "dog", m.Age == "young", m.Slots, m.Addons);
        int first = 0;
        foreach (var a in m.Animations)
        {
            _animations[a.Name] = a with { First = first };
            first += a.Frames;
        }
    }

    public static SpriteSet Get(string name)
    {
        lock (Loaded)
            return Loaded.TryGetValue(name, out var s) ? s : Loaded[name] = new SpriteSet(name);
    }

    public static string NameFor(Species species, bool young, EarType ears) => species == Species.Cat
        ? young ? "kitten" : "cat"
        : (young ? "puppy_" : "dog_") + (ears == EarType.Pointed ? "pointed" : "floppy");

    public static SpriteSet For(CompanionProfile p) => Get(NameFor(p.Species, p.Young, p.Ears));

    public Frame Unpack(string animation, int frame)
    {
        int k = _animations[animation].First + frame, n = Width * Height;
        using var z = new ZLibStream(new MemoryStream(_data, _offsets[k], _offsets[k + 1] - _offsets[k]), CompressionMode.Decompress);
        byte[] Plane() { var b = new byte[n]; z.ReadExactly(b); return b; }
        return new Frame(Plane(), Plane(), [.. AddOns.Select(_ => Plane())]);
    }

    private bool[]? _usedMarks;

    /// <summary>Which marking values occur on fur in any frame; a coat pattern that uses none of them looks plain.</summary>
    public bool[] UsedMarks
    {
        get
        {
            lock (_animations)
            {
                if (_usedMarks is not null) return _usedMarks;
                var used = new bool[256];
                var fur = new bool[Slots.Length];
                foreach (var name in new[] { "fur0", "fur1", "fur2", "fur3", "outline", "crease" }) fur[Array.IndexOf(Slots, name)] = true;
                int n = Width * Height;
                byte[] slot = new byte[n], mark = new byte[n];
                for (int k = 0; k + 1 < _offsets.Length; k++)
                {
                    using var z = new ZLibStream(new MemoryStream(_data, _offsets[k], _offsets[k + 1] - _offsets[k]), CompressionMode.Decompress);
                    z.ReadExactly(slot); // only the first two planes are needed
                    z.ReadExactly(mark);
                    for (int i = 0; i < n; i++)
                        if (fur[slot[i]]) used[mark[i]] = true;
                }
                return _usedMarks = used;
            }
        }
    }

    internal static byte[] Resource(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }
}
