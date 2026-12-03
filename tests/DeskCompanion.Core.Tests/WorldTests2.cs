using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.World;

namespace DeskCompanion.Core.Tests;

/// <summary>Toys, tricks, games, reactions, focus timer, reminders, and several companions.</summary>
public class WorldTests2
{
    private const double Dt = 1 / 30.0;
    private static readonly ScreenInfo Main = new(new(0, 0, 1920, 1080), new(0, 0, 1920, 1032));

    private static DesktopSnapshot Desk(double cx = 1800, double cy = 100) => new() { Screens = [Main], CursorX = cx, CursorY = cy, LocalTime = new(2026, 6, 1, 12, 0, 0) };

    private static Settings Quiet(params CompanionProfile[] p) => new()
    {
        OwnVisits = false, MaxVisitMinutes = 0, CursorPlay = false, Reactions = false, TypingReaction = false, Bubbles = true,
        Profiles = p.Length > 0 ? [.. p] : [new CompanionProfile()], ActiveProfile = p.Length > 0 ? p[0].Id : "",
    };

    private static void Run(PetWorld w, Func<DesktopSnapshot> d, double seconds, Func<bool>? until = null)
    {
        for (double t = 0; t < seconds; t += Dt)
        {
            w.Tick(Dt, d());
            if (until?.Invoke() == true) return;
        }
    }

    private static PetWorld Spawned(Settings s, DesktopSnapshot d, int seed = 1)
    {
        var w = new PetWorld(s, new Random(seed));
        w.Tick(Dt, d);
        w.Spawn();
        Run(w, () => d, 2.5);
        return w;
    }

    // ---- toys ----------------------------------------------------------------------------------------------------
    [Fact]
    public void Right_click_puts_a_toy_away_and_sends_the_companion_away()
    {
        var w = Spawned(Quiet(), Desk());
        var b = w.AddBall();
        w.PointerSecondary(b.Id);
        w.Tick(Dt, Desk());
        Assert.DoesNotContain(w.Props, p => p.Kind == PropKind.Ball);
        w.PointerSecondary(w.Companion.Id);
        Assert.True(w.Companion.Leaving);
    }

    [Fact]
    public void Pick_up_toys_takes_treats_and_balls()
    {
        var w = Spawned(Quiet(), Desk());
        w.AddBall();
        w.AddTreat();
        w.PickUpToys();
        w.Tick(Dt, Desk());
        Assert.DoesNotContain(w.Props, p => p.Kind is PropKind.Ball or PropKind.Treat);
    }

    [Fact]
    public void A_toy_dropped_at_the_edge_of_the_desktop_is_put_away()
    {
        var w = Spawned(Quiet(), Desk());
        var b = w.AddTreat();
        w.PointerDown(b.Id, b.X, b.Y);
        w.PointerMove(b.Id, 1918, 500, 1918 - b.X, 0, true);
        w.PointerUp(b.Id, 1918, 500);
        Assert.True(b.Gone);
    }

    [Fact]
    public void A_flick_throws_the_ball_and_a_slow_release_drops_it()
    {
        var w = Spawned(Quiet(), Desk());
        var b = w.AddBall();
        Run(w, () => Desk(), 3);
        w.PointerDown(b.Id, b.X, b.Y);
        for (int i = 0; i < 4; i++) { w.PointerMove(b.Id, b.X, b.Y, 30, -20, true); w.Tick(Dt, Desk()); }
        w.PointerUp(b.Id, b.X, b.Y);
        Assert.True(b.VX > 300 && b.VY < -150);
        Assert.Equal(w.Now, b.Thrown);
        w.PointerDown(b.Id, b.X, b.Y);
        w.PointerMove(b.Id, b.X, b.Y, 30, 0, true);
        Run(w, () => Desk(), 1);
        w.PointerUp(b.Id, b.X, b.Y);
        Assert.True(Math.Abs(b.VX) < 1);
    }

    [Fact]
    public void A_dog_brings_a_thrown_ball_back_to_the_cursor()
    {
        var dog = new CompanionProfile { Species = Species.Dog, Coat = CoatPresets.Dog["golden"] };
        var d = Desk(400, 1000);
        var w = Spawned(Quiet(dog), d);
        var b = w.AddBall();
        b.X = 1500;
        b.VX = 300;
        bool carried = false;
        Run(w, () => d, 40, () => (carried |= w.Companion.Carrying == b) && w.Companion.Carrying is null && w.Companion.Action == "fetch" && w.Companion.Animation == "sit");
        Assert.True(carried);
        Assert.InRange(b.X, 250, 600);
        Assert.Equal(1, w.Companion.Stats.Fetches);
        Assert.NotEmpty(w.Sprites());
    }

    [Theory]
    [InlineData("rollover"), InlineData("sit"), InlineData("spin"), InlineData("paw"), InlineData("speak")]
    public void A_dog_does_tricks(string trick)
    {
        var dog = new CompanionProfile { Species = Species.Dog, Coat = CoatPresets.Dog["golden"], Temperament = Temperament.Presets["Cuddly"] };
        var w = Spawned(Quiet(dog), Desk(), seed: 3);
        w.Companion.Trick(trick);
        var seen = new HashSet<string>();
        Run(w, () => Desk(), 15, () => { seen.Add(w.Companion.Animation); return w.Companion.Stats.Tricks > 0; });
        Assert.Equal(1, w.Companion.Stats.Tricks);
        if (trick == "rollover") Assert.Contains("rollover", seen);
    }

    [Fact]
    public void A_trick_calls_a_companion_that_is_away()
    {
        var w = new PetWorld(Quiet(), new Random(1));
        w.Tick(Dt, Desk());
        w.Companion.Trick("sit");
        Assert.True(w.Companion.Present);
        Run(w, () => Desk(), 15, () => w.Companion.Action == "trick");
        Assert.Equal("trick", w.Companion.Action);
    }

    [Fact]
    public void Scratching_post_and_box_are_used_and_saved()
    {
        var w = Spawned(Quiet(), Desk());
        Settings? saved = null;
        w.SettingsChanged += s => saved = s;
        w.PlaceItem(ItemKind.Post);
        w.PlaceItem(ItemKind.Carton);
        Run(w, () => Desk(), 3);
        Assert.Equal(2, saved!.Items.Count);
        var seen = new HashSet<string>();
        bool inBox = false;
        for (int i = 0; i < 30 * 1800 && !(seen.Contains("scratch") && inBox); i++)
        {
            w.Companion.Needs.Boredom = 1;
            w.Tick(Dt, Desk());
            seen.Add(w.Companion.Animation);
            inBox |= w.Companion.Furniture == Furniture.Carton;
        }
        Assert.Contains("scratch", seen);
        Assert.True(inBox);
        w.RemoveItem(ItemKind.Post);
        w.Tick(Dt, Desk());
        Assert.Single(saved.Items);
    }

    // ---- reactions ---------------------------------------------------------------------------------------------------
    [Fact]
    public void Typing_makes_it_watch_and_tap()
    {
        var s = Quiet() with { TypingReaction = true };
        var w = Spawned(s, Desk());
        Run(w, () => Desk(), 4);
        long keys = 0;
        var seen = new HashSet<string>();
        Run(w, () => Desk() with { KeyPresses = keys += 1 }, 20, () => { seen.Add(w.Companion.Animation); return seen.Contains("tap"); });
        Assert.Equal("typing", w.Companion.Action);
        Assert.Contains("tap", seen);
        Run(w, () => Desk() with { KeyPresses = keys }, 8);
        Assert.NotEqual("typing", w.Companion.Action);
    }

    [Fact]
    public void Sleeps_while_the_computer_is_not_used_and_wakes_up_after()
    {
        var w = Spawned(Quiet() with { Reactions = true }, Desk());
        Run(w, () => Desk() with { IdleSeconds = 400 }, 30, () => w.Companion.Animation.StartsWith("sleep"));
        Assert.Equal("doze", w.Companion.Action);
        Assert.StartsWith("sleep", w.Companion.Animation);
        Run(w, () => Desk() with { IdleSeconds = 0 }, 6);
        Assert.NotEqual("doze", w.Companion.Action);
    }

    [Fact]
    public void Watches_a_window_that_is_dragged()
    {
        var w = Spawned(Quiet() with { Reactions = true }, Desk());
        Run(w, () => Desk(), 3);
        int i = 0;
        Run(w, () => Desk() with { Windows = [new WindowInfo(5, new RectD(200 + i, 300, 900 + (i += 4), 700))] }, 5, () => w.Companion.Action == "watch");
        Assert.Equal("watch", w.Companion.Action);
    }

    [Fact]
    public void Peeks_over_the_edge_of_a_window()
    {
        var d = Desk(700, 680) with { Windows = [new WindowInfo(7, new RectD(300, 700, 1300, 1000))] };
        var w = Spawned(Quiet(new CompanionProfile { Temperament = Temperament.Presets["Rascal"] }), d);
        bool clipped = false;
        for (int i = 0; i < 30 * 1200 && !clipped; i++)
        {
            w.Tick(Dt, d);
            clipped = w.Companion.Action == "peekedge" && w.Companion.ClipY is not null && w.Companion.Animation == "peek";
        }
        Assert.True(clipped);
        Run(w, () => d, 10, () => w.Companion.Action != "peekedge");
        Assert.Equal((700, 7), (w.Companion.Y, w.Companion.Platform?.WindowId ?? -1));
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public void Sits_on_a_window_corner_with_the_paws_outside(bool young)
    {
        var d = Desk(700, 480) with { Windows = [new WindowInfo(7, new RectD(300, 500, 1300, 900))] };
        var w = Spawned(Quiet(new CompanionProfile { Young = young }), d);
        w.Companion.Place(800, 500, 1);
        w.Companion.Do("corner");
        Run(w, () => d, 30, () => w.Companion.Animation.StartsWith("corner_"));
        Assert.StartsWith("corner_", w.Companion.Animation);
        var set = w.Companion.Compositor.Set;
        // The corner in the frame is on the window's corner.
        double corner = w.Companion.X + w.Companion.Facing * (set.CornerX - set.Width / 2.0);
        Assert.True(Math.Abs(corner - (w.Companion.Facing > 0 ? 1300 : 300)) < 1.5, $"corner at {corner}");
    }

    [Fact]
    public void A_long_fall_opens_the_parachute_and_lands_softly()
    {
        var w = Spawned(Quiet(), Desk());
        var c = w.Companion;
        w.PointerDown(c.Id, c.X, c.Y - 40);
        for (int i = 0; i < 40; i++) w.PointerMove(c.Id, 900, 100, 0, -25, true);
        w.PointerUp(c.Id, 900, 100);
        bool opened = false;
        double fastest = 0, t = 0;
        Run(w, () => Desk(), 20, () =>
        {
            t += Dt;
            if (c.Parachuting)
            {
                opened = true;
                var chute = w.Props.Single(p => p.Kind == PropKind.Chute);
                Assert.True(chute.Y < c.Y - 40, "canopy above the companion");
                if (t > 1.5) fastest = Math.Max(fastest, c.VY);
                Assert.Equal("chute", c.Animation);
            }
            return !c.Falling;
        });
        Assert.True(opened);
        Assert.InRange(fastest, 50, 140);
        Assert.Equal(1032, c.Y);
        Assert.DoesNotContain(w.Props, p => p.Kind == PropKind.Chute);
        Assert.NotEqual("land", c.Action); // soft landing
    }

    [Fact]
    public void A_short_fall_needs_no_parachute()
    {
        var d = Desk(700, 680) with { Windows = [new WindowInfo(7, new RectD(300, 900, 1300, 1000))] };
        var w = Spawned(Quiet(), d);
        bool opened = false;
        Run(w, () => d with { Windows = [] }, 5, () => { opened |= w.Companion.Parachuting; return false; });
        Assert.False(opened);
        Assert.Equal(1032, w.Companion.Y);
    }

    [Fact]
    public void Grabbing_a_parachuting_companion_packs_the_parachute_away()
    {
        var w = new PetWorld(Quiet(), new Random(1));
        w.Tick(Dt, Desk());
        w.Spawn();
        w.Companion.FloatIn(900, -20);
        Run(w, () => Desk(), 1);
        Assert.True(w.Companion.Parachuting);
        var c = w.Companion;
        w.PointerDown(c.Id, c.X, c.Y - 40);
        for (int i = 0; i < 5; i++) w.PointerMove(c.Id, 900, 300, 5, 5, true);
        w.Tick(Dt, Desk());
        Assert.False(c.Parachuting);
        Assert.DoesNotContain(w.Props, p => p.Kind == PropKind.Chute);
    }

    [Fact]
    public void Some_own_visits_come_down_by_parachute()
    {
        var w = new PetWorld(Quiet() with { OwnVisits = true, Frequency = VisitFrequency.Often, MaxVisitMinutes = 1 }, new Random(2));
        int floated = 0;
        bool was = false;
        for (int i = 0; i < 30 * 3600 * 3 && floated == 0; i++)
        {
            w.Tick(Dt, Desk());
            if (w.Companion.Present && !was && w.Companion.Parachuting) floated++;
            was = w.Companion.Present;
        }
        Assert.True(floated > 0);
    }

    [Fact]
    public void Shows_a_bubble_for_a_strong_need()
    {
        var w = Spawned(Quiet(), Desk());
        w.Companion.Needs.Hunger = 1;
        Run(w, () => { w.Companion.Needs.Hunger = 1; return Desk(); }, 600, () => w.Props.Any(p => p.Kind == PropKind.Bubble && p.Text == "treat"));
        Assert.Contains(w.Props, p => p.Kind == PropKind.Bubble && p.Text == "treat");
        Assert.Contains(w.Sprites(), v => v.Image.Width == 34);
    }

    // ---- laser, focus, reminders -------------------------------------------------------------------------------------------
    [Fact]
    public void Laser_dot_is_chased_and_caught()
    {
        var w = Spawned(Quiet(), Desk());
        var x = 300.0;
        w.SetLaser(true);
        Run(w, () => Desk(x += .5, 1025), 60, () => w.Companion.Stats.LaserCatches > 0);
        Assert.True(w.Companion.Stats.LaserCatches > 0);
        w.SetLaser(false);
        Run(w, () => Desk(), 3);
        Assert.NotEqual("laser", w.Companion.Action);
    }

    [Fact]
    public void Focus_timer_sleeps_during_work_and_wakes_for_the_break()
    {
        var w = Spawned(Quiet() with { FocusMinutes = 5, BreakMinutes = 1 }, Desk());
        w.StartFocus();
        Run(w, () => Desk(), 60);
        Assert.Equal("focus", w.Companion.Action);
        Assert.StartsWith("sleep", w.Companion.Animation);
        Run(w, () => Desk(), 250, () => w.Focus.Phase == FocusPhase.Break);
        Assert.Equal(FocusPhase.Break, w.Focus.Phase);
        Run(w, () => Desk(), 6);
        Assert.DoesNotContain("sleep", w.Companion.Animation);
        Assert.Contains(w.Props, p => p.Kind == PropKind.Bubble && p.Text == "cup");
        Assert.Equal(1, w.Companion.Stats.FocusRounds);
        w.StopFocus();
        Assert.Equal(FocusPhase.Off, w.Focus.Phase);
    }

    [Fact]
    public void A_reminder_is_brought_as_a_note_and_read_with_a_click()
    {
        var r = new Reminder { Text = "Drink water", Hour = 12, Repeat = ReminderRepeat.Daily, Date = new DateTime(2026, 1, 1) };
        var w = new PetWorld(Quiet() with { Reminders = [r] }, new Random(1));
        Settings? saved = null;
        w.SettingsChanged += s => saved = s;
        string? rendered = null;
        w.TextRenderer = (t, _) => { rendered = t; return new PixelImage(120, 40); };
        Run(w, () => Desk(900, 1000), 6);
        Assert.True(w.Companion.Present);
        Run(w, () => Desk(900, 1000), 30, () => w.Props.Any(p => p.Kind == PropKind.Note && p.User is null));
        var note = w.Props.Single(p => p.Kind == PropKind.Note);
        Assert.Contains(w.Sprites(), v => v.Id == note.Id && v.Image.Width == 120 && v.Interactive);
        Assert.Equal("Drink water", rendered);
        Assert.Equal(new DateTime(2026, 6, 1, 12, 0, 0), saved!.Reminders[0].Done);
        w.PointerDown(note.Id, 0, 0);
        w.PointerUp(note.Id, 0, 0);
        w.Tick(Dt, Desk());
        Assert.DoesNotContain(w.Props, p => p.Kind == PropKind.Note);
        Run(w, () => Desk(900, 1000), 20);
        Assert.DoesNotContain(w.Props, p => p.Kind == PropKind.Note); // only once
    }

    // ---- several companions ----------------------------------------------------------------------------------------------
    [Fact]
    public void Several_companions_live_together_and_play()
    {
        var a = new CompanionProfile { Name = "A" };
        var b = new CompanionProfile { Name = "B", Species = Species.Dog, Coat = CoatPresets.Dog["golden"], SizePercent = 150 };
        var w = Spawned(Quiet(a, b), Desk(600, 1000));
        w.Spawn(b.Id);
        Assert.Equal(2, w.Present.Count());
        Assert.NotEqual(w.Companions[0].Id, w.Companions[1].Id);
        var sprites = w.Sprites();
        Assert.Contains(sprites, v => v.Id == w.CompanionOf(b.Id)!.Id && v.Image.Width == 240);
        var games = new HashSet<string>();
        Run(w, () => Desk(600, 1000), 1200, () =>
        {
            foreach (var c in w.Present) if (c.Action is "greet" or "tag") games.Add(c.Action);
            return games.Count == 2;
        });
        Assert.NotEmpty(games);
        w.Toggle();
        Run(w, () => Desk(600, 1000), 30, () => !w.Present.Any());
        Assert.Empty(w.Present);
    }

    [Fact]
    public void Own_visits_keep_to_the_number_together()
    {
        var p = Enumerable.Range(0, 4).Select(i => new CompanionProfile { Name = "P" + i }).ToArray();
        var w = new PetWorld(Quiet(p) with { OwnVisits = true, Frequency = VisitFrequency.Often, Together = 2, MaxVisitMinutes = 30 }, new Random(4));
        int most = 0;
        for (int i = 0; i < 30 * 3600; i++)
        {
            w.Tick(Dt, Desk());
            most = Math.Max(most, w.Present.Count());
        }
        Assert.Equal(2, most);
    }

    [Fact]
    public void Each_companion_has_its_own_bed()
    {
        var a = new CompanionProfile();
        var b = new CompanionProfile { Young = true };
        var w = Spawned(Quiet(a, b), Desk());
        w.PlaceBed(a.Id);
        w.PlaceBed(b.Id);
        w.Tick(Dt, Desk());
        Assert.NotSame(w.BedOf(w.Companions[0]), w.BedOf(w.Companions[1]));
        Assert.True(w.Settings.Profiles.All(p => p.BedPlaced));
        var widths = w.Sprites().Where(v => w.Props.Any(p => p.Id == v.Id && p.Kind == PropKind.Bed)).Select(v => v.Image.Width).ToList();
        Assert.Equal(2, widths.Count);
    }

    [Fact]
    public void Needs_and_stats_are_saved_and_loaded()
    {
        var w = Spawned(Quiet(), Desk());
        w.Companion.Stats.Treats = 3;
        w.Companion.Needs.Hunger = .2;
        var t = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var saved = w.Save(t);
        var w2 = new PetWorld(w.Settings, new Random(2));
        w2.Load(saved, t.AddHours(6));
        Assert.Equal(3, w2.Companion.Stats.Treats);
        Assert.InRange(w2.Companion.Needs.Hunger, .2, .7);
        Assert.True(w2.Companion.Needs.Hunger > .2);
    }

    [Fact]
    public void Wears_the_hat_of_the_season()
    {
        var d = Desk() with { LocalTime = new DateTime(2026, 12, 20, 12, 0, 0) };
        var w = Spawned(Quiet(new CompanionProfile { AddOns = ["seasonal"] }), d);
        Assert.Contains("santahat", w.Companion.Compositor.Profile.AddOns);
        w.Apply(w.Settings.WithProfile(w.Settings.Active with { AddOns = [] }));
        Assert.DoesNotContain("santahat", w.Companion.Compositor.Profile.AddOns);
        w.Apply(w.Settings.WithProfile(w.Settings.Active with { AddOns = ["seasonal"] }));
        w.Tick(Dt, Desk() with { LocalTime = new DateTime(2026, 6, 1, 12, 0, 0) });
        Assert.Empty(w.Companion.Compositor.Profile.AddOns);
    }
}
