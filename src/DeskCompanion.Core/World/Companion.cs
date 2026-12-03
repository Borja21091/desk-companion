using DeskCompanion.Core.Behaviour;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.World;

/// <summary>The cat or dog: body, animation, senses, and the running script. Scripts are in Companion.Scripts.cs.</summary>
public sealed partial class Companion
{
    private readonly PetWorld _world;
    private readonly Brain _brain;
    private SpriteSet _set;
    private Compositor? _compositor;
    private (CompanionProfile, string?) _drawn;
    private IEnumerator<int>? _script;
    private double _animTime;
    private double _dt;

    /// <summary>Sprite id; companions have ids below <see cref="PetWorld.FirstPropId"/>.</summary>
    public int Id { get; }
    public CompanionProfile Profile { get; set; }
    public Needs Needs { get; set; } = new();
    public Stats Stats { get; set; } = new();
    public VisitScheduler Scheduler { get; }
    /// <summary>The user called it, so quiet hours and fullscreen browsers do not send it away.</summary>
    public bool Asked { get; private set; }
    public bool Present { get; private set; }
    public bool Leaving { get; private set; }
    /// <summary>The middle of the feet.</summary>
    public double X { get; private set; }
    public double Y { get; private set; }
    public double VY { get; private set; }
    public int Facing { get; private set; } = 1;
    public string Animation { get; private set; } = "idle";
    public Furniture Furniture { get; private set; }
    /// <summary>Nothing is drawn below this height (used to come from behind the taskbar).</summary>
    public double? ClipY { get; private set; }
    public string Action { get; private set; } = "";
    public bool Held { get; private set; }
    public Platform? Platform { get; private set; }

    /// <summary>The script moves the body itself; support and gravity do not apply.</summary>
    private bool _free;

    public Companion(PetWorld world, CompanionProfile profile, int id, bool soon)
    {
        _world = world;
        Profile = profile;
        Id = id;
        _set = SpriteSet.For(profile);
        _brain = new Brain(world.Random);
        Scheduler = new VisitScheduler(world.Random, world.Settings, soon);
    }

    private Random Random => _world.Random;
    public double Scale => Profile.SizePercent / 100.0;
    internal double Grown => _set.IsYoung ? .68 : 1;
    public bool IsDog => _set.IsDog;
    private IReadOnlyList<Platform> Platforms => _world.PlatformsFor(Scale);

    /// <summary>Colours the frames; with the seasonal head choice it wears the hat of the season.</summary>
    public Compositor Compositor
    {
        get
        {
            string? hat = Profile.AddOns.Contains(CompanionProfile.Seasonal) ? Season.HatFor(_world.Desktop.LocalTime) ?? "" : null;
            if (_compositor is null || !ReferenceEquals(_drawn.Item1, Profile) || _drawn.Item2 != hat)
            {
                _compositor = new Compositor(Profile.InSeason(_world.Desktop.LocalTime)) { CacheLimit = 3_000_000 };
                _drawn = (Profile, hat);
                _carried = default;
            }
            return _compositor;
        }
    }

    /// <summary>The prop that it carries in its mouth.</summary>
    public Prop? Carrying { get; private set; }
    /// <summary>The treat, toy, or furniture that the running script uses.</summary>
    public Prop? UsingProp { get; private set; }
    public bool HasNote => _world.Props.Any(p => p.Kind == PropKind.Note && p.Owner == this && !p.Gone);

    /// <summary>Seat height on furniture in native pixels.</summary>
    private double Seat => Furniture switch { Furniture.Bed => PropSprites.Instance.Seat(_set.IsYoung), Furniture.Box => 41, Furniture.Carton => 16, _ => 0 };

    private (double X, double Y) FramePoint(int[] p)
    {
        double fx = Facing < 0 ? _set.Width - 1 - p[0] : p[0];
        return (X + (fx - _set.Width / 2.0) * Scale, Y + (p[1] - _set.GroundRow - Seat) * Scale);
    }

    private Anchor CurrentAnchor => Info.Anchors[Math.Min(Frame, Info.Anchors.Length - 1)];
    /// <summary>The middle of the head on the desktop.</summary>
    public (double X, double Y) HeadPoint => FramePoint(CurrentAnchor.Head);
    public (double X, double Y) MouthPoint => FramePoint(CurrentAnchor.Mouth);

    private (PixelImage, PixelImage, PixelImage) _carried;

    /// <summary>The frame with the carried thing drawn in the mouth.</summary>
    internal PixelImage WithCarried(PixelImage frame, PixelImage thing)
    {
        if (ReferenceEquals(_carried.Item1, frame) && ReferenceEquals(_carried.Item2, thing)) return _carried.Item3;
        var r = new PixelImage(frame.Width, frame.Height, (uint[])frame.Pixels.Clone());
        var a = CurrentAnchor.Mouth;
        double fx = Facing < 0 ? _set.Width - 1 - a[0] : a[0];
        r.Draw(thing, (int)Math.Round(fx * Scale - thing.Width / 2.0), (int)Math.Round((a[1] + 3) * Scale - thing.Height * .62));
        _carried = (frame, thing, r);
        return r;
    }
    private AnimationInfo Info => _set.Animations[Animation];
    public bool Moving => Held || Falling || _free || Leaving || Animation is "walk" or "run" or "stalk" or "turn" or "pounce" or "jump" or "fall" or "climb" || _fast;
    private bool _fast;
    public bool Falling { get; private set; }

    public int Frame
    {
        get
        {
            int f = (int)(_animTime * 1000 / Info.Ms);
            return Info.Loop ? f % Info.Frames : Math.Min(f, Info.Frames - 1);
        }
    }

    private bool AnimationDone => _animTime >= Info.Duration;

    /// <summary>The space that the body roughly covers.</summary>
    public RectD Body => new(X - 45 * Scale * Grown, Y - 80 * Scale * Grown, X + 45 * Scale * Grown, Y);

    public void Become(CompanionProfile p)
    {
        Profile = p;
        _set = SpriteSet.For(p);
        if (!Present) return;
        _world.Add(PropKind.Poof, X, Y, .36, Profile.SizePercent);
        ResetBody();
        Play("idle");
    }

    private void Play(string animation, bool restart = true)
    {
        if (!restart && Animation == animation) return;
        Animation = animation;
        _animTime = 0;
        _fast = Info.Ms <= 90;
    }

    private void ResetBody()
    {
        _script = null;
        Action = "";
        _free = false;
        Falling = false;
        ClipY = null;
        VY = 0;
        LeaveFurniture();
        DropCarried();
        CloseChute();
    }

    /// <summary>Gets out of a bed or box, stops using a prop, and stops the script that used it.</summary>
    internal void LeaveFurniture()
    {
        if (UsingProp is { IsFurniture: true } f) f.Hidden = false;
        if ((Furniture != Furniture.None || UsingProp is not null) && _script is not null && Action is "sleep" or "box" or "carton" or "scratch" or "doze" or "focus" or "eat")
        { _script = null; Action = ""; }
        Furniture = Furniture.None;
        UsingProp = null;
        foreach (var z in _world.Props.Where(p => p.Kind == PropKind.Sleep && p.Owner == this)) z.Gone = true;
    }

    private void Use(Prop p)
    {
        UsingProp = p;
        p.User = this;
    }

    /// <summary>Lets go of what is in the mouth; it falls from there.</summary>
    private void DropCarried()
    {
        if (Carrying is not { } p) return;
        Carrying = null;
        (p.X, p.Y) = MouthPoint;
        p.Y += 8 * Scale;
        p.Hidden = false;
        p.Resting = false;
        p.VX = p.VY = 0;
        if (p.User == this) p.User = null;
        if (UsingProp == p) UsingProp = null;
    }

    private void Run(string name, IEnumerable<int> script)
    {
        ResetBody();
        Action = name;
        _script = script.GetEnumerator();
    }

    // ---- life --------------------------------------------------------------------------------------------------------
    internal void Enter(bool asked)
    {
        Present = true;
        Leaving = false;
        Held = false;
        Asked = asked;
        Scheduler.Begin(_world.Settings, asked);
        Stats.Visits++;
        if (asked) StartNearCursor();
        else StartOwnVisit();
    }

    public void Leave()
    {
        if (Leaving || Held || !Present) return;
        Leaving = true;
        if (Falling) return; // leaves after landing
        Run("leave", LeaveScript());
    }

    public void CancelLeave()
    {
        if (!Leaving) return;
        Leaving = false;
        ResetBody();
        if (Support(null) is { } p) { Platform = p; Y = p.Y; }
    }

    internal void Remove()
    {
        ResetBody();
        Present = Leaving = Held = false;
    }

    private void Gone()
    {
        Remove();
        _world.Left(this);
    }

    public void Tick(double dt)
    {
        _dt = dt;
        _animTime += dt;
        if (Held)
        {
            Play("held", false);
            return;
        }
        Count(dt);
        TickPetting(dt);
        if (!_free && !Falling) Sense();
        if (Falling) { Fall(dt); return; }
        if (_script is not null)
        {
            double x = X;
            if (!_script.MoveNext()) { _script = null; Action = ""; }
            if (!Present) return;
            if (!_free) Stats.Walked += Math.Abs(X - x);
        }
        if (_script is null && Present && !Falling)
        {
            if (Leaving) Run("leave", LeaveScript());
            else Decide();
        }
        if (!_free) KeepOnDesktop();
        else if (Present && FarOutside) // a monitor went away during a move
        {
            if (Leaving) Gone();
            else { BeginFall(); KeepOnDesktop(); }
        }
    }

    private bool FarOutside => !_world.Desktop.Screens.Any(s =>
        X > s.Bounds.Left - 115 * Scale && X < s.Bounds.Right + 115 * Scale && Y > s.Bounds.Top - 700 && Y < s.Bounds.Bottom + 80 * Scale);

    private void Count(double dt)
    {
        Stats.SeenOn(_world.Desktop.LocalTime);
        Stats.PresentSeconds += dt;
        if (Animation.StartsWith("sleep") || Animation == "corner_sleep") Stats.SleepSeconds += dt;
        if ((_nextMood -= dt) <= 0) Mood();
    }

    private double _nextMood = 30, _lastBubble = double.NegativeInfinity;

    /// <summary>Now and then shows its strongest need. Rarely, so that it does not nag.</summary>
    private void Mood()
    {
        _nextMood = 25 + Random.NextDouble() * 20;
        if (_world.Now - _lastBubble < 240 || Random.NextDouble() > .35 || Action is "sleep" or "doze" or "focus" or "corner") return;
        var (need, picture) = new[] { (Needs.Hunger, IsDog ? "bone" : "treat"), (Needs.Boredom, IsDog ? "ball" : "yarn"), (Needs.Affection, "heart"), (Needs.Rest, "sleep") }.MaxBy(n => n.Item1);
        if (need > .75) Say(picture);
    }

    internal void Say(string picture, double seconds = 3.2)
    {
        _lastBubble = _world.Now;
        _world.Bubble(this, picture, seconds);
    }

    private Platform? Support(Platform? current)
    {
        var all = Platforms;
        if (current is not null)
        {
            var same = all.Where(p => p.WindowId == current.WindowId && (!p.IsFloor || Math.Abs(p.Y - current.Y) < 200) && p.Spans(X, 3)).MinBy(p => Math.Abs(p.Y - Y));
            if (same is not null) return same;
        }
        return all.FirstOrDefault(p => Math.Abs(p.Y - Y) < 2 && p.Spans(X, 3));
    }

    /// <summary>Follows slow moves of the supporting window; falls when it moves fast, closes, or is covered.</summary>
    private void Sense()
    {
        if (Platform is null) { Platform = Support(null); if (Platform is null) BeginFall(); return; }
        var old = Platform;
        if (!old.IsFloor)
        {
            var w = Platforms.FirstOrDefault(p => p.WindowId == old.WindowId);
            if (w is null) { BeginFall(); return; }
            double dx = w.Owner.Left - old.Owner.Left, dy = w.Owner.Top - old.Owner.Top;
            bool resized = Math.Abs(w.Owner.Width - old.Owner.Width) > 1;
            if (Math.Abs(dx) > 90 * Math.Max(1, Scale) || Math.Abs(dy) > 60 * Math.Max(1, Scale)) { BeginFall(); return; }
            if (!resized) X += dx;
            Y += dy;
        }
        var now = Support(old);
        if (now is null) { BeginFall(); return; }
        if (now.IsFloor && Math.Abs(now.Y - Y) > 200) { BeginFall(); return; }
        Platform = now;
        Y = now.Y;

        if (_world.Desktop.Caret is { } caret && caret.Intersects(Body) && Action != "avoid" && !Leaving && Furniture == Furniture.None)
            Run("avoid", AvoidScript(caret));
        else React();
    }

    private void BeginFall()
    {
        ResetBody();
        Platform = null;
        Falling = true;
        _fallTop = Y;
        Play("fall");
    }

    private double _fallTop;

    // ---- parachute ---------------------------------------------------------------------------------------------------
    /// <summary>Falls the rest of the way slowly, below a canopy in the add-on colours.</summary>
    public bool Parachuting => _chute is { Gone: false };
    private Prop? _chute;
    private double _chutePhase;

    /// <summary>A fall longer than this opens the parachute (in desktop pixels at size 1x).</summary>
    public const double ChuteHeight = 280;
    private const double ChuteSpeed = 95;

    private void OpenChute()
    {
        if (Parachuting) return;
        _chutePhase = Random.NextDouble() * 6.3;
        _chute = _world.Add(PropKind.Chute, X, Y, percent: (int)Math.Round(Profile.SizePercent * Grown), owner: this);
        PlaceChute();
        Play("chute");
    }

    private void CloseChute()
    {
        if (_chute is not { } c) return;
        _chute = null;
        if (c.Gone) return;
        c.Gone = true;
        _world.Add(PropKind.Poof, c.X, c.Y - 20 * Scale * Grown, .36, Profile.SizePercent);
    }

    /// <summary>The canopy's lines end at the paws.</summary>
    internal void PlaceChute()
    {
        if (_chute is not { } c) return;
        double ground = _set.GroundRow - 1, grip = ground + (PropSprites.Instance.ChuteGripY - ground) * Grown;
        (c.X, c.Y) = (X, Y + (grip + 1 - _set.GroundRow) * Scale);
    }

    /// <summary>How far it would fall from here; the bottom of the screen when nothing is below.</summary>
    private double Drop()
    {
        var below = PetWorld.Landing(Platforms, X, Y, double.MaxValue);
        return (below?.Y ?? _world.Nearest(X, Y).WorkArea.Bottom) - Y;
    }

    /// <summary>Starts a visit from above the top of the screen.</summary>
    internal void FloatIn(double x, double top)
    {
        (X, Y) = (x, top);
        Platform = null;
        Falling = true;
        VY = ChuteSpeed * Scale;
        OpenChute();
    }

    private void Fall(double dt)
    {
        double before = Y;
        // After a short free fall, when the whole drop is long and enough of it is left to glide.
        if (!Parachuting && VY > 300 && Drop() is var left && left > 100 * Scale && Y + left - _fallTop > ChuteHeight * Scale) OpenChute();
        if (Parachuting)
        {
            VY += (ChuteSpeed * Scale - VY) * Math.Min(1, dt * 3);
            _chutePhase += dt;
            var area = _world.Nearest(X, Y).WorkArea;
            X = Math.Clamp(X + Math.Sin(_chutePhase * 1.3) * 28 * Scale * dt, area.Left + Half, area.Right - Half);
            Play("chute", false);
        }
        else VY = Math.Min(2200, VY + 1500 * dt);
        Y += VY * dt;
        var hit = PetWorld.Landing(Platforms, X, before, Math.Max(Y, before));
        PlaceChute();
        if (hit is null)
        {
            KeepOnDesktop();
            return;
        }
        Y = hit.Y;
        Platform = hit;
        bool hard = VY > 250;
        Falling = false;
        VY = 0;
        CloseChute();
        if (Leaving) Run("leave", LeaveScript());
        else if (hard) Run("land", Once("land"));
        else Play("idle");
    }

    private void KeepOnDesktop()
    {
        var screens = _world.Desktop.Screens;
        if (screens.Any(s => X >= s.WorkArea.Left && X <= s.WorkArea.Right && Y <= s.WorkArea.Bottom + 1 && Y >= s.Bounds.Top - 600)) return;
        var n = _world.Nearest(X, Y).WorkArea;
        X = Math.Clamp(X, n.Left + 10, n.Right - 10);
        if (Y > n.Bottom) Y = n.Bottom - .5;
        if (Y < n.Top - 600) Y = n.Top;
        if (!Falling && !Held) BeginFall();
    }

    // ---- pointer -----------------------------------------------------------------------------------------------------
    private bool _down;
    private double _dragged, _hover, _stroked, _sinceMove;

    internal void PointerDown(double x, double y)
    {
        _down = true;
        _dragged = 0;
    }

    internal void PointerMove(double x, double y, double dx, double dy, bool down)
    {
        _sinceMove = 0;
        if (_down && down)
        {
            _dragged += Math.Abs(dx) + Math.Abs(dy);
            if (!Held && _dragged > 6)
            {
                ResetBody();
                Platform = null;
                Leaving = false;
                Held = true;
                Play("held");
                // Held by the scruff: the neck goes to the cursor.
                X = x;
                Y = y + 62 * Scale * Grown;
            }
            else if (Held)
            {
                X += dx;
                Y += dy;
            }
            return;
        }
        if (_hover >= .25) _stroked += Math.Abs(dx) + Math.Abs(dy);
    }

    internal void PointerUp()
    {
        bool click = _down && !Held;
        _down = false;
        if (Held)
        {
            Held = false;
            var s = _world.Nearest(X, Y).WorkArea;
            X = Math.Clamp(X, s.Left + 10, s.Right - 10);
            Y = Math.Min(Y, s.Bottom - .5);
            Needs.Boredom *= .7;
            BeginFall();
        }
        else if (click) BePetted();
    }

    private void TickPetting(double dt)
    {
        var d = _world.Desktop;
        bool over = Body.Contains(d.CursorX, d.CursorY);
        _sinceMove += dt;
        if (!over) { _hover = _stroked = 0; return; }
        _hover += dt;
        if (_sinceMove > 1.2) _stroked = 0;
        if (_stroked > 60 * Math.Max(1, Scale)) { _stroked = 0; BePetted(); }
    }

    private void BePetted()
    {
        if (Leaving || Falling || _free) return;
        Stats.Pets++;
        Needs.Affection = Math.Max(0, Needs.Affection - .25);
        if (Action == "petted") { _petTime = Math.Max(_petTime, 2); return; }
        if (Action is "sleep" or "doze" or "focus" or "carton" or "trick" or "laser" or "note" or "fetch") { Hearts(1); return; } // keeps doing it
        Run("petted", PettedScript());
    }
}
