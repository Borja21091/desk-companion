namespace DeskCompanion.Core.Sprites;

public static class Scaler
{
    /// <summary>
    /// Scales by a percentage. Whole multiples repeat pixels. Other sizes average the source area of each target pixel,
    /// which is the same as enlarging first and then averaging.
    /// </summary>
    public static PixelImage Scale(PixelImage src, int percent)
    {
        if (percent == 100) return src;
        if (percent % 100 == 0) return Repeat(src, percent / 100);
        int w = Math.Max(1, src.Width * percent / 100), h = Math.Max(1, src.Height * percent / 100);
        var r = new PixelImage(w, h);
        double fx = (double)src.Width / w, fy = (double)src.Height / h;
        Span<double> sum = stackalloc double[4];
        for (int y = 0; y < h; y++)
        {
            double y0 = y * fy, y1 = y0 + fy;
            for (int x = 0; x < w; x++)
            {
                double x0 = x * fx, x1 = x0 + fx, total = 0;
                sum.Clear();
                for (int sy = (int)y0; sy < y1 && sy < src.Height; sy++)
                {
                    double wy = Math.Min(y1, sy + 1) - Math.Max(y0, sy);
                    for (int sx = (int)x0; sx < x1 && sx < src.Width; sx++)
                    {
                        double weight = wy * (Math.Min(x1, sx + 1) - Math.Max(x0, sx));
                        if (weight <= 0) continue;
                        uint p = src.Pixels[sy * src.Width + sx];
                        for (int c = 0; c < 4; c++) sum[c] += weight * (p >> (c * 8) & 255);
                        total += weight;
                    }
                }
                uint o = 0;
                if (total > 0)
                    for (int c = 0; c < 4; c++) o |= (uint)Math.Min(255, Math.Round(sum[c] / total)) << (c * 8);
                r.Pixels[y * w + x] = o;
            }
        }
        return r;
    }

    private static PixelImage Repeat(PixelImage src, int k)
    {
        var r = new PixelImage(src.Width * k, src.Height * k);
        for (int y = 0; y < r.Height; y++)
        {
            if (y % k != 0)
            {
                Array.Copy(r.Pixels, (y - 1) * r.Width, r.Pixels, y * r.Width, r.Width);
                continue;
            }
            for (int x = 0; x < src.Width; x++)
                Array.Fill(r.Pixels, src.Pixels[y / k * src.Width + x], y * r.Width + x * k, k);
        }
        return r;
    }
}
