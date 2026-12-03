using System.IO.Compression;
using System.Text.Json;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.Tests;

public class SpriteTests
{
    private static readonly JsonDocument Golden = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", "golden.json")));
    public static readonly string[] SetNames = ["cat", "kitten", "dog_floppy", "dog_pointed", "puppy_floppy", "puppy_pointed"];

    private static CompanionProfile ProfileFor(string set, string coat) => new()
    {
        Species = set.StartsWith("dog") || set.StartsWith("puppy") ? Species.Dog : Species.Cat,
        Young = set.StartsWith("kitten") || set.StartsWith("puppy"),
        Ears = set.EndsWith("pointed") ? EarType.Pointed : EarType.Floppy,
        Coat = CompanionProfile.CoatsFor(set.StartsWith("dog") || set.StartsWith("puppy") ? Species.Dog : Species.Cat)[coat],
    };

    [Fact]
    public void Colours_match_the_reference_renderings()
    {
        using var z = new ZLibStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Golden", "golden.bin")), CompressionMode.Decompress);
        var raw = new byte[160 * 160 * 4];
        int n = 0;
        foreach (var c in Golden.RootElement.GetProperty("cases").EnumerateArray())
        {
            z.ReadExactly(raw);
            string set = c.GetProperty("set").GetString()!;
            bool dog = c.GetProperty("dog").GetBoolean();
            var p = ProfileFor(set, c.GetProperty("coat").GetString()!) with
            {
                AddOns = [.. c.GetProperty("addons").EnumerateArray().Select(a => a.GetString()!)],
                EyeLeft = dog ? "#8a5a2c" : "#7fbf3f", EyeRight = dog ? "#8a5a2c" : "#7fbf3f",
            };
            var im = new Compositor(p).Compose(c.GetProperty("animation").GetString()!, c.GetProperty("frame").GetInt32());
            for (int i = 0; i < im.Pixels.Length; i++)
            {
                byte a = raw[i * 4 + 3];
                uint expected = a == 0 ? 0 : Palette.Pack((raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2]), a);
                Assert.True(expected == im.Pixels[i], $"{c} pixel {i % 160},{i / 160}: {expected:x8} {im.Pixels[i]:x8}");
            }
            n++;
        }
        Assert.Equal(36, n);
    }

    [Fact]
    public void Every_coat_preset_matches_the_generator()
    {
        foreach (var (species, presets) in new[] { ("cat", CoatPresets.Cat), ("dog", CoatPresets.Dog) })
        {
            var gen = Golden.RootElement.GetProperty("coats").GetProperty(species);
            Assert.Equal(gen.EnumerateObject().Select(o => o.Name), presets.Keys);
            foreach (var o in gen.EnumerateObject()) Assert.Equal(o.Value.GetProperty("base").GetString(), presets[o.Name].Base);
        }
    }

    [Fact]
    public void All_sets_have_the_same_actions_and_all_frames_unpack()
    {
        var names = SpriteSet.Get("cat").Animations.Keys.Order().ToList();
        Assert.Equal(45, names.Count);
        foreach (var s in SetNames)
        {
            var set = SpriteSet.Get(s);
            Assert.Equal(names, set.Animations.Keys.Order());
            foreach (var a in set.Animations.Values)
                for (int f = 0; f < a.Frames; f++)
                {
                    var fr = set.Unpack(a.Name, f);
                    Assert.Equal(set.AddOns.Length, fr.AddOns.Length);
                    Assert.Contains(fr.Slot, v => v != 0);
                    Assert.All(fr.Slot, v => Assert.InRange(v, 0, set.Slots.Length - 1));
                }
        }
    }

    [Fact]
    public void Every_coat_pattern_marks_different_fur_on_every_set()
    {
        foreach (var name in SetNames)
        {
            var set = SpriteSet.Get(name);
            var masks = new HashSet<string>();
            foreach (var k in CoatPresets.KindsFor(set.IsDog ? Species.Dog : Species.Cat).Where(k => k != CoatKind.Solid))
            {
                string mask = new([.. Enumerable.Range(0, 256).Select(m => set.UsedMarks[m] && Compositor.Region(k, m, set.IsDog) != 0 ? '1' : '0')]);
                Assert.True(mask.Contains('1'), $"{name}: {k} shows nothing");
                Assert.True(masks.Add(mask), $"{name}: {k} looks like another pattern");
            }
        }
    }

    [Fact]
    public void Mirroring_keeps_each_odd_eye_on_its_own_side()
    {
        var p = new CompanionProfile { EyeLeft = "#0000ff", EyeRight = "#ffcc00" };
        var c = new Compositor(p);
        var plain = c.Compose("held", 2);      // symmetric front view
        var mirror = c.Compose("held", 2, true);
        uint left = Palette.Pack(Palette.Ramp("#0000ff")[2]);
        double Middle(PixelImage im) => im.Pixels.Select((v, i) => (v, i)).Where(t => t.v == left).Average(t => t.i % 160);
        Assert.True(Middle(plain) < 80);
        Assert.True(Middle(mirror) < 80);
    }

    [Fact]
    public void Mirrored_add_ons_follow_the_head()
    {
        var c = new Compositor(new CompanionProfile { AddOns = ["tophat"] });
        Assert.Equal(new Compositor(new CompanionProfile { AddOns = ["tophat"], EyeLeft = "#7fbf3f" }).Compose("idle", 0).Mirrored().Pixels, c.Compose("idle", 0, true).Pixels);
    }

    [Theory]
    [InlineData(100, 160), InlineData(50, 80), InlineData(125, 200), InlineData(200, 320), InlineData(375, 600), InlineData(400, 640)]
    public void Scaling_gives_the_expected_size_and_keeps_the_mean(int percent, int size)
    {
        var im = new Compositor(new CompanionProfile()).Compose("idle", 0);
        var s = Scaler.Scale(im, percent);
        Assert.Equal((size, size), (s.Width, s.Height));
        double Mean(PixelImage q) => q.Pixels.Average(v => (double)(v >> 24));
        Assert.Equal(Mean(im), Mean(s), 0.6);
        // premultiplied: no channel may exceed alpha
        Assert.DoesNotContain(s.Pixels, v => (v >> 16 & 255) > v >> 24 || (v >> 8 & 255) > v >> 24 || (v & 255) > v >> 24);
    }

    [Fact]
    public void Clip_removes_everything_below()
    {
        var im = new Compositor(new CompanionProfile()).Compose("idle", 0, clip: 100);
        Assert.DoesNotContain(im.Pixels.Skip(100 * 160), v => v != 0);
        Assert.Contains(im.Pixels.Take(100 * 160), v => v != 0);
    }

    [Fact]
    public void Bed_size_follows_age()
    {
        int Width(bool young)
        {
            var im = PropSprites.Instance.Bed(BedStyle.Cushion, young, 1, "#6f86b8", "#efe6d6");
            var xs = im.Pixels.Select((v, i) => (v, i)).Where(t => t.v != 0).Select(t => t.i % im.Width).ToList();
            return xs.Max() - xs.Min() + 1;
        }
        Assert.InRange(Width(false), 128, 142);
        Assert.InRange(Width(true), 92, 104);
    }

    [Fact]
    public void Cache_stays_within_its_limit()
    {
        var c = new Compositor(new CompanionProfile()) { CacheLimit = 100_000 };
        for (int i = 0; i < 12; i++) c.Get("walk", i, false, Furniture.None, 100);
        Assert.Same(c.Get("walk", 11, false, Furniture.None, 100), c.Get("walk", 11, false, Furniture.None, 100));
        Assert.NotNull(c.Get("walk", 0, true, Furniture.Bed, 200));
    }
}
