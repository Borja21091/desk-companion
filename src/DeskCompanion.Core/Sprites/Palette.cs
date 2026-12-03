using System.Globalization;

namespace DeskCompanion.Core.Sprites;

/// <summary>Colour ramps. The rules are the same as in art/preview.py; golden tests compare both.</summary>
public static class Palette
{
    public static bool IsColour(string? s) =>
        s is { Length: 7 } && s[0] == '#' && uint.TryParse(s.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);

    public static (int R, int G, int B) Parse(string s)
    {
        uint v = uint.Parse(s.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((int)(v >> 16 & 255), (int)(v >> 8 & 255), (int)(v & 255));
    }

    /// <summary>Outline, then fur shades 0 (dark) to 3 (light).</summary>
    public static (int R, int G, int B)[] Ramp(string colour)
    {
        var (r, g, b) = Parse(colour);
        var (h, l, s) = ToHls(r / 255.0, g / 255.0, b / 255.0);
        if (l < 0.22)
        {
            (int, int, int) Dark(double add, double hue)
            {
                double d = Mod(0.66 - h + 0.5, 1) - 0.5;
                return Bytes(FromHls(Mod(h + d * hue, 1), Math.Max(.03, Math.Min(.9, l + add)), s));
            }
            return [Dark(-0.10, .1), Dark(-0.05, .1), Dark(0, .05), Dark(0.06, .05), Dark(0.13, .1)];
        }
        (int, int, int) Make(double dl, double dh, double ds)
        {
            double target = dl < 0 ? 0.70 : 0.13;
            double d = Mod(target - h + 0.5, 1) - 0.5;
            double ll = Math.Max(0.05, Math.Min(0.985, dl < 0 ? l * (1 + dl) : l + (1 - l) * dl));
            var rgb = FromHls(Mod(h + d * dh, 1), ll, Math.Max(0, Math.Min(1, s * (1 + ds))));
            if (dl < 0 && l > 0.6)
            {
                var lilac = FromHls(0.69, ll, 0.16);
                double k = Math.Min(0.75, (l - 0.6) * 2.2);
                rgb = (rgb.R + (lilac.R - rgb.R) * k, rgb.G + (lilac.G - rgb.G) * k, rgb.B + (lilac.B - rgb.B) * k);
            }
            return Bytes(rgb);
        }
        return [Make(-0.72, .07, -.15), Make(-0.34, .07, -.12), Make(-0.16, .035, -.08), Make(0, 0, 0), Make(0.28, .05, 0)];
    }

    public static uint Pack((int R, int G, int B) c, byte a = 255)
    {
        uint P(int v) => (uint)((v * a + 127) / 255);
        return (uint)a << 24 | P(c.R) << 16 | P(c.G) << 8 | P(c.B);
    }

    private static double Mod(double a, double m) => a - m * Math.Floor(a / m);

    private static (int, int, int) Bytes((double R, double G, double B) c) =>
        ((int)Math.Round(c.R * 255), (int)Math.Round(c.G * 255), (int)Math.Round(c.B * 255));

    private static (double H, double L, double S) ToHls(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double sum = max + min, range = max - min, l = sum / 2;
        if (min == max) return (0, l, 0);
        double s = l <= 0.5 ? range / sum : range / (2 - max - min);
        double rc = (max - r) / range, gc = (max - g) / range, bc = (max - b) / range;
        double h = r == max ? bc - gc : g == max ? 2 + rc - bc : 4 + gc - rc;
        return (Mod(h / 6, 1), l, s);
    }

    private static (double R, double G, double B) FromHls(double h, double l, double s)
    {
        if (s == 0) return (l, l, l);
        double m2 = l <= 0.5 ? l * (1 + s) : l + s - l * s, m1 = 2 * l - m2;
        return (V(m1, m2, h + 1.0 / 3), V(m1, m2, h), V(m1, m2, h - 1.0 / 3));

        static double V(double m1, double m2, double hue)
        {
            hue = Mod(hue, 1);
            if (hue < 1.0 / 6) return m1 + (m2 - m1) * hue * 6;
            if (hue < 0.5) return m2;
            if (hue < 2.0 / 3) return m1 + (m2 - m1) * (2.0 / 3 - hue) * 6;
            return m1;
        }
    }
}
