using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.World;

/// <summary>Reactions to the user and the desktop, tricks, games, furniture, focus timer, and notes.</summary>
public sealed partial class Companion
{
    public static readonly IReadOnlyList<(string Name, string Text)> Tricks =
        [("sit", "Sit"), ("paw", "Give a paw"), ("rollover", "Roll over"), ("speak", "Speak"), ("spin", "Spin"), ("fetch", "Fetch")];

    private double _lastTyping = double.NegativeInfinity, _lastWatch = double.NegativeInfinity, _socialAfter = 60;
    private string? _pendingNote;

    private static bool IsCalm(string action) => action is "" or "idle" or "look" or "sit" or "groom" or "washface" or "walk" or "patrol" or "loaf"
        or "wave" or "wiggle" or "stretch" or "yawn" or "speak";

    private bool Calm => IsCalm(Action) && !Leaving && Furniture == Furniture.None;

    /// <summary>Checked on every tick while it stands on an edge.</summary>
    private void React()
    {
        if (Leaving || Platform is null) return;
        var s = _world.Settings;
        bool busy = Action is "trick" or "note" or "fetch" or "focus";
        if (_world.Laser && Action != "laser" && !busy && Action != "eat") { Run("laser", LaserScript()); return; }
        if (s.Reactions && _world.Desktop.IdleSeconds > 180 && (Calm || Action is "corner")) { Run("doze", SleepScript(() => _world.Desktop.IdleSeconds < 2)); return; }
        if (s.TypingReaction && Calm && _world.TypingRate > 1.5 && _world.Now - _lastTyping > 60) { Run("typing", TypingScript()); return; }
        if (s.Reactions && Calm && _world.MovingWindow is { } m && m.Id != Platform.WindowId && _world.Now - _lastWatch > 30) Run("watch", WatchScript(m.Id));
    }

    // ---- typing and windows -----------------------------------------------------------------------------------------
    private IEnumerable<int> TypingScript()
    {
        _lastTyping = _world.Now;
        double TargetX() => _world.Desktop.Caret is { } c ? (c.Left + c.Right) / 2 : _world.Desktop.CursorX;
        int dir = Math.Sign(TargetX() - X);
        if (dir != 0) foreach (var _ in Face(dir)) yield return 0;
        foreach (var _ in Once("sitdown")) yield return 0;
        if (Random.Next(5) < 2) Say("music", 2.4);
        double quiet = 0;
        for (double t = 0; t < 60 && quiet < 3; t += _dt)
        {
            double rate = _world.TypingRate;
            quiet = rate < .8 ? quiet + _dt : 0;
            Play(rate > 2.5 ? "tap" : "sit", false);
            yield return 0;
        }
        _lastTyping = _world.Now;
    }

    /// <summary>Follows a window that the user drags; may jump onto it when it stops.</summary>
    private IEnumerable<int> WatchScript(long window)
    {
        _lastWatch = _world.Now;
        Say("alert", 1.4);
        double still = 0;
        RectD? last = null;
        foreach (var _ in Once("sitdown")) yield return 0;
        Play("sit");
        for (double t = 0; t < 20 && still < 1.5; t += _dt)
        {
            var w = _world.Desktop.Windows.FirstOrDefault(q => q.Id == window);
            if (w is null) yield break;
            still = last == w.Rect ? still + _dt : 0;
            last = w.Rect;
            int dir = Math.Sign((w.Rect.Left + w.Rect.Right) / 2 - X);
            if (dir != 0 && dir != Facing)
            {
                foreach (var _ in Face(dir)) yield return 0;
                Play("sit");
            }
            yield return 0;
        }
        _lastWatch = _world.Now;
        var target = JumpTargets().FirstOrDefault(p => p.WindowId == window);
        if (target is null || Random.Next(5) >= 2) yield break;
        foreach (var _ in Loop("wiggle", .4, .8)) yield return 0;
        foreach (var _ in Leap(Math.Clamp(X, target.Left + Half, Math.Max(target.Left + Half, target.Right - Half)), target.Y)) yield return 0;
    }

    /// <summary>Ducks behind the top edge of the window it stands on, then looks over it and jumps back up.</summary>
    private IEnumerable<int> PeekEdgeScript()
    {
        if (Platform is not { IsFloor: false } p) yield break;
        foreach (var _ in GoTo(Between(p.Left + Half, p.Right - Half))) yield return 0;
        if (Platform is not { IsFloor: false } q || q.WindowId != p.WindowId) yield break;
        var owner = q.Owner;
        double top = q.Y, depth = 75 * Scale * Grown;
        bool Moved() => !Platforms.Any(r => r.WindowId == q.WindowId && Math.Abs(r.Owner.Left - owner.Left) < 2 && Math.Abs(r.Owner.Top - owner.Top) < 2);
        _free = true;
        ClipY = top;
        Platform = null;
        Play("idle");
        for (double t = 0; t < 1; t += _dt / .4)
        {
            if (Moved()) { BeginFall(); yield break; }
            Y = top + depth * t;
            yield return 0;
        }
        for (double t = Between(1, 3); t > 0; t -= _dt)
        {
            if (Moved()) { BeginFall(); yield break; }
            yield return 0;
        }
        Y = top;
        foreach (var _ in Once("peek"))
        {
            if (Moved()) { BeginFall(); yield break; }
            yield return 0;
        }
        if (Random.Next(2) == 0) Say("question", 1.6);
        for (double t = .8; t > 0; t -= _dt) yield return 0;
        Play("jump");
        double from = top + 70 * Scale * Grown;
        for (double t = 0; t < 1; t += _dt / .7)
        {
            if (Moved()) { BeginFall(); yield break; }
            Y = from + (top - from) * t - 4 * 70 * Scale * Grown * t * (1 - t);
            if (t > .6) { ClipY = null; Play("fall", false); }
            yield return 0;
        }
        ClipY = null;
        Y = top;
        _free = false;
        Platform = Support(null);
        if (Platform is null) { BeginFall(); yield break; }
        foreach (var _ in Once("land")) yield return 0;
    }

    // ---- furniture -------------------------------------------------------------------------------------------------
    private IEnumerable<int> ScratchScript()
    {
        if (Reachable(PropKind.Post) is not { } post) yield break;
        Use(post);
        int side = X < post.X ? 1 : -1;
        double x = post.X - side * (10 * post.Percent / 100.0 + 28 * Grown * Scale);
        if (ClampToFloor(x) != x) { side = -side; x = post.X - side * (10 * post.Percent / 100.0 + 28 * Grown * Scale); }
        foreach (var _ in GoTo(x)) yield return 0;
        if (Math.Abs(X - x) > 4 || post.Gone || post.Held || Math.Abs(post.Y - Y) > 3) yield break;
        foreach (var _ in Face(side)) yield return 0;
        Play("scratch");
        for (double t = Between(3, 7); t > 0; t -= _dt)
        {
            if (post.Gone || post.Held) yield break;
            yield return 0;
        }
        UsingProp = null;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .3);
        foreach (var _ in Loop("idle", .5, 1.2)) yield return 0;
    }

    /// <summary>Hops into the box, looks over the rim, then sits, loafs, or sleeps inside.</summary>
    private IEnumerable<int> CartonScript()
    {
        if (Reachable(PropKind.Carton) is not { } box) yield break;
        Use(box);
        int side = X < box.X ? 1 : -1;
        double x = ClampToFloor(box.X - side * 80 * Scale);
        foreach (var _ in GoTo(x)) yield return 0;
        if (box.Gone || box.Held || Math.Abs(box.Y - Y) > 3) yield break;
        foreach (var _ in Leap(box.X, box.Y)) yield return 0;
        if (box.Gone || box.Held || Math.Abs(X - box.X) > 4 || Platform is null) yield break;
        box.Hidden = true;
        Furniture = Furniture.Box;
        foreach (var _ in Once("peek")) yield return 0;
        Furniture = Furniture.Carton;
        string how = new[] { "sit", "loaf", "sleep" }[Random.Next(3)];
        if (how == "sleep") Stats.Naps++;
        foreach (var _ in Loop(how, how == "sleep" ? 30 : 6, how == "sleep" ? 90 : 18)) yield return 0;
        Needs.Boredom = Math.Max(0, Needs.Boredom - .2);
        if (how != "sit") Needs.Rest = Math.Max(0, Needs.Rest - .15);
        Furniture = Furniture.None;
        box.Hidden = false;
        UsingProp = null;
        double to = ClampToFloor(X + Facing * 90 * Scale);
        if (Math.Abs(to - X) < 50 * Scale) to = ClampToFloor(X - Facing * 90 * Scale);
        foreach (var _ in Leap(to, Y)) yield return 0;
    }

    // ---- ball --------------------------------------------------------------------------------------------------------
    /// <summary>Runs after a thrown ball, brings it back to the cursor, and waits for the next throw.</summary>
    private IEnumerable<int> FetchScript()
    {
        if (Reachable(PropKind.Ball) is not { } b) yield break;
        Use(b);
        for (double t = 0; t < 15 && Carrying is null; t += _dt)
        {
            if (b.Gone || b.Held || Platform is null) yield break;
            if (b.Y > Y + 90 * Scale)
            {
                if (Platform.IsFloor) yield break;
                foreach (var _ in JumpOff(Platform, b.X < X ? -1 : 1)) yield return 0;
                yield return 0;
                continue;
            }
            double gap = b.X - X;
            bool slow = b.Resting && Math.Abs(b.VX) < 140;
            if (Math.Abs(gap) < 34 * Scale * Grown && slow && Math.Abs(b.Y - Y) < 30 * Scale)
            {
                Carrying = b;
                b.User = this;
                b.Lifetime = b.Age + 180;
                break;
            }
            int dir = Math.Sign(gap);
            if (dir != 0 && dir != Facing) foreach (var _ in Face(dir)) yield return 0;
            Play(Math.Abs(gap) > 120 * Scale ? "run" : "walk", false);
            double x = ClampToFloor(X + dir * (Math.Abs(gap) > 120 * Scale ? RunSpeed : WalkSpeed) * _dt);
            if (Math.Abs(x - X) < .01 && !slow) Play("idle", false);
            X = x;
            yield return 0;
        }
        if (Carrying is null) yield break;
        double cx = _world.Desktop.CursorX, target = ClampToFloor(cx - Math.Sign(cx - X) * 60 * Scale);
        foreach (var _ in GoTo(target, "run")) yield return 0;
        int face = Math.Sign(_world.Desktop.CursorX - X);
        if (face != 0) foreach (var _ in Face(face)) yield return 0;
        if (Carrying is { } ball)
        {
            DropCarried();
            ball.VX = Facing * 40 * Scale;
            ball.Thrown = double.NegativeInfinity;
            Stats.Fetches++;
        }
        Needs.Boredom = Math.Max(0, Needs.Boredom - .2);
        foreach (var _ in Once("sitdown")) yield return 0;
        Say(IsDog ? "ball" : "yarn", 2.5);
        foreach (var _ in Loop("sit", 2, 4)) yield return 0;
    }

    // ---- tricks --------------------------------------------------------------------------------------------------------
    /// <summary>Asks for a trick. A companion that is away comes first. Cats sometimes decline.</summary>
    public void Trick(string name)
    {
        if (!Present) { _pendingTrick = name; _world.Spawn(Profile.Id); return; }
        if (Held || Falling || _free || Leaving || Platform is null) { _pendingTrick = name; return; }
        var t = Profile.Temperament;
        double decline = IsDog ? .04 : Math.Clamp(.12 + .3 * t.Mischief - .2 * t.Affection - (Needs.Hunger < .2 ? .1 : 0), 0, .45);
        Run("trick", Random.NextDouble() < decline ? DeclineScript() : TrickScript(name));
    }

    private IEnumerable<int> DeclineScript()
    {
        Say("question", 2);
        foreach (var _ in Once("look")) yield return 0;
        foreach (var _ in Seated("groom", 1.5, 3)) yield return 0;
    }

    private IEnumerable<int> TrickScript(string name)
    {
        int dir = Math.Sign(_world.Desktop.CursorX - X);
        if (dir != 0 && name != "fetch") foreach (var _ in Face(dir)) yield return 0;
        IEnumerable<int> how = name switch
        {
            "sit" => Seated("sit", 2, 3),
            "paw" => Seated("wave", 1.5, 2.5),
            "rollover" => Once("rollover"),
            "speak" => Seated("speak", 0, 0),
            "spin" => Spin(),
            "fetch" => Fetch(),
            _ => Loop("idle", 1, 1),
        };
        foreach (var _ in how) yield return 0;
        Stats.Tricks++;
        Needs.Affection = Math.Max(0, Needs.Affection - .1);
        Hearts(1);
    }

    private IEnumerable<int> Spin()
    {
        for (int i = 0; i < 2; i++) foreach (var _ in Face(-Facing)) yield return 0;
    }

    private IEnumerable<int> Fetch()
    {
        if (_world.Find(PropKind.Ball) is not { } b || b.InUseBy(this)) b = _world.AddBall();
        else b.Thrown = _world.Now;
        for (double t = 0; t < .5; t += _dt) yield return 0;
        foreach (var _ in FetchScript()) yield return 0;
    }

    // ---- laser ---------------------------------------------------------------------------------------------------------
    private IEnumerable<int> LaserScript()
    {
        double pause = 0;
        while (_world.Laser && Platform is not null)
        {
            var (lx, ly) = _world.LaserPoint;
            var surface = Platforms.Where(q => q.Spans(lx) && q.Y >= ly - 20 * Scale).MinBy(q => q.Y);
            bool sameGround = surface is not null && (surface.WindowId == Platform.WindowId || surface.IsFloor && Platform.IsFloor && Math.Abs(surface.Y - Y) < 2);
            if (surface is not null && !sameGround)
            {
                if (surface.Y < Y - 20 && JumpTargets().Contains(surface))
                {
                    foreach (var _ in Loop("wiggle", .3, .5)) yield return 0;
                    foreach (var _ in Leap(Math.Clamp(lx, surface.Left + Half, Math.Max(surface.Left + Half, surface.Right - Half)), surface.Y)) yield return 0;
                    yield return 0; // at least one tick per round, also when the jump was not possible
                    continue;
                }
                if (surface.Y > Y + 20 && !Platform.IsFloor)
                {
                    foreach (var _ in JumpOff(Platform, lx < X ? -1 : 1)) yield return 0;
                    yield return 0;
                    continue;
                }
            }
            double gap = ClampToFloor(lx) - X;
            bool low = ly > Y - 150 * Scale * Grown && ly < Y + 30 * Scale;
            int dir = Math.Sign(lx - X);
            if (Math.Abs(gap) > 70 * Scale)
            {
                if (dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                bool far = Math.Abs(gap) > 200 * Scale;
                Play(far ? "run" : "stalk", false);
                X = ClampToFloor(X + dir * (far ? RunSpeed : StalkSpeed * 2.2) * _dt);
                yield return 0;
            }
            else if (low && (pause -= _dt) <= 0)
            {
                if (dir != 0 && dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                foreach (var _ in Loop("wiggle", .3, .7)) yield return 0;
                foreach (var _ in Pounce(_world.LaserPoint.X)) yield return 0;
                var (px, py) = _world.LaserPoint;
                if (Math.Abs(px - X) < 50 * Scale && py > Y - 150 * Scale * Grown && py < Y + 30 * Scale)
                {
                    _world.Caught(this);
                    foreach (var _ in Loop("play", .4, .8)) yield return 0;
                }
                Needs.Boredom = Math.Max(0, Needs.Boredom - .05);
                pause = Between(.3, 1);
            }
            else
            {
                if (dir != 0 && dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                Play(low ? "stalk" : "sit", false); // looks up at a dot that it cannot reach
                yield return 0;
            }
        }
        foreach (var _ in Loop("idle", .4, .8)) yield return 0;
    }

    // ---- focus and notes -------------------------------------------------------------------------------------------------
    internal void FocusChanged()
    {
        if (!Present || Held || Falling || _free || Leaving) return;
        var phase = _world.Focus.Phase;
        if (phase == FocusPhase.Work && Action != "focus") { Say("clock", 2.5); Run("focus", FocusScript()); }
        else if (phase == FocusPhase.Break && Action != "focus") Run("break", BreakScript());
    }

    /// <summary>Sleeps while the user works; wakes up for the break.</summary>
    private IEnumerable<int> FocusScript()
    {
        foreach (var _ in SleepScript(() => _world.Focus.Phase != FocusPhase.Work)) yield return 0;
        if (_world.Focus.Phase == FocusPhase.Break) foreach (var _ in BreakScript()) yield return 0;
    }

    private IEnumerable<int> BreakScript()
    {
        Say("cup", 5);
        foreach (var _ in Once("stretch")) yield return 0;
        foreach (var _ in GoTo(_world.Desktop.CursorX - Math.Sign(_world.Desktop.CursorX - X) * 70 * Scale)) yield return 0;
        int dir = Math.Sign(_world.Desktop.CursorX - X);
        if (dir != 0) foreach (var _ in Face(dir)) yield return 0;
        foreach (var _ in Seated("wave", 1.5, 2.5)) yield return 0;
    }

    /// <summary>Brings a reminder: carries an envelope to the cursor, then shows the text above its head until clicked.</summary>
    internal void BringNote(string text)
    {
        if (Held || Falling || _free || Leaving || Platform is null) { _pendingNote = text; return; }
        Run("note", NoteScript(text));
    }

    private IEnumerable<int> NoteScript(string text)
    {
        Stats.Notes++;
        var note = _world.AddNote(this, text);
        note.User = this;
        Carrying = note;
        Scheduler.Extend(120);
        double cx = _world.Desktop.CursorX;
        foreach (var _ in GoTo(cx - Math.Sign(cx - X) * 70 * Scale, Math.Abs(cx - X) > 400 * Scale ? "run" : "walk")) yield return 0;
        int dir = Math.Sign(_world.Desktop.CursorX - X);
        if (dir != 0) foreach (var _ in Face(dir)) yield return 0;
        Carrying = null;
        note.User = null;
        foreach (var _ in Seated("speak", 0, 0)) yield return 0;
        foreach (var _ in Loop("sit", 3, 6)) yield return 0;
    }

    internal void NoteRead()
    {
        Hearts(2);
        Needs.Affection = Math.Max(0, Needs.Affection - .1);
    }

    private bool TakePending()
    {
        if (_pendingNote is { } n) { _pendingNote = null; Run("note", NoteScript(n)); return true; }
        return false;
    }

    /// <summary>Starts one of the brain's actions now, for scripted scenes (tools/Showcase).</summary>
    internal void Do(string action) => Run(action, ScriptFor(action));

    /// <summary>Puts the companion on the edge at a point, for scripted scenes.</summary>
    internal void Place(double x, double y, int facing)
    {
        ResetBody();
        (X, Y, Facing) = (x, y, facing);
        Platform = Support(null);
        Play("idle");
    }

    // ---- friends ---------------------------------------------------------------------------------------------------------
    internal bool Sociable => Present && Calm && !Held && !Falling && !_free && Platform is not null && _world.Now > _socialAfter &&
        _world.Focus.Phase == FocusPhase.Off && !_world.Laser;

    /// <summary>Both stand on the same window edge, or on floors that join.</summary>
    internal bool SameGround(Companion o) => Platform is { } a && o.Platform is { } b && Math.Abs(a.Y - b.Y) < 2 &&
        (a.WindowId == b.WindowId && !a.IsFloor || a.IsFloor && b.IsFloor && Math.Abs(ClampToFloor(o.X) - o.X) < 1);

    /// <summary>Starts a game with another companion, or lies down beside it when it sleeps.</summary>
    internal void Meet(Companion o, bool? tag = null)
    {
        _socialAfter = o._socialAfter = _world.Now + 90 + Random.NextDouble() * 60;
        var t = Profile.Temperament;
        if (tag is null ? Random.NextDouble() < .35 + .4 * t.Affection - .3 * t.Energy : !tag.Value)
        {
            Run("greet", GreetScript(o, true));
            o.Run("greet", o.GreetScript(this, false));
        }
        else
        {
            var game = new Tag(this, _world.Now + Between(8, 14));
            Run("tag", TagScript(o, game));
            o.Run("tag", o.TagScript(this, game));
        }
    }

    /// <summary>Lies down beside a sleeping friend on the same edge.</summary>
    internal void NapWith(Companion o)
    {
        _socialAfter = _world.Now + 120;
        Run("nap", NapScript(o));
    }

    internal bool Sleeping => Present && Action is "sleep" or "doze" && Furniture == Furniture.None && Animation.StartsWith("sleep");

    private IEnumerable<int> GreetScript(Companion o, bool lead)
    {
        if (lead)
        {
            int side = X < o.X ? -1 : 1;
            foreach (var _ in GoTo(o.X + side * 58 * Scale * Grown))
            {
                if (o.Action != "greet") yield break;
                yield return 0;
            }
        }
        else
            for (double t = 0; t < 8 && Math.Abs(o.X - X) > 70 * Scale * Grown + 10; t += _dt)
            {
                if (o.Action != "greet") yield break;
                Play("idle", false);
                yield return 0;
            }
        int dir = Math.Sign(o.X - X);
        if (dir != 0) foreach (var _ in Face(dir)) yield return 0;
        Play("petted");
        Hearts(1);
        if (lead) Say("heart", 2.2);
        for (double t = 2.2; t > 0; t -= _dt) yield return 0;
        Needs.Affection = Math.Max(0, Needs.Affection - .15);
        Stats.Games++;
    }

    private sealed class Tag(Companion chaser, double end)
    {
        public Companion Chaser = chaser;
        public double End = end, Tagged;
    }

    private IEnumerable<int> TagScript(Companion o, Tag game)
    {
        if (game.Chaser != this) Say("alert", 1.2);
        while (_world.Now < game.End && o.Action == "tag" && o.Present && Platform is not null)
        {
            if (game.Chaser == this)
            {
                double gap = o.X - X;
                if (Math.Abs(gap) < 48 * Scale * Grown)
                {
                    foreach (var _ in Pounce(o.X)) yield return 0;
                    game.Chaser = o;
                    game.Tagged = _world.Now;
                    continue;
                }
                int dir = Math.Sign(gap);
                if (dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                Play("run", false);
                X = ClampToFloor(X + dir * RunSpeed * .85 * _dt);
            }
            else if (_world.Now - game.Tagged < .7) Play("wiggle", false);
            else
            {
                int dir = X >= o.X ? 1 : -1;
                double x = ClampToFloor(X + dir * RunSpeed * .8 * _dt);
                if (Math.Abs(x - X) < .01) { dir = -dir; x = ClampToFloor(X + dir * RunSpeed * .8 * _dt); } // cornered: runs past
                if (dir != Facing) foreach (var _ in Face(dir)) yield return 0;
                Play("run", false);
                X = x;
            }
            yield return 0;
        }
        Needs.Boredom = Math.Max(0, Needs.Boredom - .3);
        Stats.Games++;
        foreach (var _ in Seated("sit", 1, 2.5)) yield return 0;
    }

    private IEnumerable<int> NapScript(Companion o)
    {
        int side = X < o.X ? -1 : 1;
        foreach (var _ in GoTo(o.X + side * 74 * Scale * Grown))
        {
            if (!o.Sleeping) yield break;
            yield return 0;
        }
        if (Math.Abs(o.X - X) > 120 * Scale) yield break;
        foreach (var _ in Face(-side)) yield return 0;
        Hearts(1);
        Stats.Naps++;
        foreach (var _ in Once("sitdown")) yield return 0;
        foreach (var _ in Once("liedown")) yield return 0;
        Play("sleep");
        double next = 3;
        for (double t = Between(40, 150); t > 0 && o.Sleeping; t -= _dt)
        {
            Needs.Rest = Math.Max(0, Needs.Rest - _dt / 150);
            if ((next -= _dt) <= 0)
            {
                next = Between(6, 12);
                _world.Add(PropKind.Sleep, X + Facing * 48 * Scale * Grown, Y - 46 * Scale * Grown, 2.2, Profile.SizePercent, this);
            }
            yield return 0;
        }
        foreach (var _ in Once("wake")) yield return 0;
    }
}
