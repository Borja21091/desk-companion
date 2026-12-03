using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion;

/// <summary>Small pictures for the choices in the settings window: the companion as it would look with that choice.</summary>
internal static class Thumbs
{
    public const int Size = 80; // shown at 40 points, so sharp on 2x screens
    private static readonly Dictionary<string, PixelImage> Cache = [];

    /// <summary>The whole body in one frame of an animation.</summary>
    public static PixelImage Body(CompanionProfile p, string animation = "sit", int frame = -1) =>
        Cached($"body|{animation}|{frame}|{SettingsStore.Export(p)}", () =>
        {
            var c = new Compositor(p);
            var a = c.Set.Animations[animation];
            return Fit(c.Compose(animation, frame < 0 ? a.Frames / 2 : Math.Min(frame, a.Frames - 1)), null);
        });

    /// <summary>A square around the head; <paramref name="down"/> moves it towards the neck (positive) or the hat (negative).</summary>
    public static PixelImage Head(CompanionProfile p, double down) =>
        Cached($"head|{down}|{SettingsStore.Export(p)}", () =>
        {
            if (p.AddOns.Contains(CompanionProfile.Seasonal)) // the hat of the season, or the Santa hat outside the seasons
                p = p with { AddOns = [.. p.AddOns.Where(a => a != CompanionProfile.Seasonal), Season.HatFor(DateTime.Today) ?? "santahat"] };
            var c = new Compositor(p);
            var head = c.Set.Animations["sit"].Anchors[0].Head;
            int side = (int)Math.Round(62 * (c.Set.IsYoung ? .8 : 1)), cx = head[0], cy = head[1] + (int)down;
            return Fit(c.Compose("sit", 0), (cx - side / 2, cy - side / 2, side, side));
        });

    public static PixelImage Bed(CompanionProfile p, BedStyle style) =>
        Cached($"bed|{style}|{p.Young}|{p.BedColourA}|{p.BedColourB}", () =>
        {
            var s = PropSprites.Instance;
            var im = new PixelImage(s.BedWidth, s.BedHeight);
            for (int part = 0; part < 2; part++) im.Draw(s.Bed(style, p.Young, part, p.BedColourA, p.BedColourB), 0, 0);
            return Fit(im, null);
        });

    private static PixelImage Cached(string key, Func<PixelImage> make)
    {
        if (Cache.TryGetValue(key, out var im)) return im;
        if (Cache.Count > 400) Cache.Clear();
        return Cache[key] = make();
    }

    /// <summary>Crops to the picture (or to the given square), scales it to fit, and centres it.</summary>
    private static PixelImage Fit(PixelImage src, (int X, int Y, int W, int H)? area)
    {
        var (x0, y0, w, h) = area ?? Bounds(src);
        var crop = new PixelImage(Math.Max(1, w), Math.Max(1, h));
        crop.Draw(src, -x0, -y0);
        int percent = Math.Max(1, Size * 100 / Math.Max(w, h));
        var small = Scaler.Scale(crop, Math.Min(percent, 200));
        var r = new PixelImage(Size, Size);
        r.Draw(small, (Size - small.Width) / 2, (Size - small.Height) / 2);
        return r;
    }

    private static (int, int, int, int) Bounds(PixelImage im)
    {
        int l = im.Width, t = im.Height, r = -1, b = -1;
        for (int y = 0; y < im.Height; y++)
            for (int x = 0; x < im.Width; x++)
                if (im.Pixels[y * im.Width + x] >> 24 != 0) (l, t, r, b) = (Math.Min(l, x), Math.Min(t, y), Math.Max(r, x), Math.Max(b, y));
        if (r < 0) return (0, 0, im.Width, im.Height);
        int w = r - l + 1, h = b - t + 1, side = Math.Max(w, h); // square, so that all pictures of a list have the same scale feel
        return (l - (side - w) / 2, t - (side - h) / 2, side, side);
    }
}
