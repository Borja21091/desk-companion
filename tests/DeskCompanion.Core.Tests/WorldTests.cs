using DeskCompanion.Core.Behaviour;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.World;

namespace DeskCompanion.Core.Tests;

public class WorldTests
{
    private const double Dt = 1 / 30.0;
    private static readonly ScreenInfo Main = new(new(0, 0, 1920, 1080), new(0, 0, 1920, 1032));

    private static DesktopSnapshot Desk(params WindowInfo[] w) => new() { Screens = [Main], Windows = w, CursorX = 1800, CursorY = 100, LocalTime = new(2026, 1, 1, 12, 0, 0) };

    private static PetWorld World(Settings? s = null, int seed = 1) => new(s ?? new Settings { OwnVisits = false, MaxVisitMinutes = 0, CursorPlay = false }, new Random(seed));

    private static void Run(PetWorld w, DesktopSnapshot d, double seconds, Func<bool>? until = null)
    {
        for (double t = 0; t < seconds; t += Dt)
        {
            w.Tick(Dt, d);
            if (until?.Invoke() == true) return;
        }
    }

    private static PetWorld Spawned(DesktopSnapshot d, Settings? s = null, int seed = 1)
    {
        var w = World(s, seed);
        w.Tick(Dt, d);
        w.Spawn();
        w.Tick(Dt, d);
        return w;
    }

    // ---- platforms -------------------------------------------------------------------------------------------------
    [Fact]
    public void Covered_parts_of_an_edge_are_not_platforms()
    {
        var p = PlatformBuilder.Build(Desk(new WindowInfo(1, new(400, 200, 700, 800)), new WindowInfo(2, new(200, 400, 1000, 900))), 1);
        var edges = p.Where(q => q.WindowId == 2).OrderBy(q => q.Left).ToList();
        Assert.Equal([(200.0, 400.0), (700.0, 1000.0)], edges.Select(e => (e.Left, e.Right)));
        Assert.Equal((true, false), (edges[0].LeftCorner, edges[0].RightCorner));
        Assert.Equal((false, true), (edges[1].LeftCorner, edges[1].RightCorner));
    }

    [Fact]
    public void Maximised_windows_and_windows_at_the_top_are_not_platforms()
    {
        var p = PlatformBuilder.Build(Desk(new WindowInfo(1, new(0, 0, 1920, 1032), true), new WindowInfo(2, new(100, 30, 600, 700))), 1);
        Assert.All(p, q => Assert.True(q.IsFloor));
    }

    [Fact]
    public void Window_tops_can_be_switched_off() =>
        Assert.Single(PlatformBuilder.Build(Desk(new WindowInfo(1, new(200, 400, 1000, 900))), 1, false));

    [Fact]
    public void Floors_join_only_at_the_same_height()
    {
        var right = new ScreenInfo(new(1920, 0, 3840, 1080), new(1920, 0, 3840, 1032));
        var low = new ScreenInfo(new(1920, 0, 3840, 1200), new(1920, 0, 3840, 1152));
        var same = PlatformBuilder.Build(new() { Screens = [Main, right] }, 1);
        var other = PlatformBuilder.Build(new() { Screens = [Main, low] }, 1);
        Assert.NotNull(PlatformBuilder.Neighbour(same, same[0], 1));
        Assert.Null(PlatformBuilder.Neighbour(same, same[0], -1));
        Assert.Null(PlatformBuilder.Neighbour(other, other[0], 1));
    }

    // ---- body --------------------------------------------------------------------------------------------------------
    [Fact]
    public void Spawn_puts_the_companion_on_the_edge_nearest_to_the_cursor()
    {
        var d = Desk(new WindowInfo(7, new(300, 500, 1100, 900))) with { CursorX = 700, CursorY = 480 };
        var w = Spawned(d);
        Assert.Equal(7, w.Companion.Platform!.WindowId);
        Assert.Equal(500, w.Companion.Y);
        Assert.True(Math.Abs(w.Companion.X - 700) < 100);
    }

    [Fact]
    public void Rides_slow_window_moves()
    {
        var d = Desk(new WindowInfo(7, new(300, 500, 1100, 900))) with { CursorX = 700, CursorY = 480 };
        var w = Spawned(d);
        for (int i = 1; i <= 20; i++) w.Tick(Dt, d with { Windows = [new WindowInfo(7, new(300 + i * 4, 500 - i * 3, 1100 + i * 4, 900 - i * 3))] });
        Assert.Equal(7, w.Companion.Platform!.WindowId);
        Assert.Equal(440, w.Companion.Y);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void Falls_to_the_floor_when_the_window_closes_or_moves_fast(bool closes)
    {
        var d = Desk(new WindowInfo(7, new(300, 500, 1100, 900))) with { CursorX = 700, CursorY = 480 };
        var w = Spawned(d);
        var after = closes ? d with { Windows = [] } : d with { Windows = [new WindowInfo(7, new(1300, 200, 1900, 600))] };
        w.Tick(Dt, after);
        Assert.True(w.Companion.Falling);
        Run(w, after, 15, () => !w.Companion.Falling); // a long fall opens the parachute
        Assert.Equal(1032, w.Companion.Y);
    }

    [Fact]
    public void Falls_when_another_window_covers_the_edge()
    {
        var d = Desk(new WindowInfo(7, new(300, 500, 1100, 900))) with { CursorX = 700, CursorY = 480 };
        var w = Spawned(d);
        var covered = d with { Windows = [new WindowInfo(8, new(200, 300, 1200, 950)), .. d.Windows] };
        w.Tick(Dt, covered);
        Run(w, covered, 15, () => !w.Companion.Falling);
        Assert.Equal(1032, w.Companion.Y);
    }

    [Fact]
    public void A_fast_fall_does_not_pass_through_an_edge()
    {
        var d = Desk(new WindowInfo(7, new(300, 700, 1100, 900)));
        var w = Spawned(d);
        w.PointerDown(1, w.Companion.X, w.Companion.Y - 40);
        w.PointerMove(1, 700, -3000, -20, -20, true);
        w.PointerUp(1, 700, -3000);
        Run(w, d, 8, () => !w.Companion.Falling);
        Assert.Equal((700, 7), (w.Companion.Y, w.Companion.Platform!.WindowId));
    }

    [Fact]
    public void Removed_monitor_brings_the_companion_back()
    {
        var right = new ScreenInfo(new(1920, 0, 3840, 1080), new(1920, 0, 3840, 1032));
        var d = Desk() with { Screens = [Main, right], CursorX = 3000, CursorY = 500 };
        var w = Spawned(d);
        Assert.True(w.Companion.X > 1920);
        Run(w, Desk(), 3);
        Assert.InRange(w.Companion.X, 0, 1920);
        Assert.Equal(1032, w.Companion.Y);
    }

    [Fact]
    public void Drag_then_release_falls_and_lands()
    {
        var w = Spawned(Desk());
        w.PointerDown(1, w.Companion.X, w.Companion.Y - 40);
        for (int i = 0; i < 20; i++) w.PointerMove(1, 900, 300, -5, -20, true);
        Assert.True(w.Companion.Held);
        w.Tick(Dt, Desk());
        Assert.Equal("held", w.Companion.Animation);
        w.PointerUp(1, 900, 300);
        Run(w, Desk(), 15, () => !w.Companion.Falling);
        Assert.Equal(1032, w.Companion.Y);
    }

    [Fact]
    public void Click_pets_and_gives_hearts()
    {
        var w = Spawned(Desk());
        Run(w, Desk(), 1.5);
        w.PointerDown(1, w.Companion.X, w.Companion.Y - 30);
        w.PointerUp(1, w.Companion.X, w.Companion.Y - 30);
        Run(w, Desk(), .6);
        Assert.Equal("petted", w.Companion.Action);
        Assert.Contains(w.Props, p => p.Kind == PropKind.Heart);
    }

    [Fact]
    public void Stroking_needs_a_short_hover_first()
    {
        var w = Spawned(Desk());
        Run(w, Desk(), 1.5);
        DesktopSnapshot Over() => Desk() with { CursorX = w.Companion.X, CursorY = w.Companion.Y - 30 };
        w.Tick(Dt, Over());
        for (int i = 0; i < 30; i++) w.PointerMove(1, 0, 0, 8, 0, false);  // a quick pass
        w.Tick(Dt, Over());
        Assert.NotEqual("petted", w.Companion.Action);
        for (int i = 0; i < 30; i++) { w.Tick(Dt, Over()); w.PointerMove(1, 0, 0, 8, 0, false); }
        Assert.Equal("petted", w.Companion.Action);
    }

    [Fact]
    public void Moves_away_from_the_text_caret()
    {
        var w = Spawned(Desk());
        Run(w, Desk(), 1.5);
        double x = w.Companion.X;
        var caret = new RectD(x - 1, w.Companion.Y - 40, x + 1, w.Companion.Y - 20);
        Run(w, Desk() with { Caret = caret }, 4);
        Assert.False(w.Companion.Body.Intersects(caret));
    }

    // ---- toys, food, bed -----------------------------------------------------------------------------------------------
    [Fact]
    public void Treat_is_eaten()
    {
        var d = Desk() with { CursorX = 1000, CursorY = 900 };
        var w = Spawned(d);
        w.Companion.Needs.Hunger = .2;
        w.AddTreat();
        Run(w, d, 60, () => w.Find(PropKind.Treat) is null);
        Assert.Null(w.Find(PropKind.Treat));
        Assert.True(w.Companion.Needs.Hunger < .1);
    }

    [Fact]
    public void Ball_bounces_stays_on_the_desktop_and_goes_away()
    {
        var w = Spawned(Desk());
        var b = w.AddBall();
        for (int i = 0; i < 30 * 170; i++)
        {
            w.Tick(Dt, Desk());
            Assert.InRange(b.X, 0, 1920);
            Assert.InRange(b.Y, -2000, 1032.01);
        }
        Run(w, Desk(), 15);
        Assert.True(b.Gone);
    }

    [Fact]
    public void Bed_is_saved_used_and_shown_again()
    {
        var w = Spawned(Desk());
        Settings? saved = null;
        w.SettingsChanged += s => saved = s;
        w.PlaceBed();
        Assert.True(saved!.Active.BedPlaced);
        bool slept = false;
        for (int i = 0; i < 30 * 3600 && !slept; i++)
        {
            w.Companion.Needs.Rest = 1;
            w.Tick(Dt, Desk());
            if (w.Companion.Furniture == Furniture.Bed)
            {
                slept = true;
                Assert.True(w.Bed!.Hidden);
            }
        }
        Assert.True(slept);
        w.Dismiss();
        Assert.False(w.Bed!.Hidden);
        Run(w, Desk(), 20, () => !w.Companion.Present);
        Assert.False(w.Companion.Present);
        w.RemoveBed();
        Assert.False(saved.Active.BedPlaced);
        w.Tick(Dt, Desk());
        Assert.Null(w.Bed);
    }

    // ---- visits and quiet rules ------------------------------------------------------------------------------------------
    [Fact]
    public void Toggle_spawns_and_dismisses()
    {
        var w = World();
        w.Tick(Dt, Desk());
        w.Toggle();
        Assert.True(w.Companion.Present);
        Run(w, Desk(), 2);
        w.Toggle();
        Assert.True(w.Companion.Leaving);
        Run(w, Desk(), 30, () => !w.Companion.Present);
        Assert.False(w.Companion.Present);
    }

    [Fact]
    public void Fullscreen_hides_a_visit_and_blocks_new_ones_but_not_an_explicit_spawn()
    {
        var s = new Settings { Frequency = VisitFrequency.Often };
        var w = World(s);
        Run(w, Desk(), 400, () => w.Companion.Present);
        Assert.True(w.Companion.Present);
        var full = Desk() with { Quiet = QuietReason.Fullscreen };
        w.Tick(Dt, full);
        Assert.False(w.Companion.Present);
        Run(w, full, 1200);
        Assert.False(w.Companion.Present);
        w.Spawn();
        Run(w, full, 3);
        Assert.True(w.Companion.Present);
        w.Tick(Dt, full with { Quiet = QuietReason.Locked });
        Assert.False(w.Companion.Present);
    }

    [Fact]
    public void Quiet_hours_block_own_visits()
    {
        var w = World(new Settings { Frequency = VisitFrequency.Often, QuietHours = true, QuietFromHour = 11, QuietToHour = 13 });
        Run(w, Desk(), 1500);
        Assert.False(w.Companion.Present);
    }

    [Fact]
    public void Own_visits_end_within_the_limit()
    {
        var w = World(new Settings { Frequency = VisitFrequency.Often, MaxVisitMinutes = 2 });
        double present = 0;
        for (int i = 0; i < 30 * 3600; i++)
        {
            w.Tick(Dt, Desk());
            present = w.Companion.Present ? present + Dt : 0;
            Assert.True(present < 2 * 60 + 60);
        }
    }

    // ---- brain --------------------------------------------------------------------------------------------------------------
    [Fact]
    public void Temperament_changes_what_the_companion_does()
    {
        Dictionary<string, int> Count(Temperament t)
        {
            var b = new Brain(new Random(3));
            var n = new Needs();
            var c = new Dictionary<string, int>();
            for (int i = 0; i < 4000; i++)
                if (b.Choose(Companion.AllActions.Where(a => a.Name is not ("fetch" or "chase" or "eat")).ToList(), t, n, i * 8) is { } a) c[a.Name] = c.GetValueOrDefault(a.Name) + 1;
            return c;
        }
        var lazy = Count(Temperament.Presets["Lazy"]);
        var rascal = Count(Temperament.Presets["Rascal"]);
        var cuddly = Count(Temperament.Presets["Cuddly"]);
        Assert.True(lazy["sleep"] + lazy["loaf"] > 2 * (rascal["sleep"] + rascal["loaf"]));
        Assert.True(rascal["zoomies"] + rascal["hunt"] > 3 * (lazy["zoomies"] + lazy["hunt"]));
        Assert.True(cuddly["wave"] > rascal["wave"]);
    }

    [Fact]
    public void Same_seed_gives_the_same_story()
    {
        string Story()
        {
            var w = Spawned(Desk(new WindowInfo(7, new(300, 500, 1100, 900))), seed: 9);
            var s = new List<string>();
            for (int i = 0; i < 3000; i++) { w.Tick(Dt, w.Desktop); if (s.LastOrDefault() != w.Companion.Action) s.Add(w.Companion.Action); }
            return string.Join(",", s) + w.Companion.X;
        }
        Assert.Equal(Story(), Story());
    }

    [Fact]
    public void Profile_can_change_while_present()
    {
        var w = Spawned(Desk());
        var p = w.Settings.Active with { Species = Species.Dog, Young = true, SizePercent = 250 };
        w.Apply(w.Settings.WithProfile(p));
        Run(w, Desk(), 20);
        Assert.Equal(1032, w.Companion.Y);
        Assert.Equal(400, w.Sprites().Single(v => v.Id == 1).Image.Width);
    }
}
