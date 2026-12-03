using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Tests;

public class ProfileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dc").FullName;
    private SettingsStore Store => new(Path.Combine(_dir, "sub", "settings.json"));
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Round_trip()
    {
        var p = new CompanionProfile { Name = "Rex", Species = Species.Dog, Young = true, Ears = EarType.Pointed, Coat = CoatPresets.Dog["merle"], AddOns = ["bell", "glasses"], SizePercent = 175, Temperament = Temperament.Presets["Rascal"], BedPlaced = true, BedX = 12.5 };
        var s = new Settings { Profiles = [new CompanionProfile(), p], ActiveProfile = p.Id, Frequency = VisitFrequency.Often, Items = [new(ItemKind.Post, 3, 4)],
            Reminders = [new Reminder { Text = "Tea", Hour = 16, Repeat = ReminderRepeat.Weekdays }] }.Sanitized();
        Store.Save(s);
        var r = Store.Load();
        Assert.Equal(p.Id, r.Active.Id);
        Assert.Equal(s.Active.Coat, r.Active.Coat);
        Assert.Equal(s.Active.AddOns, r.Active.AddOns);
        Assert.Equal((175, EarType.Pointed, 12.5), (r.Active.SizePercent, r.Active.Ears, r.Active.BedX));
        Assert.Equal(s.Items, r.Items);
        Assert.Equal(s.Reminders, r.Reminders);
        Assert.Equal(s.Active.Temperament, r.Active.Temperament);
    }

    [Fact]
    public void Bed_of_version_0_1_moves_to_the_active_profile()
    {
        File.WriteAllText(Path.Combine(_dir, "old.json"), """{ "Profiles": [ { "Id": "a" }, { "Id": "b" } ], "ActiveProfile": "b", "BedPlaced": true, "BedX": 300, "BedY": 900 }""");
        var s = new SettingsStore(Path.Combine(_dir, "old.json")).Load();
        Assert.Equal((false, true, 300.0), (s.Profiles[0].BedPlaced, s.Profiles[1].BedPlaced, s.Profiles[1].BedX));
        Assert.False(s.BedPlaced);
    }

    [Fact]
    public void State_round_trip()
    {
        var st = new SavedState { SavedUtc = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc) };
        st.Companions["a"] = new CompanionState { Needs = new() { Hunger = .9 }, Stats = new() { Treats = 7, Walked = 1234.5 } };
        Store.SaveState(st);
        var r = Store.LoadState();
        Assert.Equal((7, 1234.5, .9), (r.Companions["a"].Stats.Treats, r.Companions["a"].Stats.Walked, r.Companions["a"].Needs.Hunger));
        File.WriteAllText(Store.StatePath, "[");
        Assert.Empty(Store.LoadState().Companions);
    }

    [Fact]
    public void Needs_grow_only_moderately_while_away()
    {
        var n = new DeskCompanion.Core.Behaviour.Needs { Hunger = .1, Boredom = .9, Rest = .8 };
        n.CatchUp(14 * 86400, new Temperament());
        Assert.Equal(.7, n.Hunger, 3);
        Assert.Equal(.9, n.Boredom, 3); // never lower than before
        Assert.Equal(0, n.Rest, 3);
    }

    [Theory]
    [InlineData(2026, 12, 24, "santahat"), InlineData(2027, 1, 3, "santahat"), InlineData(2027, 1, 7, null), InlineData(2026, 10, 31, "pumpkin"), InlineData(2026, 10, 19, null), InlineData(2026, 7, 1, null)]
    public void Seasonal_hat(int y, int m, int d, string? hat) => Assert.Equal(hat, Season.HatFor(new DateTime(y, m, d)));

    [Fact]
    public void Seasonal_hat_only_when_chosen()
    {
        var day = new DateTime(2026, 12, 24);
        Assert.Equal(["bell", "santahat"], new CompanionProfile { AddOns = ["bell", "seasonal"] }.InSeason(day).AddOns);
        Assert.Equal(["bell"], new CompanionProfile { AddOns = ["bell", "seasonal"] }.InSeason(new DateTime(2026, 7, 1)).AddOns);
        Assert.Equal(["bell"], new CompanionProfile { AddOns = ["bell"] }.InSeason(day).AddOns); // "None" means no hat
        Assert.Equal(["tophat"], new CompanionProfile { AddOns = ["tophat"] }.InSeason(day).AddOns);
        Assert.Equal(["seasonal"], new CompanionProfile { AddOns = ["seasonal"] }.Sanitized().AddOns);
    }

    [Theory]
    // now, repeat, hour, expected due (hour of today), first day
    [InlineData("2026-12-02 09:30", ReminderRepeat.Daily, 9, "2026-12-02 09:00")]
    [InlineData("2026-12-02 08:59", ReminderRepeat.Daily, 9, null)]
    [InlineData("2026-12-02 12:30", ReminderRepeat.Daily, 9, null)]          // more than two hours late
    [InlineData("2026-12-05 09:10", ReminderRepeat.Weekdays, 9, null)]       // Saturday
    [InlineData("2026-12-07 09:10", ReminderRepeat.Weekdays, 9, "2026-12-07 09:00")]
    [InlineData("2026-12-09 09:10", ReminderRepeat.Weekly, 9, "2026-12-09 09:00")]  // same weekday as the first day
    [InlineData("2026-12-08 09:10", ReminderRepeat.Weekly, 9, null)]
    [InlineData("2026-12-03 18:00", ReminderRepeat.Once, 9, "2026-12-02 09:00")]    // a single reminder is always shown
    public void Reminder_due(string now, ReminderRepeat repeat, int hour, string? due)
    {
        var r = new Reminder { Text = "x", Hour = hour, Repeat = repeat, Date = new DateTime(2026, 12, 2) };
        var t = DateTime.Parse(now, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(due is null ? null : DateTime.Parse(due, System.Globalization.CultureInfo.InvariantCulture), r.Due(t));
        if (r.Due(t) is { } d)
        {
            var shown = r.Shown(d);
            Assert.Null(shown.Due(t.AddMinutes(1)));
            Assert.Equal(repeat != ReminderRepeat.Once, shown.Enabled);
        }
    }

    [Fact]
    public void Default_size_is_100_percent() => Assert.Equal(100, new Settings().Sanitized().Active.SizePercent);

    [Fact]
    public void Damaged_file_is_kept_and_defaults_are_used()
    {
        Store.Save(new Settings().Sanitized());
        File.WriteAllText(Store.Path, "{ not json");
        Assert.Single(Store.Load().Profiles);
        Assert.Equal("{ not json", File.ReadAllText(Store.Path + ".damaged"));
    }

    [Fact]
    public void Bad_values_are_repaired()
    {
        var p = new CompanionProfile { Name = " ", Coat = new Coat { Kind = CoatKind.Merle, Base = "red" }, EyeLeft = "#12", AddOns = ["bell", "bandana", "nonsense", "tophat"], SizePercent = 9999, Temperament = new(double.NaN, 5) }.Sanitized();
        Assert.Equal(CoatKind.Solid, p.Coat.Kind);   // merle is a dog coat
        Assert.Equal(400, p.SizePercent);
        Assert.Equal(["bell", "tophat"], p.AddOns);
        Assert.Equal((.5, 1.0), (p.Temperament.Energy, p.Temperament.Affection));
        Assert.Equal('#', p.EyeLeft[0]);
        Assert.NotEqual(" ", p.Name);
    }

    [Fact]
    public void Import_rejects_other_text_and_makes_a_new_id()
    {
        var p = new CompanionProfile { Name = "Pip" };
        var q = SettingsStore.Import(SettingsStore.Export(p))!;
        Assert.Equal("Pip", q.Name);
        Assert.NotEqual(p.Id, q.Id);
        Assert.Null(SettingsStore.Import("hello"));
        Assert.Null(SettingsStore.Import("{\"Coat\": 3}"));
    }

    [Theory]
    [InlineData(22, 7, 23, true), InlineData(22, 7, 3, true), InlineData(22, 7, 7, false), InlineData(22, 7, 12, false), InlineData(9, 17, 12, true), InlineData(9, 17, 17, false), InlineData(5, 5, 5, false)]
    public void Quiet_hours(int from, int to, int hour, bool quiet) =>
        Assert.Equal(quiet, new Settings { QuietHours = true, QuietFromHour = from, QuietToHour = to }.IsQuietHour(hour));
}

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Shift+C", "Ctrl+Alt+Shift+C"), InlineData("cmd + option+f5", "Alt+Meta+F5"), InlineData("win+1", "Meta+1")]
    [InlineData("Shift+C", null), InlineData("C", null), InlineData("", null), InlineData("Ctrl+C+D", null), InlineData("Ctrl+F13", null), InlineData("Ctrl+Space", null)]
    public void Parse(string text, string? expected) => Assert.Equal(expected, DeskCompanion.Core.World.Hotkey.Parse(text)?.ToString());
}

public class BreedTests
{
    [Fact]
    public void Every_pattern_of_a_breed_shows_against_the_base_colour()
    {
        foreach (var b in Breeds.All)
        {
            Assert.Equal(b.Kinds.Distinct(), b.Kinds);
            foreach (var c in b.Coats)
            {
                Assert.Contains(c.Kind, CoatPresets.KindsFor(b.Species));
                foreach (var n in CoatPresets.ColoursOf(c.Kind).Where(n => n != "Base"))
                    Assert.NotEqual(c.Base, n switch { "Pattern" => c.Pattern, "Second" => c.Second, "White" => c.White, _ => c.Belly });
            }
        }
        foreach (var s in Enum.GetValues<Species>()) Assert.Equal(CoatPresets.KindsFor(s).Order(), Breeds.Mixed(s).Kinds.Order());
    }

    [Fact]
    public void Breed_is_found_for_old_profiles_and_kept_when_valid()
    {
        Assert.Equal("Domestic cat", new CompanionProfile().Sanitized().Breed);
        Assert.Equal("Dalmatian", new CompanionProfile { Species = Species.Dog, Coat = CoatPresets.Dog["spotted"] }.Sanitized().Breed);
        Assert.Equal("Mixed (all patterns)", new CompanionProfile { Coat = new Coat { Kind = CoatKind.Calico, Base = "#123456" } }.Sanitized().Breed);
        var siamese = Breeds.For(Species.Cat).Single(b => b.Name == "Siamese");
        Assert.Equal("Siamese", new CompanionProfile { Breed = "Siamese", Coat = siamese.Coats[0] with { Base = "#ffffff" } }.Sanitized().Breed);
        // a pattern that the named breed does not have: the coat stays, the breed becomes mixed
        Assert.Equal("Mixed (all patterns)", new CompanionProfile { Breed = "Siamese", Coat = new Coat { Kind = CoatKind.Tortoiseshell, Base = "#101010" } }.Sanitized().Breed);
    }
}
