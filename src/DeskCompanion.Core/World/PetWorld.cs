using DeskCompanion.Core.Behaviour;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.World;

/// <summary>The whole simulation: companions, props, visits, focus timer, and reminders. OS-free; the app feeds snapshots and shows sprites.</summary>
public sealed class PetWorld
{
    /// <summary>Companions have ids below this; props have higher ids.</summary>
    public const int FirstPropId = 1000;
    private const double Gravity = 1500;

    private readonly List<Prop> _props = [];
    private readonly List<Companion> _companions = [];
    private readonly Dictionary<double, IReadOnlyList<Platform>> _platforms = [];
    private int _nextId = FirstPropId;
    private QuietReason _hideBefore;
    private long _keysBefore = -1;
    private Dictionary<long, RectD> _windowsBefore = [];
    private double _nextSocial = 30, _nextReminderCheck, _laserStill;
    private double _cursorXBefore, _cursorYBefore;

    public Settings Settings { get; private set; }
    public Random Random { get; }
    public DesktopSnapshot Desktop { get; private set; } = new();
    public IReadOnlyList<Prop> Props => _props;
    public IReadOnlyList<Companion> Companions => _companions;
    public FocusTimer Focus { get; } = new();
    public double Now { get; private set; }
    /// <summary>Key presses per second, smoothed.</summary>
    public double TypingRate { get; private set; }
    /// <summary>A window that the user is dragging, if any.</summary>
    public (long Id, RectD Rect)? MovingWindow { get; private set; }
    public bool Laser { get; private set; }
    /// <summary>Turns note text into a picture; without it, notes show an envelope.</summary>
    public Func<string, int, PixelImage>? TextRenderer { get; set; }
    /// <summary>Raised when the world changes settings (furniture moved, reminder shown).</summary>
    public event Action<Settings>? SettingsChanged;
    /// <summary>Raised when the focus timer starts, stops, or changes phase.</summary>
    public event Action? FocusChanged;

    public PetWorld(Settings settings, Random? random = null, bool soon = true)
    {
        Random = random ?? new Random();
        Settings = settings.Sanitized();
        foreach (var p in Settings.Profiles) _companions.Add(new Companion(this, p, NewCompanionId(), soon && p.Id == Settings.ActiveProfile));
    }

    private int NewCompanionId() => Enumerable.Range(1, FirstPropId - 1).First(i => _companions.All(c => c.Id != i));

    /// <summary>The companion of the profile chosen in the settings.</summary>
    public Companion Companion => _companions.First(c => c.Profile.Id == Settings.ActiveProfile);
    public Companion? CompanionOf(string profileId) => _companions.FirstOrDefault(c => c.Profile.Id == profileId);
    public IEnumerable<Companion> Present => _companions.Where(c => c.Present);
    public double Scale => Settings.Active.SizePercent / 100.0;
    /// <summary>Edges for props and for the active companion.</summary>
    public IReadOnlyList<Platform> Platforms => PlatformsFor(Scale);
    public Prop? BedOf(Companion c) => _props.FirstOrDefault(p => p.Kind == PropKind.Bed && p.Owner == c && !p.Gone);
    public Prop? Bed => BedOf(Companion);
    public Prop? Find(PropKind kind) => _props.FirstOrDefault(p => p.Kind == kind && !p.Gone && !p.Held && !p.Hidden);
    public Prop? Item(ItemKind kind) => Find(kind == ItemKind.Post ? PropKind.Post : PropKind.Carton);

    public IReadOnlyList<Platform> PlatformsFor(double scale)
    {
        if (!_platforms.TryGetValue(scale, out var list)) _platforms[scale] = list = PlatformBuilder.Build(Desktop, scale, Settings.WindowTops);
        return list;
    }

    /// <summary>Seconds until the next tick is useful.</summary>
    public double Interval
    {
        get
        {
            bool moving = _companions.Any(c => c.Present && c.Moving) || Laser || _props.Any(p => p.HasPhysics && (!p.Resting || p.Held) || p.Kind is PropKind.Poof or PropKind.Heart or PropKind.Star || p.Kind == PropKind.Bubble && p.Age < .5);
            if (moving) return 1 / 30.0;
            if (_companions.Any(c => c.Present) || _props.Any(p => p.Kind is PropKind.Bubble or PropKind.Ball or PropKind.Treat)) return 1 / 10.0;
            return Focus.Phase != FocusPhase.Off ? .5 : 1;
        }
    }

    public void Apply(Settings settings)
    {
        settings = settings.Sanitized();
        Settings = settings;
        _platforms.Clear();
        foreach (var c in _companions.Where(c => settings.Profiles.All(p => p.Id != c.Profile.Id)).ToList())
        {
            if (c.Present) Vanish(c);
            foreach (var p in _props.Where(p => p.Owner == c)) p.Gone = true;
            _companions.Remove(c);
        }
        foreach (var p in settings.Profiles)
        {
            if (CompanionOf(p.Id) is not { } c) _companions.Add(new Companion(this, p, NewCompanionId(), false));
            else if (c.Profile != p)
            {
                if (p.Species != c.Profile.Species || p.Young != c.Profile.Young || p.Ears != c.Profile.Ears) c.Become(p);
                else c.Profile = p;
                if (BedOf(c) is { } bed && !p.BedPlaced) bed.Gone = true;
            }
        }
    }

    // ---- saved state ---------------------------------------------------------------------------------------------
    /// <summary>Needs and statistics from the last run; needs grow a little for the time between.</summary>
    public void Load(SavedState s, DateTime nowUtc)
    {
        double away = s.SavedUtc == default ? 0 : (nowUtc - s.SavedUtc).TotalSeconds;
        foreach (var c in _companions)
            if (s.Companions.TryGetValue(c.Profile.Id, out var st))
            {
                c.Needs = st.Needs;
                c.Stats = st.Stats;
                c.Needs.CatchUp(away, c.Profile.Temperament);
            }
    }

    public SavedState Save(DateTime nowUtc) => new()
    {
        SavedUtc = nowUtc,
        Companions = _companions.ToDictionary(c => c.Profile.Id, c => new CompanionState { Needs = c.Needs, Stats = c.Stats }),
    };

    // ---- time --------------------------------------------------------------------------------------------------------
    public void Tick(double dt, DesktopSnapshot desktop)
    {
        dt = Math.Clamp(dt, 0, 2);
        Now += dt;
        Desktop = desktop;
        _platforms.Clear();
        if (desktop.Screens.Count == 0) return;
        Sense(dt, desktop);
        PlaceSavedFurniture();

        var hide = desktop.Quiet & (Settings.HideInFullscreen ? ~QuietReason.None : QuietReason.Locked);
        bool quietHour = Settings.IsQuietHour(desktop.LocalTime.Hour);
        if (Focus.Tick(dt, Settings.FocusMinutes, Settings.BreakMinutes)) FocusPhaseChanged();
        bool focusing = Focus.Phase != FocusPhase.Off;

        int present = _companions.Count(c => c.Present);
        foreach (var c in _companions)
        {
            c.Needs.Tick(dt, c.Profile.Temperament);
            if (!c.Present)
            {
                bool may = c.Profile.Visits && present < Settings.Together && Focus.Phase != FocusPhase.Work;
                if (c.Scheduler.TickAway(dt, Settings, hide != 0 || quietHour || !may) && Enter(c, false)) present++;
            }
            else
            {
                bool newlyQuiet = hide != 0 && hide != _hideBefore;
                if ((hide & QuietReason.Locked) != 0 || newlyQuiet || hide != 0 && !c.Asked) Vanish(c);
                else if (!focusing && !c.HasNote && (quietHour && !c.Asked || c.Scheduler.TickPresent(dt))) c.Leave();
            }
        }
        _hideBefore = hide;
        if (hide == 0 && (_nextReminderCheck -= dt) <= 0) { _nextReminderCheck = 5; DeliverReminders(); }
        if (Laser) TickLaser(dt);
        if ((_nextSocial -= dt) <= 0) { _nextSocial = 6 + Random.NextDouble() * 6; Social(); }

        // Small steps keep fast falls and bounces accurate.
        for (double left = dt; left > 0; left -= 1 / 20.0)
        {
            double step = Math.Min(left, 1 / 20.0);
            foreach (var p in _props.ToArray()) TickProp(p, step);
            foreach (var c in _companions.ToArray()) if (c.Present) c.Tick(step);
        }
        foreach (var p in _props) Follow(p);
        _props.RemoveAll(p => p.Gone);
    }

    /// <summary>Typing speed and window moves, from the difference between snapshots.</summary>
    private void Sense(double dt, DesktopSnapshot d)
    {
        long keys = d.KeyPresses - (_keysBefore < 0 ? d.KeyPresses : _keysBefore);
        _keysBefore = d.KeyPresses;
        if (dt > 0) TypingRate += (Math.Max(0, keys) / dt - TypingRate) * Math.Min(1, dt / 1.5);

        (long, RectD)? moving = null;
        var now = new Dictionary<long, RectD>();
        foreach (var w in d.Windows)
        {
            now[w.Id] = w.Rect;
            if (_windowsBefore.TryGetValue(w.Id, out var r) && Math.Abs(r.Width - w.Rect.Width) < 1 && Math.Abs(r.Height - w.Rect.Height) < 1 &&
                (Math.Abs(r.Left - w.Rect.Left) + Math.Abs(r.Top - w.Rect.Top)) / Math.Max(dt, .02) > 60 && moving is null) moving = (w.Id, w.Rect);
        }
        _windowsBefore = now;
        MovingWindow = moving;
    }

    private void PlaceSavedFurniture()
    {
        foreach (var c in _companions)
            if (c.Profile.BedPlaced && BedOf(c) is null) AddBed(c, c.Profile.BedX, c.Profile.BedY, false);
        foreach (var i in Settings.Items)
            if (Item(i.Kind) is null && !_props.Any(p => p.Kind == KindOf(i.Kind) && !p.Gone)) Add(KindOf(i.Kind), i.X, i.Y);
    }

    private static PropKind KindOf(ItemKind k) => k == ItemKind.Post ? PropKind.Post : PropKind.Carton;

    // ---- visits --------------------------------------------------------------------------------------------------
    /// <summary>The user calls a companion (the active one by default): it appears near the cursor.</summary>
    public void Spawn(string? profileId = null)
    {
        var c = profileId is null ? Companion : CompanionOf(profileId);
        if (c is null || c.Present) return;
        if (c.Leaving) { c.CancelLeave(); return; }
        Enter(c, true);
    }

    public void Dismiss(string? profileId = null)
    {
        foreach (var c in _companions.Where(c => c.Present && (profileId is null || c.Profile.Id == profileId))) c.Leave();
    }

    /// <summary>Hotkey and tray click: sends everyone away, or calls the active companion.</summary>
    public void Toggle()
    {
        if (_companions.Any(c => c.Present && !c.Leaving)) Dismiss();
        else if (_companions.FirstOrDefault(c => c.Present) is { } c) c.CancelLeave();
        else Spawn();
    }

    public void Toggle(string profileId)
    {
        if (CompanionOf(profileId) is not { } c) return;
        if (c.Present && !c.Leaving) c.Leave();
        else Spawn(profileId);
    }

    private bool Enter(Companion c, bool asked)
    {
        if (PlatformsFor(c.Scale).Count == 0) return false;
        if (asked) _hideBefore = Desktop.Quiet & (Settings.HideInFullscreen ? ~QuietReason.None : QuietReason.Locked);
        c.Enter(asked);
        return true;
    }

    internal void Left(Companion c)
    {
        c.Scheduler.End(Settings);
        foreach (var p in _props)
        {
            if (p.Owner == c && p.Kind is PropKind.Bubble or PropKind.Sleep or PropKind.Chute) p.Gone = true;
            if (p.Owner == c && p.Kind == PropKind.Note) p.Owner = null; // the note stays where it was brought
            if (p.Kind == PropKind.Box && p.User == c) p.Gone = true;
            if (p.User == c) p.User = null;
            if (p.Kind == PropKind.Bed && p.Owner == c) p.Hidden = false;
        }
        if (!_companions.Any(o => o.Present))
            foreach (var p in _props.Where(p => p.Kind is PropKind.Ball or PropKind.Treat)) p.Gone = true;
    }

    private void Vanish(Companion c)
    {
        c.Remove();
        Left(c);
    }

    // ---- toys and furniture --------------------------------------------------------------------------------------------
    /// <summary>A fish for cats, a bone for dogs: decided by the companion chosen in the settings when it is given.</summary>
    public Prop AddTreat() => AddAtCursor(PropKind.Treat, 300, Companion.IsDog ? "bone" : "treat");

    public Prop AddBall()
    {
        foreach (var b in _props.Where(b => b.Kind == PropKind.Ball)) b.Gone = true;
        var p = AddAtCursor(PropKind.Ball, 180, Companion.IsDog ? "ball" : "yarn");
        p.VX = (Random.NextDouble() < .5 ? -1 : 1) * 160 * Scale;
        p.Thrown = Now;
        return p;
    }

    /// <summary>Takes away treats, balls, and notes.</summary>
    public void PickUpToys()
    {
        foreach (var p in _props.Where(p => p.Kind is PropKind.Treat or PropKind.Ball or PropKind.Note).ToList()) Remove(p);
    }

    private Prop AddAtCursor(PropKind kind, double lifetime, string picture)
    {
        var s = ScreenAt(Desktop.CursorX, Desktop.CursorY);
        double x = Desktop.CursorX, y = Desktop.CursorY;
        if (s is not null)
        {
            x = Math.Clamp(x, s.WorkArea.Left + 40, s.WorkArea.Right - 40);
            y = Math.Clamp(y, s.WorkArea.Top, s.WorkArea.Bottom - 20);
        }
        return Add(kind, x, y, lifetime, text: picture);
    }

    public Prop AddBed(double x, double y, bool save = true) => AddBed(Companion, x, y, save);

    private Prop AddBed(Companion c, double x, double y, bool save)
    {
        var b = BedOf(c) ?? Add(PropKind.Bed, x, y, percent: c.Profile.SizePercent, owner: c);
        if (save) SaveFurniture(b);
        return b;
    }

    /// <summary>Puts a bed for the companion near the bottom right of the screen with the cursor.</summary>
    public void PlaceBed(string? profileId = null)
    {
        var c = profileId is null ? Companion : CompanionOf(profileId);
        if (c is null || BedOf(c) is not null) return;
        var s = ScreenAt(Desktop.CursorX, Desktop.CursorY) ?? Desktop.Screens.FirstOrDefault();
        if (s is null) return;
        int n = _props.Count(p => p.IsFurniture);
        AddBed(c, s.WorkArea.Left + s.WorkArea.Width * (.85 - .12 * n), s.WorkArea.Bottom, true);
    }

    public void RemoveBed(string? profileId = null)
    {
        var c = profileId is null ? Companion : CompanionOf(profileId);
        if (c is null) return;
        if (BedOf(c) is { } b) b.Gone = true;
        c.LeaveFurniture();
        ChangeProfile(c.Profile with { BedPlaced = false });
    }

    public void PlaceItem(ItemKind kind)
    {
        if (Item(kind) is not null) return;
        var s = ScreenAt(Desktop.CursorX, Desktop.CursorY) ?? Desktop.Screens.FirstOrDefault();
        if (s is null) return;
        SaveFurniture(Add(KindOf(kind), s.WorkArea.Left + s.WorkArea.Width * (kind == ItemKind.Post ? .12 : .25), s.WorkArea.Bottom));
    }

    public void RemoveItem(ItemKind kind)
    {
        foreach (var p in _props.Where(p => p.Kind == KindOf(kind)).ToList()) Remove(p);
    }

    private void Remove(Prop p)
    {
        if (p.Gone) return;
        p.Gone = true;
        foreach (var c in _companions) if (c.UsingProp == p || c.Carrying == p) c.LeaveFurniture();
        if (p.Kind == PropKind.Bed && p.Owner is { } o) { ChangeProfile(o.Profile with { BedPlaced = false }); return; }
        if (p.Kind is PropKind.Post or PropKind.Carton) ChangeSettings(Settings with { Items = [.. Settings.Items.Where(i => KindOf(i.Kind) != p.Kind)] });
        if (p.Kind is not (PropKind.Note or PropKind.Bubble)) Add(PropKind.Poof, p.X, p.Y, .36);
    }

    internal void SaveFurniture(Prop p)
    {
        if (p.Kind == PropKind.Bed && p.Owner is { } c) ChangeProfile(c.Profile with { BedPlaced = true, BedX = p.X, BedY = p.Y });
        else if (p.Kind is PropKind.Post or PropKind.Carton)
        {
            var kind = p.Kind == PropKind.Post ? ItemKind.Post : ItemKind.Carton;
            ChangeSettings(Settings with { Items = [.. Settings.Items.Where(i => i.Kind != kind), new PlacedItem(kind, p.X, p.Y)] });
        }
    }

    private void ChangeProfile(CompanionProfile p)
    {
        if (CompanionOf(p.Id) is { } c) c.Profile = p;
        ChangeSettings(Settings.WithProfile(p));
    }

    private void ChangeSettings(Settings s)
    {
        Settings = s;
        SettingsChanged?.Invoke(s);
    }

    internal Prop Add(PropKind kind, double x, double y, double lifetime = double.PositiveInfinity, int? percent = null, Companion? owner = null, string text = "")
    {
        var p = new Prop(_nextId++, kind, x, y) { Lifetime = lifetime, Percent = percent ?? Settings.Active.SizePercent, Owner = owner, Text = text };
        _props.Add(p);
        return p;
    }

    /// <summary>Shows a picture in a bubble above the companion, replacing its earlier bubble.</summary>
    internal void Bubble(Companion c, string picture, double seconds = 3.2)
    {
        if (!Settings.Bubbles) return;
        foreach (var b in _props.Where(b => b.Kind == PropKind.Bubble && b.Owner == c)) b.Gone = true;
        Add(PropKind.Bubble, c.X, c.Y, seconds, Math.Max(100, c.Profile.SizePercent / 2 / 25 * 25), c, picture);
    }

    /// <summary>Bubbles and notes stay above the head of their companion.</summary>
    private void Follow(Prop p)
    {
        if (p.Owner is not { Present: true } c || p.Kind is not (PropKind.Bubble or PropKind.Note)) return;
        var (hx, hy) = c.HeadPoint;
        p.X = hx;
        p.Y = hy - 26 * c.Scale * c.Grown - (p.Kind == PropKind.Note && _props.Any(b => b.Kind == PropKind.Bubble && b.Owner == c && !b.Gone) ? 36 * p.Percent / 100.0 : 0);
    }

    private void TickProp(Prop p, double dt)
    {
        p.Age += dt;
        if (p.Age > p.Lifetime) p.Gone = true;
        if (p.Kind is PropKind.Heart) p.Y -= 24 * p.Percent / 100.0 * dt;
        if (p.Kind is PropKind.Star) p.Y -= 30 * dt;
        if (p.Held) { p.DragTime += dt; return; }
        if (!p.HasPhysics || p.Hidden || p.User?.Carrying == p) return;
        if (p.Resting)
        {
            var on = Platforms.FirstOrDefault(q => q.WindowId == p.SupportWindow && q.Spans(p.X, 2) && Math.Abs(q.Y - p.Y) < 12);
            if (on is null) p.Resting = false;
            else p.Y = on.Y;
        }
        if (!p.Resting)
        {
            p.VY = Math.Min(2500, p.VY + Gravity * dt);
            double before = p.Y;
            p.Y += p.VY * dt;
            var hit = Landing(Platforms, p.X, before, p.Y);
            if (hit is not null)
            {
                p.Y = hit.Y;
                p.SupportWindow = hit.WindowId;
                if (p.Kind == PropKind.Ball && p.VY > 150) p.VY *= -.55;
                else
                {
                    p.VY = 0;
                    p.Resting = true;
                    if (p.IsFurniture) SaveFurniture(p);
                }
            }
        }
        if (p.VX != 0)
        {
            double scale = p.Percent / 100.0;
            p.X += p.VX * dt;
            p.Roll += p.VX * dt / scale;
            if (p.Resting) p.VX *= Math.Exp(-1.1 * dt);
            if (Math.Abs(p.VX) < 6) p.VX = 0;
            var s = ScreenAt(p.X, p.Y) ?? Nearest(p.X, p.Y);
            double m = 16 * scale;
            if (p.X < s.WorkArea.Left + m && Math.Sign(p.VX) < 0 && !FloorContinues(s, -1) || p.X > s.WorkArea.Right - m && Math.Sign(p.VX) > 0 && !FloorContinues(s, 1)) p.VX = -p.VX * .7;
        }
        KeepOnDesktop(p);
    }

    private bool FloorContinues(ScreenInfo s, int side)
    {
        var f = Platforms.FirstOrDefault(q => q.IsFloor && q.Owner == s.WorkArea);
        return f is not null && PlatformBuilder.Neighbour(Platforms, f, side) is not null;
    }

    private void KeepOnDesktop(Prop p)
    {
        if (Desktop.Screens.Any(s => p.X >= s.WorkArea.Left && p.X <= s.WorkArea.Right && p.Y <= s.WorkArea.Bottom + 1 && p.Y >= s.WorkArea.Top - 4000)) return;
        var n = Nearest(p.X, p.Y).WorkArea;
        p.X = Math.Clamp(p.X, n.Left + 20, n.Right - 20);
        if (p.Y > n.Bottom) { p.Y = n.Bottom; p.VY = 0; }
        p.Resting = false;
    }

    /// <summary>The highest platform crossed when falling from one height to another.</summary>
    internal static Platform? Landing(IReadOnlyList<Platform> all, double x, double from, double to) =>
        all.Where(q => q.Spans(x) && q.Y >= from - .01 && q.Y <= to).MinBy(q => q.Y);

    internal ScreenInfo? ScreenAt(double x, double y) => Desktop.Screens.FirstOrDefault(s => s.Bounds.Contains(x, y) || s.WorkArea.Contains(x, y - 1));

    internal ScreenInfo Nearest(double x, double y) => Desktop.Screens.MinBy(s =>
    {
        double dx = Math.Max(0, Math.Max(s.WorkArea.Left - x, x - s.WorkArea.Right)), dy = Math.Max(0, Math.Max(s.WorkArea.Top - y, y - s.WorkArea.Bottom));
        return dx * dx + dy * dy;
    })!;

    /// <summary>True on the outermost pixels of the desktop, where no other screen follows.</summary>
    public bool AtOuterEdge(double x, double y)
    {
        const double m = 6;
        if (ScreenAt(x, y) is not { } s) return true;
        var b = s.Bounds;
        bool Outside(double px, double py) => !Desktop.Screens.Any(o => o.Bounds.Contains(px, py));
        return x < b.Left + m && Outside(b.Left - 1, y) || x >= b.Right - m && Outside(b.Right + 1, y) ||
               y < b.Top + m && Outside(x, b.Top - 1) || y >= b.Bottom - m && Outside(x, b.Bottom + 1);
    }

    // ---- pointer ---------------------------------------------------------------------------------------------------
    private Prop? PropById(int id) => _props.FirstOrDefault(p => p.Id == id && !p.Gone);
    private Companion? CompanionById(int id) => _companions.FirstOrDefault(c => c.Id == id && c.Present);

    public void PointerDown(int id, double x, double y)
    {
        if (CompanionById(id) is { } c) c.PointerDown(x, y);
        else if (PropById(id) is { Draggable: true } p)
        {
            if (p.User is { } u && u.UsingProp == p) u.LeaveFurniture();
            p.Held = true;
            p.Resting = false;
            p.VX = p.VY = p.DragX = p.DragY = p.DragTime = 0;
        }
    }

    public void PointerMove(int id, double x, double y, double dx, double dy, bool down)
    {
        if (CompanionById(id) is { } c) c.PointerMove(x, y, dx, dy, down);
        else if (PropById(id) is { Held: true } p)
        {
            p.X += dx;
            p.Y += dy;
            // Movement of about the last tenth of a second gives the speed of a throw.
            double keep = Math.Exp(-p.DragTime / .1);
            (p.DragX, p.DragY, p.DragTime) = (p.DragX * keep + dx, p.DragY * keep + dy, 0);
        }
    }

    public void PointerUp(int id, double x, double y)
    {
        if (CompanionById(id) is { } c) { c.PointerUp(); return; }
        if (PropById(id) is not { } p) return;
        if (p.Kind == PropKind.Note && !p.Held)
        {
            p.Gone = true;
            if (p.Owner is { Present: true } o) o.NoteRead();
            return;
        }
        if (!p.Held) return;
        p.Held = false;
        if (AtOuterEdge(x, y)) { Remove(p); return; }
        double fresh = Math.Exp(-p.DragTime / .1);
        if (p.Kind == PropKind.Ball)
        {
            (p.VX, p.VY) = (Math.Clamp(p.DragX * fresh * 10, -2200, 2200), Math.Clamp(p.DragY * fresh * 10, -2200, 1500));
            if (Math.Abs(p.VX) + Math.Abs(p.VY) > 250) { p.Thrown = Now; p.Lifetime = p.Age + 180; }
        }
        else p.VX = p.VY = 0;
        var s = Nearest(p.X, p.Y).WorkArea;
        p.X = Math.Clamp(p.X, s.Left + 10, s.Right - 10);
        p.Y = Math.Min(p.Y, s.Bottom - .5);
    }

    /// <summary>Right click: a companion goes away; a toy or a piece of furniture is put away.</summary>
    public void PointerSecondary(int id)
    {
        if (CompanionById(id) is { } c) c.Leave();
        else if (PropById(id) is { Clickable: true } p) Remove(p);
    }

    // ---- focus, reminders, laser, friends ------------------------------------------------------------------------------
    public void StartFocus()
    {
        Focus.Start(Settings.FocusMinutes);
        if (!Present.Any()) Spawn();
        foreach (var c in Present) c.FocusChanged();
        FocusChanged?.Invoke();
    }

    public void StopFocus()
    {
        Focus.Stop();
        foreach (var c in Present) c.FocusChanged();
        FocusChanged?.Invoke();
    }

    private void FocusPhaseChanged()
    {
        if (Focus.Phase == FocusPhase.Break)
        {
            if (!Present.Any() && Desktop.Quiet == 0) Spawn();
            foreach (var c in Present) c.Stats.FocusRounds++;
        }
        foreach (var c in Present) c.FocusChanged();
        FocusChanged?.Invoke();
    }

    private void DeliverReminders()
    {
        var now = Desktop.LocalTime;
        foreach (var r in Settings.Reminders)
        {
            if (r.Due(now) is not { } time) continue;
            ChangeSettings(Settings with { Reminders = [.. Settings.Reminders.Select(q => q.Id == r.Id ? q.Shown(time) : q)] });
            var c = Present.FirstOrDefault(c => !c.Leaving) ?? Companion;
            if (!c.Present) Spawn(c.Profile.Id);
            if (c.Present) c.BringNote(r.Text);
            return; // one at a time
        }
    }

    /// <summary>A note picture for a companion of the given size.</summary>
    internal Prop AddNote(Companion c, string text)
    {
        var n = Add(PropKind.Note, c.X, c.Y, 30 * 60, Math.Max(100, c.Profile.SizePercent / 2 / 25 * 25), c, text);
        Follow(n);
        return n;
    }

    public void SetLaser(bool on)
    {
        if (on == Laser) return;
        Laser = on;
        _laserStill = 0;
        foreach (var p in _props.Where(p => p.Kind == PropKind.Laser)) p.Gone = true;
        if (!on) return;
        Add(PropKind.Laser, Desktop.CursorX, Desktop.CursorY + 12, percent: 100);
        if (!Present.Any()) Spawn();
    }

    private void TickLaser(double dt)
    {
        bool still = Math.Abs(Desktop.CursorX - _cursorXBefore) + Math.Abs(Desktop.CursorY - _cursorYBefore) < 1;
        (_cursorXBefore, _cursorYBefore) = (Desktop.CursorX, Desktop.CursorY);
        _laserStill = still ? _laserStill + dt : 0;
        if (_laserStill > 120 || Focus.Phase == FocusPhase.Work) { SetLaser(false); return; }
        if (_props.FirstOrDefault(p => p.Kind == PropKind.Laser) is { } dot) (dot.X, dot.Y) = (Desktop.CursorX, Desktop.CursorY + 12);
    }

    /// <summary>The red dot: where the cursor points.</summary>
    public (double X, double Y) LaserPoint => (Desktop.CursorX, Desktop.CursorY);

    internal void Caught(Companion c)
    {
        c.Stats.LaserCatches++;
        Add(PropKind.Star, Desktop.CursorX, Desktop.CursorY, .55, 100);
    }

    /// <summary>Now and then two companions on the same edge play or nap together.</summary>
    private void Social()
    {
        var free = Present.Where(c => c.Sociable).ToList();
        if (free.Count == 0) return;
        var a = free[Random.Next(free.Count)];
        if (a.Needs.Rest > .35 && Present.FirstOrDefault(o => o != a && o.Sleeping && a.SameGround(o)) is { } sleeper) { a.NapWith(sleeper); return; }
        if (free.Count < 2) return;
        var b = free.Where(o => o != a && a.SameGround(o)).MinBy(o => Math.Abs(o.X - a.X));
        if (b is null) return;
        if (Random.NextDouble() < .5) a.Meet(b);
    }

    // ---- pictures --------------------------------------------------------------------------------------------------
    public List<SpriteView> Sprites()
    {
        var list = new List<SpriteView>();
        var props = PropSprites.Instance;
        foreach (var p in _props)
        {
            if (p.Gone || p.Hidden || p.User?.Carrying == p) continue;
            PixelImage im;
            double up = 0;
            switch (p.Kind)
            {
                case PropKind.Bed:
                    im = BedImage(p);
                    break;
                case PropKind.Box or PropKind.Carton:
                    im = Scaled("box", -1, p.Percent);
                    break;
                case PropKind.Note:
                    im = NoteImage(p);
                    break;
                case PropKind.Chute:
                    im = ChuteImage(p);
                    break;
                default:
                    string name = PictureOf(p);
                    int n = props.Count(name);
                    int frame = p.Kind switch
                    {
                        PropKind.Treat => Math.Min(p.Bites, n - 1),
                        PropKind.Ball => ((int)Math.Floor(p.Roll / 9) % n + n) % n,
                        PropKind.Sleep or PropKind.Laser => (int)(p.Age * 1000 / props.FrameMs(name)) % n,
                        PropKind.Bubble => Math.Min(3, (int)(p.Age * 1000 / props.FrameMs(name))) + (p.Age > .36 ? 1 + (int)(p.Age * 2) % 2 : 0),
                        _ => Math.Min(n - 1, (int)(p.Age * 1000 / props.FrameMs(name))),
                    };
                    im = Scaled(name, Math.Min(frame, n - 1), p.Percent);
                    if (p.Kind == PropKind.Poof) up = -10 * p.Percent / 100.0;
                    if (p.Kind is PropKind.Laser or PropKind.Star) up = im.Height / 2.0;
                    break;
            }
            int left = (int)Math.Round(p.X - im.Width / 2.0), top = (int)Math.Round(p.Y - im.Height + up);
            if (p.Kind is PropKind.Bubble or PropKind.Note) // stays on the screen, also when the companion is at its edge
            {
                var b = Nearest(p.X, p.Y).Bounds;
                left = (int)Math.Clamp(left, b.Left, Math.Max(b.Left, b.Right - im.Width));
                top = (int)Math.Clamp(top, b.Top, Math.Max(b.Top, b.Bottom - im.Height));
            }
            list.Add(new SpriteView(p.Id, im, left, top, p.Clickable));
        }
        foreach (var c in _companions.Where(c => c.Present).OrderByDescending(c => c.Id))
        {
            var set = c.Compositor.Set;
            int clip = c.ClipY is { } cy ? (int)Math.Floor(set.GroundRow + (cy - c.Y) / c.Scale) : int.MaxValue;
            var im = c.Compositor.Get(c.Animation, c.Frame, c.Facing < 0, c.Furniture, c.Profile.SizePercent, Math.Clamp(clip, 0, set.Height));
            if (c.Carrying is { } carried) im = c.WithCarried(im, Scaled(PictureOf(carried), carried.Kind == PropKind.Ball ? 0 : 0, c.Profile.SizePercent));
            list.Add(new SpriteView(c.Id, im, (int)Math.Round(c.X - im.Width / 2.0), (int)Math.Round(c.Y - set.GroundRow * c.Scale), true));
        }
        return list;
    }

    private string PictureOf(Prop p)
    {
        bool dog = (p.User ?? p.Owner ?? Companion).IsDog;
        return p.Kind switch
        {
            PropKind.Treat => p.Text is "bone" or "treat" ? p.Text : dog ? "bone" : "treat",
            PropKind.Ball => p.Text is "ball" or "yarn" ? p.Text : dog ? "ball" : "yarn",
            PropKind.Heart => "heart", PropKind.Sleep => "zzz", PropKind.Post => "post", PropKind.Note => "note", PropKind.Laser => "laser", PropKind.Star => "star",
            PropKind.Bubble => "bubble_" + p.Text,
            _ => "poof",
        };
    }

    private readonly Dictionary<(string, int, int), PixelImage> _scaled = [];
    private readonly Dictionary<int, (CompanionProfile, PixelImage)> _beds = [];
    private readonly Dictionary<int, (string, PixelImage)> _notes = [];

    private PixelImage Scaled(string name, int frame, int percent)
    {
        if (_scaled.TryGetValue((name, frame, percent), out var im)) return im;
        PixelImage src;
        if (frame >= 0) src = PropSprites.Instance.Frame(name, frame);
        else
        {
            src = new PixelImage(112, 64);
            src.Draw(PropSprites.Instance.Frame(name, 0), 0, 0);
            src.Draw(PropSprites.Instance.Frame(name, 1), 0, 0);
        }
        return _scaled[(name, frame, percent)] = Scaler.Scale(src, percent);
    }

    private PixelImage BedImage(Prop b)
    {
        var p = b.Owner?.Profile ?? Settings.Active;
        if (_beds.TryGetValue(b.Id, out var e) && ReferenceEquals(e.Item1, p)) return e.Item2;
        var s = PropSprites.Instance;
        var im = new PixelImage(s.BedWidth, s.BedHeight);
        for (int part = 0; part < 2; part++) im.Draw(s.Bed(p.Bed, p.Young, part, p.BedColourA, p.BedColourB), 0, 0);
        im = Scaler.Scale(im, p.SizePercent);
        _beds[b.Id] = (p, im);
        return im;
    }

    private readonly Dictionary<(int, int, string, string), PixelImage> _chutes = [];

    /// <summary>Packed, opening, then open and billowing; coloured like the companion's add-ons.</summary>
    private PixelImage ChuteImage(Prop p)
    {
        var s = PropSprites.Instance;
        int frame = p.Age < .12 ? 0 : p.Age < .26 ? 1 : 2 + (int)((p.Age - .26) / .16) % (s.ChuteFrames - 2);
        var pr = p.Owner?.Profile ?? Settings.Active;
        var key = (frame, p.Percent, pr.AddOnColourA, pr.AddOnColourB);
        if (_chutes.TryGetValue(key, out var im)) return im;
        if (_chutes.Count > 64) _chutes.Clear();
        return _chutes[key] = Scaler.Scale(s.Chute(frame, pr.AddOnColourA, pr.AddOnColourB), p.Percent);
    }

    private PixelImage NoteImage(Prop n)
    {
        if (_notes.TryGetValue(n.Id, out var e)) return e.Item2;
        var im = TextRenderer?.Invoke(n.Text, n.Percent) ?? Scaled("bubble_note", 4, n.Percent);
        _notes[n.Id] = (n.Text, im);
        if (_notes.Count > 20) foreach (var k in _notes.Keys.Where(k => _props.All(p => p.Id != k)).ToList()) _notes.Remove(k);
        return im;
    }
}
