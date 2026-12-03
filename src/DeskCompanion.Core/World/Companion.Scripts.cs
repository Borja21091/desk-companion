using DeskCompanion.Core.Behaviour;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.World;

public sealed partial class Companion
{
    private double _petTime;

    // Ground speed that matches the paws, so that the feet do not slide (native pixels per second).
    private double WalkSpeed => (_set.IsDog ? 60 : 44) * Grown * Scale;
    private double RunSpeed => (_set.IsDog ? 300 : 230) * Grown * Scale;
    private double StalkSpeed => (_set.IsDog ? 29 : 19) * Grown * Scale;
    private double Half => 38 * Scale * Grown;

    // ---- choosing ------------------------------------------------------------------------------------------------------
    private static readonly ActionDef[] Actions =
    [
        new("idle", 2.0) { Energy = -.5, Cooldown = 0 },
        new("look", 1.5) { Curiosity = 1, Cooldown = 8 },
        new("sit", 2.0) { Energy = -.6, Cooldown = 10 },
        new("groom", 1.2) { Energy = -.3, Cooldown = 25 },
        new("washface", 1.0) { Cooldown = 25 },
        new("stretch", .8) { Cooldown = 40 },
        new("yawn", .6) { Energy = -1, Need = n => n.Rest, Cooldown = 40 },
        new("loaf", 1.2) { Energy = -1.2, Need = n => n.Rest, Cooldown = 30 },
        new("sleep", 1.2) { Energy = -2, Need = n => n.Rest * 1.4, Cooldown = 90 },
        new("walk", 3.0) { Energy = .8, Curiosity = .5, Cooldown = 0 },
        new("patrol", 1.0) { Curiosity = 1.2, Energy = .5, Need = n => n.Boredom, Cooldown = 60 },
        new("zoomies", .5) { Energy = 2.4, Mischief = 1.2, Need = n => n.Boredom, Cooldown = 90 },
        new("jump", 1.6) { Energy = .8, Boldness = 1.2, Curiosity = .6, Need = n => n.Boredom, Cooldown = 20 },
        new("climb", 1.2) { Boldness = 1.2, Mischief = .8, Need = n => n.Boredom, Cooldown = 40 },
        new("jumpdown", .9) { Energy = .5, Cooldown = 30 },
        new("corner", 2.0) { Boldness = .8, Cooldown = 40 },
        new("hunt", 1.4) { Mischief = 1.6, Energy = 1, Boldness = 1, Need = n => n.Boredom, Cooldown = 25 },
        new("chase", 6.0) { Energy = 1, Cooldown = 1 },
        new("eat", 10) { Need = n => .6 + n.Hunger, Cooldown = 0 },
        new("speak", .6) { Boldness = 1, Affection = .5, Need = n => Math.Max(n.Affection, n.Hunger), Cooldown = 60 },
        new("wave", .4) { Affection = 1.5, Boldness = .5, Cooldown = 60 },
        new("wiggle", .4) { Energy = 1, Mischief = 1, Cooldown = 45 },
        new("scratch", 1.6) { Mischief = 1, Energy = .5, Need = n => n.Boredom, Cooldown = 90 },
        new("carton", 1.8) { Curiosity = 1.2, Energy = -.3, Cooldown = 120 },
        new("peekedge", .8) { Curiosity = 1, Mischief = 1, Cooldown = 120 },
        new("fetch", 30) { Energy = .5, Cooldown = 1 },
    ];

    public static IReadOnlyList<ActionDef> AllActions => Actions;

    private void Decide()
    {
        if (_world.Focus.Phase == FocusPhase.Work) { Run("focus", FocusScript()); return; }
        if (_world.Laser) { Run("laser", LaserScript()); return; }
        if (_pendingTrick is { } trick) { _pendingTrick = null; Trick(trick); return; }
        if (TakePending()) return;
        var possible = Actions.Where(a => CanDo(a.Name)).ToList();
        var t = _world.Settings.TimeOfDay ? DayRhythm.Adjust(Profile.Temperament, _world.Desktop.LocalTime.Hour) : Profile.Temperament;
        var a = _brain.Choose(possible, t, Needs, _world.Now);
        string name = a?.Name ?? "idle";
        Run(name, ScriptFor(name));
    }

    private double CursorDistance => Math.Abs(_world.Desktop.CursorX - X);

    private bool CanDo(string name) => name switch
    {
        "hunt" => _world.Settings.CursorPlay && CursorDistance < 420 * Math.Max(1, Scale) && CursorDistance > 60 * Scale && Math.Abs(_world.Desktop.CursorY - Y) < 260 * Math.Max(1, Scale),
        "chase" => Reachable(PropKind.Ball) is not null,
        "fetch" => IsDog && Reachable(PropKind.Ball) is { } b && _world.Now - b.Thrown < 8,
        "eat" => Reachable(PropKind.Treat) is { Resting: true },
        "scratch" => Reachable(PropKind.Post) is { Resting: true },
        "carton" => Reachable(PropKind.Carton) is { Resting: true },
        "peekedge" => Platform is { IsFloor: false } p && p.Width > 200 * Scale,
        "jump" => JumpTargets().Any(),
        "climb" => ClimbTargets().Any(),
        "jumpdown" => Platform is { IsFloor: false },
        "corner" => Platform is { IsFloor: false, LeftCorner: true } or { IsFloor: false, RightCorner: true },
        "zoomies" or "patrol" => Platform is { } p && p.Width > 260 * Scale,
        _ => true,
    };

    /// <summary>A prop on the same edge, or below so that jumping down reaches it.</summary>
    private Prop? Reachable(PropKind kind)
    {
        if (_world.Find(kind) is not { } p || Platform is null || p.InUseBy(this)) return null;
        return Math.Abs(p.Y - Y) < 90 * Scale && Platform.Spans(p.X) || p.Y > Y + 20 ? p : null;
    }

    private IEnumerable<Platform> JumpTargets() => Platforms.Where(p => p != Platform && !p.IsFloor &&
        Y - p.Y is > 20 and < 430 && Math.Abs(Math.Clamp(X, p.Left + Half, p.Right - Half) - X) < 460 * Math.Max(1, Scale));

    private IEnumerable<(Platform P, int Side, double X)> ClimbTargets()
    {
        if (Platform is not { IsFloor: true } f) yield break;
        foreach (var p in Platforms)
        {
            if (p.IsFloor || p.Owner.Bottom < Y - 60 * Scale || Y - p.Y < 120 * Scale) continue;
            double off = 32 * Scale * Grown; // the wall's place in the climbing frames
            foreach (var (side, corner, x) in new[] { (1, p.LeftCorner, p.Left - off), (-1, p.RightCorner, p.Right + off) })
                if (corner && f.Spans(x, -Half) && SideVisible(p, side > 0 ? p.Left - 4 : p.Right + 4)) yield return (p, side, x);
        }
    }

    /// <summary>No window in front covers the side that would be climbed.</summary>
    private bool SideVisible(Platform p, double x)
    {
        foreach (var w in _world.Desktop.Windows)
        {
            if (w.Id == p.WindowId) return true;
            if (w.Rect.Left < x + 30 * Scale && w.Rect.Right > x - 30 * Scale && w.Rect.Bottom > p.Y && w.Rect.Top < Y) return false;
        }
        return true;
    }

    private IEnumerable<int> ScriptFor(string name) => name switch
    {
        "look" => Once("look"),
        "sit" => Seated("sit", 4, 14),
        "groom" => Seated("groom", 3, 8),
        "washface" => Seated("washface", 2.5, 6),
        "stretch" => Once("stretch"),
        "yawn" => Seated("yawn", 0, 0),
        "loaf" => LoafScript(),
        "sleep" => SleepScript(),
        "walk" => WalkScript(),
        "patrol" => PatrolScript(),
        "zoomies" => ZoomiesScript(),
        "jump" => JumpScript(),
        "climb" => ClimbScript(),
        "jumpdown" => JumpDownScript(),
        "corner" => CornerScript(),
        "hunt" => HuntScript(),
        "chase" => ChaseScript(),
        "eat" => EatScript(),
        "speak" => Once("speak"),
        "wave" => Seated("wave", 2, 4),
        "wiggle" => Loop("wiggle", 1.2, 2.5),
        "scratch" => ScratchScript(),
        "carton" => CartonScript(),
        "peekedge" => PeekEdgeScript(),
        "fetch" => FetchScript(),
        _ => Loop("idle", 2, 6),
    };

    // ---- pieces ----------------------------------------------------------------------------------------------------------
    private double Between(double a, double b) => a + (b - a) * Random.NextDouble();

    private IEnumerable<int> Once(string animation)
    {
        Play(animation);
        while (!AnimationDone) yield return 0;
    }

    private IEnumerable<int> Loop(string animation, double min, double max)
    {
        Play(animation);
        for (double t = Between(min, max); t > 0; t -= _dt) yield return 0;
    }

    private IEnumerable<int> Seated(string animation, double min, double max)
    {
        foreach (var _ in Once("sitdown")) yield return 0;
        if (max == 0) foreach (var _ in Once(animation)) yield return 0;
        else foreach (var _ in Loop(animation, min, max)) yield return 0;
        Needs.Rest = Math.Max(0, Needs.Rest - .02);
    }

    private IEnumerable<int> Face(int direction)
    {
        if (direction == Facing) yield break;
        foreach (var _ in Once("turn")) yield return 0;
        Facing = direction;
        Play("idle");
    }

    /// <summary>Moves along the current platform; ends early at its ends or when the platform changes under it.</summary>
    /// <param name="exact">Goes to the point even when it is nearer to the end of the edge than half the body (corners).</param>
    private IEnumerable<int> GoTo(double x, string gait = "walk", bool exact = false)
    {
        if (Platform is null) yield break;
        long id = Platform.WindowId;
        x = exact ? Math.Clamp(x, Platform.Left, Platform.Right) : ClampToFloor(x);
        if (Math.Abs(x - X) < 3) yield break;
        foreach (var _ in Face(Math.Sign(x - X))) yield return 0;
        Play(gait);
        double speed = gait switch { "run" => RunSpeed, "stalk" => StalkSpeed, _ => WalkSpeed };
        for (double limit = Math.Abs(x - X) / speed * 2 + 2; limit > 0; limit -= _dt)
        {
            if (Platform is null || Platform.WindowId != id) break;
            double step = speed * _dt;
            if (Math.Abs(x - X) <= step) { X = x; break; }
            X += Math.Sign(x - X) * step;
            yield return 0;
        }
        Play("idle");
    }

    private double ClampToFloor(double x)
    {
        if (Platform is null) return x;
        var (l, r) = (Platform.Left, Platform.Right);
        if (Platform.IsFloor) // floors that line up are one path
        {
            for (var p = Platform; (p = PlatformBuilder.Neighbour(Platforms, p!, -1)) is not null && l > p.Left;) l = p.Left;
            for (var p = Platform; (p = PlatformBuilder.Neighbour(Platforms, p!, 1)) is not null && r < p.Right;) r = p.Right;
        }
        return r - l < 2 * Half ? (l + r) / 2 : Math.Clamp(x, l + Half, r - Half);
    }

    private void Hearts(int n)
    {
        for (int i = 0; i < n; i++) _world.Add(PropKind.Heart, X + Between(-18, 18) * Scale, Y - Between(60, 80) * Scale * Grown, .66, Profile.SizePercent);
    }

    // ---- calm ----------------------------------------------------------------------------------------------------------------
    private IEnumerable<int> LoafScript()
    {
        foreach (var _ in Once("sitdown")) yield return 0;
        foreach (var _ in Once("liedown")) yield return 0;
        foreach (var _ in Loop("loaf", 10, 35)) yield return 0;
        Needs.Rest = Math.Max(0, Needs.Rest - .1);
    }

    private IEnumerable<int> SleepScript() => SleepScript(null);

    /// <summary>Goes to its bed when it can and sleeps; with <paramref name="until"/>, until that is true.</summary>
    private IEnumerable<int> SleepScript(Func<bool>? until)
    {
        var bed = _world.BedOf(this);
        bool inBed = false;
        Stats.Naps++;
        if (bed is { Resting: true, Held: false, Hidden: false } && Platform is not null && Math.Abs(bed.Y - Y) < 2 && ClampToFloor(bed.X) == bed.X && bed.SupportWindow == Platform.WindowId)
        {
            foreach (var _ in GoTo(bed.X)) yield return 0;
            inBed = Math.Abs(bed.X - X) < 4 && bed is { Resting: true, Held: false, Gone: false };
        }
        if (inBed)
        {
            X = bed!.X;
            bed.Hidden = true;
            Use(bed);
            Furniture = Furniture.Bed;
        }
        var (how, pose) = new[] { ("bed_circle", "sleep"), ("bed_knead", "sleep"), ("bed_flop", "sleep_side"), ("bed_doze", "sleep_loaf"), ("bed_roll", "sleep_back") }[Random.Next(5)];
        if (how is "bed_doze" or "bed_roll")
        {
            foreach (var _ in Once("sitdown")) yield return 0;
            foreach (var _ in Once("liedown")) yield return 0;
        }
        foreach (var _ in Once(how)) yield return 0;
        Play(pose);
        double next = 2;
        for (double t = Between(30, 120 + 120 * (1 - Profile.Temperament.Energy)); until is null ? t > 0 : !until(); t -= _dt)
        {
            Needs.Rest = Math.Max(0, Needs.Rest - _dt / 150);
            if ((next -= _dt) <= 0)
            {
                next = Between(6, 12);
                _world.Add(PropKind.Sleep, X + Facing * 48 * Scale * Grown, Y - (inBed ? 62 : 46) * Scale * Grown, 2.2, Profile.SizePercent, this);
            }
            yield return 0;
        }
        foreach (var _ in Once("wake")) yield return 0;
        if (inBed) LeaveBed();
    }

    private void LeaveBed()
    {
        if (_world.BedOf(this) is { } b) b.Hidden = false;
        Furniture = Furniture.None;
        UsingProp = null;
    }

    private IEnumerable<int> CornerScript()
    {
        if (Platform is not { IsFloor: false } p) yield break;
        int side = p.LeftCorner && p.RightCorner ? Random.Next(2) * 2 - 1 : p.RightCorner ? 1 : -1;
        // The corner is at a fixed place in the frames.
        double x = (side > 0 ? p.Right : p.Left) - side * (_set.CornerX - _set.Width / 2) * Scale;
        foreach (var _ in GoTo(x, exact: true)) yield return 0;
        if (Platform is null || Math.Abs(X - x) > 4) yield break;
        foreach (var _ in Face(side)) yield return 0;
        string how = new[] { "corner_sit", "corner_lie", "corner_watch", "corner_sleep" }[Random.Next(4)];
        foreach (var _ in how == "corner_watch" ? Loop(how, 3, 8) : Loop(how, 12, 45)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .15);
        Needs.Rest = Math.Max(0, Needs.Rest - (how == "corner_sleep" ? .2 : .05));
    }

    private IEnumerable<int> PettedScript()
    {
        _petTime = 2.2;
        Play("petted");
        double next = .3;
        while ((_petTime -= _dt) > 0)
        {
            if ((next -= _dt) <= 0) { next = .8; Hearts(1); }
            yield return 0;
        }
    }

    // ---- moving ----------------------------------------------------------------------------------------------------------------
    private IEnumerable<int> WalkScript()
    {
        if (Platform is null) yield break;
        foreach (var _ in GoTo(X + Between(80, 380) * Scale * (Random.Next(2) * 2 - 1))) yield return 0;
        foreach (var _ in Loop("idle", .5, 2)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .02);
    }

    private IEnumerable<int> PatrolScript()
    {
        if (Platform is null) yield break;
        foreach (var end in new[] { Platform.Left, Platform.Right })
        {
            foreach (var _ in GoTo(end)) yield return 0;
            foreach (var _ in Once("look")) yield return 0;
        }
        Needs.Boredom = Math.Max(0, Needs.Boredom - .2);
    }

    private IEnumerable<int> ZoomiesScript()
    {
        for (int i = Random.Next(2, 5); i > 0 && Platform is not null; i--)
        {
            double room = Math.Min(700 * Scale, Platform.Width);
            double x = X + (X > (Platform.Left + Platform.Right) / 2 ? -1 : 1) * Between(.4, .9) * room;
            foreach (var _ in GoTo(x, "run")) yield return 0;
        }
        foreach (var _ in Seated("sit", 1, 3)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .4);
        Needs.Rest = Math.Min(1, Needs.Rest + .1);
    }

    private IEnumerable<int> AvoidScript(RectD caret)
    {
        double away = (Body.Width / 2 + 90 * Scale) * (X < (caret.Left + caret.Right) / 2 ? -1 : 1);
        double x = X + away;
        if (Math.Abs(ClampToFloor(x) - X) < Math.Abs(away) * .6) x = X - away * 1.4;
        foreach (var _ in GoTo(x, "run")) yield return 0;
        foreach (var _ in Loop("idle", .5, 1)) yield return 0;
    }

    /// <summary>Flies in an arc to a point on a platform.</summary>
    private IEnumerable<int> Leap(double tx, double ty)
    {
        if (Math.Abs(tx - X) > 4) foreach (var _ in Face(Math.Sign(tx - X))) yield return 0;
        Play("jump");
        while (_animTime < .14) yield return 0; // crouch
        _free = true;
        Platform = null;
        double x0 = X, y0 = Y, dist = Math.Sqrt((tx - X) * (tx - X) + (ty - Y) * (ty - Y));
        double time = .35 + dist / (1000 * Math.Max(1, Scale)), top = Math.Max(40 * Scale, dist * .18);
        for (double t = 0; t < 1; t += _dt / time)
        {
            X = x0 + (tx - x0) * t;
            double line = y0 + (ty - y0) * t, before = Y;
            Y = line - 4 * top * t * (1 - t);
            if (Y > before + .5) Play("fall", false);
            yield return 0;
        }
        (X, Y) = (tx, ty);
        _free = false;
        Platform = Support(null);
        if (Platform is null) { BeginFall(); yield break; }
        foreach (var _ in Once("land")) yield return 0;
    }

    private IEnumerable<int> JumpScript()
    {
        var t = JumpTargets().ToList();
        if (t.Count == 0) yield break;
        var p = t[Random.Next(t.Count)];
        double x = Math.Clamp(X + Between(-60, 60) * Scale, p.Left + Half, Math.Max(p.Left + Half, p.Right - Half));
        foreach (var _ in Loop("wiggle", .4, .8)) yield return 0;
        foreach (var _ in Leap(x, p.Y)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .1);
    }

    private IEnumerable<int> JumpDownScript()
    {
        if (Platform is not { } p) yield break;
        int side = X < (p.Left + p.Right) / 2 ? -1 : 1;
        foreach (var _ in JumpOff(p, side)) yield return 0;
    }

    private IEnumerable<int> JumpOff(Platform p, int side)
    {
        double edge = side < 0 ? p.Left : p.Right, x = edge + side * 70 * Scale;
        if (_world.ScreenAt(x, p.Y) is null) { side = -side; edge = side < 0 ? p.Left : p.Right; x = edge + side * 70 * Scale; }
        foreach (var _ in GoTo(edge)) yield return 0;
        var below = Platforms.Where(q => q.Y > p.Y + 10 && q.Spans(x, -10)).MinBy(q => q.Y);
        if (below is null) yield break;
        foreach (var _ in Leap(x, below.Y)) yield return 0;
    }

    private IEnumerable<int> ClimbScript()
    {
        var t = ClimbTargets().ToList();
        if (t.Count == 0) yield break;
        var (p, side, x) = t[Random.Next(t.Count)];
        foreach (var _ in GoTo(x)) yield return 0;
        if (Math.Abs(X - x) > 4) yield break;
        foreach (var _ in Face(side)) yield return 0;
        Play("climb");
        _free = true;
        Platform = null;
        while (Y > p.Y + 30 * Scale * Grown)
        {
            var now = Platforms.FirstOrDefault(q => q.WindowId == p.WindowId);
            if (now is null || Math.Abs(now.Owner.Left - p.Owner.Left) > 2 || Math.Abs(now.Owner.Top - p.Owner.Top) > 2 || Math.Abs(now.Owner.Right - p.Owner.Right) > 2) { BeginFall(); yield break; }
            Y -= 58 * Scale * Grown * _dt;
            yield return 0;
        }
        foreach (var _ in Leap(side > 0 ? p.Left + Half + 6 : p.Right - Half - 6, p.Y)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .2);
        Stats.Climbs++;
    }

    // ---- play ------------------------------------------------------------------------------------------------------------------
    private IEnumerable<int> HuntScript()
    {
        foreach (var _ in Once("look")) yield return 0;
        if (Random.Next(3) == 0) Say("alert", 1.6);
        double t = Between(2, 5);
        for (; t > 0 && CursorDistance > 110 * Scale && CursorDistance < 600 * Math.Max(1, Scale) && Platform is not null; t -= _dt)
        {
            int dir = Math.Sign(_world.Desktop.CursorX - X);
            if (dir != 0 && dir != Facing) foreach (var _ in Face(dir)) yield return 0;
            Play("stalk", false);
            X = ClampToFloor(X + Facing * StalkSpeed * 1.6 * _dt);
            yield return 0;
        }
        foreach (var _ in Loop("wiggle", .7, 1.3)) yield return 0;
        int d = Math.Sign(_world.Desktop.CursorX - X);
        if (d != 0) foreach (var _ in Face(d)) yield return 0;
        foreach (var _ in Pounce(_world.Desktop.CursorX)) yield return 0;
        foreach (var _ in Loop(CursorDistance < 80 * Scale ? "play" : "idle", .8, 2)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .3);
    }

    private IEnumerable<int> Pounce(double x)
    {
        Play("pounce");
        Stats.Pounces++;
        double from = X, to = ClampToFloor(Math.Clamp(x, X - 120 * Scale, X + 120 * Scale));
        while (!AnimationDone)
        {
            double q = Math.Clamp((_animTime / Info.Duration - .2) / .6, 0, 1);
            X = from + (to - from) * q;
            yield return 0;
        }
    }

    private IEnumerable<int> ChaseScript()
    {
        for (double t = 0; t < 12; t += _dt)
        {
            var b = Reachable(PropKind.Ball);
            if (b is null || Platform is null) break;
            if (b.Y > Y + 90 * Scale)
            {
                if (Platform.IsFloor) break;
                foreach (var _ in JumpOff(Platform, b.X < X ? -1 : 1)) yield return 0;
                yield break;
            }
            double gap = b.X - X;
            if (Math.Abs(gap) > 45 * Scale * Grown)
            {
                int dir = Math.Sign(gap);
                if (dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                Play(Math.Abs(gap) > 140 * Scale ? "run" : "walk", false);
                double x = ClampToFloor(X + dir * (Math.Abs(gap) > 140 * Scale ? RunSpeed : WalkSpeed) * _dt);
                if (Math.Abs(x - X) < .01) break;
                X = x;
                yield return 0;
                continue;
            }
            foreach (var _ in Random.Next(2) == 0 ? Pounce(b.X) : Loop("play", .6, 1.2)) yield return 0;
            if (!b.Gone && !b.Held)
            {
                Stats.BallHits++;
                b.VX = (Random.Next(3) == 0 ? -Facing : Facing) * Between(160, 420) * Math.Max(.6, Scale);
                b.VY = -Between(120, 320) * Math.Max(.6, Scale);
                b.Resting = false;
            }
            Needs.Boredom = Math.Max(0, Needs.Boredom - .2);
        }
        foreach (var _ in Loop("idle", .4, .9)) yield return 0;
    }

    private IEnumerable<int> EatScript()
    {
        var t = Reachable(PropKind.Treat);
        if (t is null || Platform is null) yield break;
        Use(t);
        if (t.Y > Y + 90 * Scale)
        {
            if (!Platform.IsFloor) foreach (var _ in JumpOff(Platform, t.X < X ? -1 : 1)) yield return 0;
            else foreach (var _ in Loop("idle", 1, 2)) yield return 0;
            yield break;
        }
        // The mouth, not the middle of the body, goes to the treat.
        double reach = (_set.Animations["eat"].Anchors[0].Mouth[0] - _set.Width / 2) * Scale;
        int dir = t.X >= X ? 1 : -1;
        double x = t.X - dir * reach;
        if (ClampToFloor(x) != x) { dir = -dir; x = t.X - dir * reach; }
        foreach (var _ in GoTo(x, Needs.Hunger > .5 ? "run" : "walk")) yield return 0;
        foreach (var _ in Face(dir)) yield return 0;
        if (t.Gone || t.Held || Math.Abs(X - ClampToFloor(x)) > 8) yield break;
        Play("eat");
        for (int bite = 1; bite <= 3; bite++)
        {
            for (double w = .8; w > 0; w -= _dt)
            {
                if (t.Gone || t.Held) yield break;
                yield return 0;
            }
            t.Bites = bite;
        }
        t.Gone = true;
        UsingProp = null;
        Stats.Treats++;
        Needs.Hunger = Math.Max(0, Needs.Hunger - .6);
        Hearts(1);
        if (Random.Next(3) == 0) Say("heart");
        foreach (var _ in Seated("washface", 1.5, 3)) yield return 0;
    }

    // ---- coming and going ----------------------------------------------------------------------------------------------------
    private void StartNearCursor()
    {
        var d = _world.Desktop;
        var s = _world.ScreenAt(d.CursorX, d.CursorY) ?? _world.Nearest(d.CursorX, d.CursorY);
        var here = Platforms.Where(p => s.WorkArea.Contains((p.Left + p.Right) / 2, p.Y - 1) || p.Owner == s.WorkArea)
            .MinBy(p => Math.Abs(Math.Clamp(d.CursorX, p.Left, p.Right) - d.CursorX) + Math.Abs(p.Y - d.CursorY)) ?? Platforms[0];
        Platform = here;
        Y = here.Y;
        // Beside the cursor, not under it.
        X = ClampToFloor(d.CursorX + (d.CursorX > (here.Left + here.Right) / 2 ? -1 : 1) * 70 * Scale);
        Facing = d.CursorX >= X ? 1 : -1;
        _world.Add(PropKind.Poof, X, Y, .36, Profile.SizePercent);
        Run("enter", Once("wave"));
    }

    /// <summary>A trick asked for while away is done after arriving.</summary>
    private string? _pendingTrick;

    private void StartOwnVisit()
    {
        var floors = Platforms.Where(p => p.IsFloor).ToList();
        var f = floors[Random.Next(floors.Count)];
        Platform = f;
        Y = f.Y;
        var open = new[] { -1, 1 }.Where(side => PlatformBuilder.Neighbour(Platforms, f, side) is null && !_world.Desktop.Screens.Any(s => s.Bounds.Contains(side < 0 ? f.Left - 5 : f.Right + 5, f.Y - 5))).ToList();
        int way = Random.Next(5);
        if (way == 0 && open.Count > 0)
        {
            int side = open[Random.Next(open.Count)];
            X = side < 0 ? f.Left - 80 * Scale : f.Right + 80 * Scale;
            Run("enter", WalkInScript(side < 0 ? f.Left + 120 * Scale : f.Right - 120 * Scale));
        }
        else
        {
            X = f.Left + Half + (f.Width - 2 * Half) * (.08 + .84 * Random.NextDouble());
            Facing = Random.Next(2) * 2 - 1;
            if (way == 4) { FloatIn(X, _world.Nearest(X, Y).Bounds.Top - 20 * Scale); return; }
            if (way == 1) Run("enter", BoxScript());
            else if (way == 2 && _world.Nearest(X, Y).Bounds.Bottom > Y + 20) Run("enter", PeekScript());
            else
            {
                _world.Add(PropKind.Poof, X, Y, .36, Profile.SizePercent);
                Run("enter", Once("idle"));
            }
        }
    }

    private IEnumerable<int> WalkInScript(double x)
    {
        _free = true;
        Facing = Math.Sign(x - X);
        Play("walk");
        while (Math.Abs(x - X) > WalkSpeed * _dt)
        {
            X += Facing * WalkSpeed * _dt;
            yield return 0;
        }
        _free = false;
    }

    /// <summary>Looks over the taskbar, ducks, and jumps up from behind it.</summary>
    private IEnumerable<int> PeekScript()
    {
        double floor = Y;
        _free = true;
        ClipY = floor;
        foreach (var _ in Once("peek")) yield return 0;
        for (double t = 0; t < .5; t += _dt) yield return 0;
        Play("jump");
        double from = floor + 70 * Scale;
        for (double t = 0; t < 1; t += _dt / .7)
        {
            Y = from + (floor - from) * t - 4 * 70 * Scale * t * (1 - t);
            if (t > .6) { ClipY = null; Play("fall", false); }
            yield return 0;
        }
        ClipY = null;
        Y = floor;
        _free = false;
        foreach (var _ in Once("land")) yield return 0;
    }

    private IEnumerable<int> BoxScript()
    {
        _world.Add(PropKind.Poof, X, Y, .36, Profile.SizePercent);
        Furniture = Furniture.Box;
        ClipY = null;
        foreach (var _ in Once("peek")) yield return 0;
        for (double t = 0; t < 1; t += _dt) yield return 0;
        double x = X;
        Furniture = Furniture.None;
        var box = _world.Add(PropKind.Box, x, Y, 1.6, Profile.SizePercent);
        box.User = this;
        double to = ClampToFloor(X + Facing * 90 * Scale);
        if (Math.Abs(to - X) < 50 * Scale) { Facing = -Facing; to = ClampToFloor(X + Facing * 90 * Scale); }
        foreach (var _ in Leap(to, Y)) yield return 0;
        while (!box.Gone) yield return 0;
        _world.Add(PropKind.Poof, x, Y, .36, Profile.SizePercent);
    }

    private IEnumerable<int> LeaveScript()
    {
        if (Platform is { IsFloor: false } w && Random.Next(2) == 0) foreach (var _ in JumpOff(w, X < (w.Left + w.Right) / 2 ? -1 : 1)) yield return 0;
        if (Platform is { IsFloor: true } f)
        {
            int side = X < (f.Left + f.Right) / 2 ? -1 : 1;
            double edge = side < 0 ? f.Left : f.Right;
            bool open = !_world.Desktop.Screens.Any(s => s.Bounds.Contains(edge + side * 5, f.Y - 5));
            if (open && Math.Abs(edge - X) < 500 * Scale)
            {
                foreach (var _ in GoTo(edge, "run")) yield return 0;
                foreach (var _ in Face(side)) yield return 0;
                _free = true;
                Play("run");
                for (double t = 0; t < 1.2 && Math.Abs(X - edge) < 100 * Scale; t += _dt)
                {
                    X += side * RunSpeed * _dt;
                    yield return 0;
                }
                Gone();
                yield break;
            }
        }
        foreach (var _ in Once("wave")) yield return 0;
        _world.Add(PropKind.Poof, X, Y, .36, Profile.SizePercent);
        Gone();
    }
}
