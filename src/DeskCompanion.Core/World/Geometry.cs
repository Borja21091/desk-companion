namespace DeskCompanion.Core.World;

public readonly record struct RectD(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
    public bool Contains(double x, double y) => x >= Left && x < Right && y >= Top && y < Bottom;
    public bool Intersects(RectD o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;
    public RectD Offset(double dx, double dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
}

public sealed record ScreenInfo(RectD Bounds, RectD WorkArea);

/// <summary>A visible top-level window of another application.</summary>
public sealed record WindowInfo(long Id, RectD Rect, bool Maximised = false);

[Flags]
public enum QuietReason { None = 0, Fullscreen = 1, Presentation = 2, Locked = 4 }

/// <summary>Everything the companion knows about the desktop at one moment. Units: pixels on Windows, points on macOS.</summary>
public sealed record DesktopSnapshot
{
    public IReadOnlyList<ScreenInfo> Screens { get; init; } = [];
    /// <summary>Front to back.</summary>
    public IReadOnlyList<WindowInfo> Windows { get; init; } = [];
    public double CursorX { get; init; }
    public double CursorY { get; init; }
    public RectD? Caret { get; init; }
    public QuietReason Quiet { get; init; }
    public DateTime LocalTime { get; init; }
    /// <summary>A count that grows with each key press. Only the number is known, never the key.</summary>
    public long KeyPresses { get; init; }
    /// <summary>Seconds since the last key press or mouse input.</summary>
    public double IdleSeconds { get; init; }
}

/// <summary>An edge to stand on. WindowId is 0 for a screen's floor.</summary>
public sealed record Platform(long WindowId, double Left, double Right, double Y, bool LeftCorner, bool RightCorner, RectD Owner)
{
    public bool IsFloor => WindowId == 0;
    public double Width => Right - Left;
    public bool Spans(double x, double slack = 0) => x >= Left - slack && x <= Right + slack;
}

public static class PlatformBuilder
{
    private const double FloorMargin = 40;

    /// <param name="scale">Companion size, 1 = native.</param>
    public static List<Platform> Build(DesktopSnapshot d, double scale, bool windowTops = true)
    {
        var result = new List<Platform>();
        foreach (var s in d.Screens)
            result.Add(new Platform(0, s.WorkArea.Left, s.WorkArea.Right, s.WorkArea.Bottom, false, false, s.WorkArea));
        if (!windowTops) return result;
        for (int i = 0; i < d.Windows.Count; i++)
        {
            var w = d.Windows[i];
            if (w.Maximised) continue;
            double y = w.Rect.Top;
            foreach (var s in d.Screens)
            {
                // Needs head room above and must not be at the floor.
                if (y < s.WorkArea.Top + 70 * scale || y > s.WorkArea.Bottom - FloorMargin) continue;
                double l = Math.Max(w.Rect.Left, s.WorkArea.Left), r = Math.Min(w.Rect.Right, s.WorkArea.Right);
                if (r <= l) continue;
                var parts = new List<(double L, double R)> { (l, r) };
                for (int j = 0; j < i; j++)
                {
                    var o = d.Windows[j].Rect;
                    if (o.Top <= y && o.Bottom > y) parts = Subtract(parts, o.Left, o.Right);
                }
                foreach (var (pl, pr) in parts)
                    if (pr - pl >= 90 * scale)
                        result.Add(new Platform(w.Id, pl, pr, y,
                            pl == w.Rect.Left && pl - 45 * scale >= s.WorkArea.Left, pr == w.Rect.Right && pr + 45 * scale <= s.WorkArea.Right, w.Rect));
            }
        }
        return result;
    }

    public static List<(double L, double R)> Subtract(List<(double L, double R)> parts, double left, double right)
    {
        var r = new List<(double, double)>();
        foreach (var (l, e) in parts)
        {
            if (right <= l || left >= e) { r.Add((l, e)); continue; }
            if (left > l) r.Add((l, left));
            if (right < e) r.Add((right, e));
        }
        return r;
    }

    /// <summary>The neighbouring floor that continues this one at the same height, if any.</summary>
    public static Platform? Neighbour(IReadOnlyList<Platform> all, Platform floor, int side) =>
        all.FirstOrDefault(p => p.IsFloor && p != floor && Math.Abs(p.Y - floor.Y) < 1 &&
            Math.Abs(side > 0 ? p.Left - floor.Right : p.Right - floor.Left) < 1);
}
