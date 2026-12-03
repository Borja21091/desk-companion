// Runs the simulation on a fake, changing desktop and checks that nothing gets stuck or lost.
//   dotnet run -c Release --project tools/SimPreview -- [hours=24] [seeds=4]
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.World;

double hours = args.Length > 0 ? double.Parse(args[0]) : 24;
int seeds = args.Length > 1 ? int.Parse(args[1]) : 4;
int problems = 0;
Parallel.For(0, seeds, seed =>
{
    var rng = new Random(1000 + seed);
    var profile = new CompanionProfile
    {
        Species = (Species)(seed % 2), Young = seed % 4 >= 2, Ears = (EarType)(seed / 2 % 2), SizePercent = new[] { 100, 150, 100, 300 }[seed % 4],
        Temperament = Temperament.Presets.Values.ElementAt(seed % Temperament.Presets.Count),
    };
    profile = profile with { BedPlaced = true, BedX = 1500, BedY = 900 };
    var friend = new CompanionProfile { Name = "Friend", Species = (Species)(1 - seed % 2), Young = seed % 3 == 0, SizePercent = seed % 5 == 0 ? 200 : 100 };
    var settings = new Settings { Profiles = [profile, friend], ActiveProfile = profile.Id, Frequency = VisitFrequency.Often, MaxVisitMinutes = 10, Together = 1 + seed % 3,
        Items = [new(ItemKind.Post, 300, 1000), new(ItemKind.Carton, 2500, 1000)], FocusMinutes = 25, BreakMinutes = 5,
        Reminders = [new Reminder { Text = "Stretch", Hour = 10, Repeat = ReminderRepeat.Daily }, new Reminder { Text = "Lunch", Hour = 13, Minute = 30, Repeat = ReminderRepeat.Weekdays }] };
    var world = new PetWorld(settings, new Random(seed));
    var screens = new[] { new ScreenInfo(new(0, 0, 1920, 1080), new(0, 0, 1920, 1032)), new ScreenInfo(new(1920, 0, 3840, 1080), new(1920, 0, 3840, 1032)), new ScreenInfo(new(-1280, 200, 0, 1224), new(-1280, 200, 0, 1184)) };
    var windows = new List<WindowInfo>();
    double cx = 500, cy = 500, stuck = 0, visit = 0, present = 0;
    var last = (0.0, 0.0, "", 0);
    var actions = new Dictionary<string, int>();
    int screenCount = 2, visits = 0;
    bool was = false;
    var quiet = QuietReason.None;
    double limit = (10 * 60) + 200;
    long keys = 0;
    double idle = 0;
    void Problem(string text) { if (Interlocked.Increment(ref problems) < 20) Console.WriteLine($"seed {seed} t={world.Now:0}: {text}"); }

    for (double t = 0; t < hours * 3600;)
    {
        double dt = world.Interval;
        t += dt;
        if (rng.NextDouble() < dt / 20) // a window opens, closes, or moves
        {
            int k = rng.Next(4);
            if (k == 0 && windows.Count < 7 || windows.Count == 0)
            {
                double l = rng.Next(-200, 3000), top = rng.Next(0, 900);
                windows.Insert(0, new(rng.NextInt64(1, 1 << 30), new(l, top, l + rng.Next(150, 1500), top + rng.Next(100, 900)), rng.Next(6) == 0));
            }
            else if (k == 1) windows.RemoveAt(rng.Next(windows.Count));
            else if (k == 2) { int i = rng.Next(windows.Count); var w = windows[i]; windows.RemoveAt(i); windows.Insert(0, w); }
            else { int i = rng.Next(windows.Count); windows[i] = windows[i] with { Rect = windows[i].Rect.Offset(rng.Next(-300, 300), rng.Next(-200, 200)) }; }
        }
        if (windows.Count > 0 && rng.NextDouble() < dt) windows[0] = windows[0] with { Rect = windows[0].Rect.Offset(rng.Next(-6, 7), rng.Next(-6, 7)) };
        if (rng.NextDouble() < dt / 5) { cx = rng.Next(0, 1920 * screenCount); cy = rng.Next(0, 1080); }
        if (rng.NextDouble() < dt / 1800) screenCount = rng.Next(1, 4);
        if (rng.NextDouble() < dt / 900) quiet = rng.Next(3) == 0 ? (QuietReason)(1 << rng.Next(3)) : QuietReason.None;
        if (rng.NextDouble() < dt / 600) world.AddTreat();
        if (rng.NextDouble() < dt / 600) world.AddBall();
        if (rng.NextDouble() < dt / 1200) world.Toggle();
        if (rng.NextDouble() < dt / 1500) world.Toggle(friend.Id);
        if (rng.NextDouble() < dt / 900) world.Companion.Trick(Companion.Tricks[rng.Next(Companion.Tricks.Count)].Name);
        if (rng.NextDouble() < dt / 1800) world.SetLaser(!world.Laser);
        if (rng.NextDouble() < dt / 7200) { if (world.Focus.Phase == FocusPhase.Off) world.StartFocus(); else world.StopFocus(); }
        if (rng.NextDouble() < dt / 1200) world.PickUpToys();
        if (rng.NextDouble() < dt / 3000) { var k = (ItemKind)rng.Next(2); if (world.Item(k) is null) world.PlaceItem(k); else world.RemoveItem(k); }
        if (rng.NextDouble() < dt / 2000) world.PointerSecondary(world.Companions[rng.Next(2)].Id);
        if (rng.NextDouble() < dt / 60) keys += rng.Next(0, 200); // a burst of typing
        idle = rng.NextDouble() < dt / 1800 ? 600 : idle > 0 && rng.NextDouble() < dt / 60 ? 0 : idle > 0 ? idle + dt : 0;
        if (rng.NextDouble() < dt / 600 && world.Props.FirstOrDefault(p => p.Kind == PropKind.Note) is { } note) { world.PointerDown(note.Id, 0, 0); world.PointerUp(note.Id, 0, 0); }
        if (rng.NextDouble() < dt / 400 && world.Find(PropKind.Ball) is { } ball)
        {
            world.PointerDown(ball.Id, ball.X, ball.Y);
            for (int i = 0; i < 3; i++) world.PointerMove(ball.Id, ball.X, ball.Y, rng.Next(-60, 60), rng.Next(-60, 10), true);
            world.PointerUp(ball.Id, ball.X, ball.Y);
        }
        if (world.Companion.Present && rng.NextDouble() < dt / 300)
        {
            world.PointerDown(1, cx, cy);
            if (rng.Next(2) == 0) for (int i = 0; i < 5; i++) world.PointerMove(1, cx, cy, 30, -30, true);
            world.PointerUp(1, cx, cy);
        }
        if (rng.NextDouble() < dt / 900 && world.Props.FirstOrDefault(p => p is { IsFurniture: true, Hidden: false }) is { } bed) { world.PointerDown(bed.Id, 0, 0); world.PointerMove(bed.Id, 0, 0, rng.Next(-600, 600), -300, true); world.PointerUp(bed.Id, 0, 0); }

        var snap = new DesktopSnapshot { Screens = screens[..screenCount], Windows = [.. windows], CursorX = cx, CursorY = cy, Quiet = quiet, LocalTime = new DateTime(2026, 1, 1).AddSeconds(t),
            Caret = rng.Next(40) == 0 ? new RectD(cx, cy, cx + 2, cy + 18) : null, KeyPresses = keys, IdleSeconds = idle };
        world.Tick(dt, snap);
        foreach (var o in world.Companions.Where(o => o != world.Companion && o.Present))
        {
            bool near2 = snap.Screens.Any(s => o.X > s.Bounds.Left - 300 && o.X < s.Bounds.Right + 300 && o.Y > s.Bounds.Top - 800 && o.Y < s.Bounds.Bottom + 200);
            if (!near2) Problem($"friend off the desktop doing {o.Action}");
        }
        if (world.Present.Count() > Math.Max(settings.Together, 2)) Problem($"{world.Present.Count()} present");
        var c = world.Companion;
        if (c.Present && !was) { visits++; visit = 0; }
        if (c.Present)
        {
            present += dt;
            visit = world.Focus.Phase == FocusPhase.Off && !c.HasNote ? visit + dt : 0;
            if (visit > limit && world.Focus.Phase == FocusPhase.Off && !c.HasNote) { Problem($"visit too long, doing {c.Action}"); visit = 0; }
            bool near = snap.Screens.Any(s => c.X > s.Bounds.Left - 120 * profile.SizePercent / 100.0 && c.X < s.Bounds.Right + 120 * profile.SizePercent / 100.0 && c.Y > s.Bounds.Top - 800 && c.Y < s.Bounds.Bottom + 80 * profile.SizePercent / 100.0);
            if (!near) Problem($"off the desktop at {c.X:0},{c.Y:0} doing {c.Action}");
            if (!c.Falling && c.Platform is null && !c.Held && c.Action is not ("jump" or "climb" or "jumpdown" or "enter" or "leave" or "eat" or "chase" or "peekedge" or "carton" or "fetch" or "laser" or "watch" or "trick")) Problem($"stands on nothing doing {c.Action}");
            var now = (c.X, c.Y, c.Action, c.Frame);
            stuck = now == last ? stuck + dt : 0;
            if (stuck > 30) { Problem($"stuck doing {c.Action} / {c.Animation}"); stuck = 0; }
            if (c.Action != last.Item3) actions[c.Action] = actions.GetValueOrDefault(c.Action) + 1;
            last = now;
            if (rng.Next(400) == 0) world.Sprites();
        }
        else if (world.Bed is { Hidden: true } && !world.Present.Any()) Problem("bed stays hidden");
        if (!world.Present.Any() && world.Props.Any(p => p is { IsFurniture: true, Hidden: true })) Problem("furniture stays hidden");
        was = c.Present;
        if (world.Props.Count > 60) Problem("too many props");
    }
    lock (screens) Console.WriteLine($"seed {seed}: {profile.Species} {(profile.Young ? "young" : "adult")} {profile.SizePercent}%, {visits} visits, {present / 3600:0.0} h present; " +
        string.Join(" ", actions.OrderByDescending(a => a.Value).Select(a => $"{a.Key}:{a.Value}")));
});
Console.WriteLine(problems == 0 ? "OK" : $"{problems} problems");
return problems == 0 ? 0 : 1;
