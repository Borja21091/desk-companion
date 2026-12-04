using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.Updates;
using DeskCompanion.Core.World;

namespace DeskCompanion;

/// <summary>Profiles, all options, and a live preview. Every change applies at once.</summary>
public sealed class SettingsWindow : Window
{
    private readonly App _app;
    private readonly Image _preview = new() { Width = 320, Height = 320, Stretch = Stretch.Fill };
    private readonly ComboBox _animation;
    private readonly List<string> _names;
    private readonly ListBox _list = new() { MinHeight = 120 };
    private readonly TabControl _tabs = new();
    private readonly TextBlock _warning = new() { Foreground = Brushes.OrangeRed, TextWrapping = TextWrapping.Wrap, Margin = new(8, 4) };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly DateTime _start = DateTime.UtcNow;
    private Compositor _compositor;
    private (string, int) _shown;
    private bool _building;

    private Settings S => _app.World.Settings;
    private CompanionProfile P => S.Active;

    public SettingsWindow(App app)
    {
        _app = app;
        _compositor = new Compositor(P);
        Title = "Desk Companion";
        Width = 1000;
        Height = 680;
        MinWidth = 760;
        MinHeight = 520;
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DeskCompanion/Assets/app.ico")));
        RenderOptions.SetBitmapInterpolationMode(_preview, BitmapInterpolationMode.None);

        _names = [.. SpriteSet.Get("cat").Animations.Keys];
        _animation = Choice([.. _names], _names.IndexOf("idle"), _ => { }, i => Thumbs.Body(P, _names[i]));
        _animation.HorizontalAlignment = HorizontalAlignment.Stretch;
        _tabs.SelectionChanged += (_, _) =>
        {
            if (!_building && _tabs.SelectedItem is TabItem { Header: "Stats" } t) t.Content = Tab("Stats", StatsTab()).Content;
        };
        _list.SelectionChanged += (_, _) =>
        {
            if (!_building && _list.SelectedIndex >= 0 && S.Profiles[_list.SelectedIndex].Id != S.ActiveProfile)
                Apply(S with { ActiveProfile = S.Profiles[_list.SelectedIndex].Id }, true);
        };

        var left = new StackPanel { Spacing = 8, Margin = new(12), Width = 330 };
        left.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#6d8a9c")), CornerRadius = new(8), Child = _preview, HorizontalAlignment = HorizontalAlignment.Center });
        left.Children.Add(Row("Preview", _animation));
        left.Children.Add(_list);
        var buttons = new WrapPanel();
        foreach (var (text, act) in new (string, Action)[] { ("Call or send away", () => _app.World.Toggle(P.Id)), ("New cat", () => Add(Species.Cat)), ("New dog", () => Add(Species.Dog)), ("Duplicate", Duplicate), ("Delete", Delete), ("Import...", Import), ("Export...", Export) })
        {
            var b = new Button { Content = text, Margin = new(0, 0, 6, 6) };
            b.Click += (_, _) => act();
            buttons.Children.Add(b);
        }
        left.Children.Add(buttons);

        var root = new DockPanel();
        DockPanel.SetDock(_warning, Dock.Bottom);
        root.Children.Add(_warning);
        var leftScroll = new ScrollViewer { Content = left };
        DockPanel.SetDock(leftScroll, Dock.Left);
        root.Children.Add(leftScroll);
        root.Children.Add(_tabs);
        Content = root;
        Refresh();
        _timer.Tick += (_, _) => Animate();
        _timer.Start();
        Closed += (_, _) => { _timer.Stop(); if (_aboutShow is not null) _app.UpdateChanged -= _aboutShow; };
    }

    private void Animate()
    {
        string name = _animation.SelectedIndex >= 0 ? _names[_animation.SelectedIndex] : "idle";
        var a = _compositor.Set.Animations[name];
        double ms = (DateTime.UtcNow - _start).TotalMilliseconds;
        int total = a.Loop ? a.Frames : a.Frames + Math.Max(2, 700 / a.Ms);
        int f = Math.Min((int)(ms / a.Ms) % total, a.Frames - 1);
        if (_shown == (name, f) && _preview.Source is not null) return;
        _shown = (name, f);
        bool bed = name.StartsWith("bed_") || name.StartsWith("sleep") || name == "wake";
        var old = _preview.Source as IDisposable;
        _preview.Source = Bitmaps.From(_compositor.Get(name, f, false, bed ? Furniture.Bed : Furniture.None, 100));
        old?.Dispose();
    }

    private void Apply(Settings s, bool rebuild = false)
    {
        if (_building) return;
        _app.Change(s);
        if (rebuild) Refresh();
        else
        {
            _compositor = new Compositor(P);
            _shown = default;
            _warning.Text = _app.Warning;
        }
    }

    private void Set(Func<CompanionProfile, CompanionProfile> change, bool rebuild = false) => Apply(S.WithProfile(change(P)), rebuild);

    /// <summary>Rebuilds all controls from the settings, keeping the open tab.</summary>
    public void Refresh()
    {
        _building = true;
        int tab = Math.Max(0, _tabs.SelectedIndex);
        _compositor = new Compositor(P);
        _shown = default;
        _list.ItemsSource = S.Profiles.Select(p => $"{p.Name}  ({Kind(p)})").ToList();
        _list.SelectedIndex = S.Profiles.FindIndex(p => p.Id == S.ActiveProfile);
        _tabs.ItemsSource = new[] { Tab("Look", Look()), Tab("Add-ons", AddOns()), Tab("Temperament", TemperamentTab()), Tab("Behaviour", Behaviour()), Tab("Reminders", Reminders()), Tab("Stats", StatsTab()), Tab("About", About()) };
        _tabs.SelectedIndex = tab;
        _warning.Text = _app.Warning;
        _building = false;
    }

    private static string Kind(CompanionProfile p) => (p.Species, p.Young) switch
    {
        (Species.Cat, false) => "cat", (Species.Cat, true) => "kitten", (_, false) => "dog", _ => "puppy",
    };

    // ---- tabs ------------------------------------------------------------------------------------------------------------
    private StackPanel Look()
    {
        var p = new StackPanel { Spacing = 8 };
        var name = new TextBox { Text = P.Name, MaxLength = 40 };
        name.LostFocus += (_, _) => { if (name.Text != P.Name) Set(q => q with { Name = name.Text ?? "" }, true); };
        p.Children.Add(Row("Name", name));
        p.Children.Add(Check("Comes to visit on its own", P.Visits, v => Set(q => q with { Visits = v })));
        p.Children.Add(Row("Species", Choice(Enum.GetValues<Species>(), P.Species, v => Set(q => WithSpecies(q, v), true), v => Thumbs.Body(WithSpecies(P, v)))));
        p.Children.Add(Row("Age", Choice(["Adult", P.Species == Species.Cat ? "Kitten" : "Puppy"], P.Young ? 1 : 0, i => Set(q => q with { Young = i == 1 }, true), i => Thumbs.Body(P with { Young = i == 1 }))));
        if (P.Species == Species.Dog) p.Children.Add(Row("Ears", Choice(Enum.GetValues<EarType>(), P.Ears, v => Set(q => q with { Ears = v }), v => Thumbs.Head(P with { Ears = v, AddOns = [] }, -4))));
        p.Children.Add(Row("Size", Slide(50, 400, 25, P.SizePercent, v => $"{v / 100:0.##}x", v => Set(q => q with { SizePercent = (int)v }))));
        p.Children.Add(Note("Whole sizes (1x, 2x, 3x, 4x) are the sharpest."));
        var breeds = Breeds.For(P.Species);
        var breed = Breeds.Of(P);
        p.Children.Add(Row("Breed", Choice([.. breeds.Select(b => b.Name)], breeds.ToList().IndexOf(breed),
            i => Set(q => q with { Breed = breeds[i].Name, Coat = breeds[i].Coats[0] }, true), i => Thumbs.Body(P with { Breed = breeds[i].Name, Coat = breeds[i].Coats[0] }))));
        var kinds = breed.Kinds.ToList();
        // A pattern brings the colours that suit it in this breed; the colours below can then be changed.
        p.Children.Add(Row("Coat pattern", Choice([.. kinds.Select(k => k == CoatKind.Light ? "Light underside" : Words(k.ToString()))], kinds.IndexOf(P.Coat.Kind),
            i => Set(q => q with { Coat = breed.CoatFor(kinds[i]) }, true), i => Thumbs.Body(P with { Coat = breed.CoatFor(kinds[i]) }))));
        foreach (var c in CoatPresets.ColoursOf(P.Coat.Kind))
            p.Children.Add(c switch
            {
                "Base" => Colour("Base colour", P.Coat.Base, v => Set(q => q with { Coat = q.Coat with { Base = v } })),
                "Pattern" => Colour("Pattern colour", P.Coat.Pattern, v => Set(q => q with { Coat = q.Coat with { Pattern = v } })),
                "Second" => Colour("Second colour", P.Coat.Second, v => Set(q => q with { Coat = q.Coat with { Second = v } })),
                "White" => Colour("White colour", P.Coat.White, v => Set(q => q with { Coat = q.Coat with { White = v } })),
                _ => Colour("Light colour", P.Coat.Belly, v => Set(q => q with { Coat = q.Coat with { Belly = v } })),
            });
        p.Children.Add(Colour("Left eye", P.EyeLeft, v => Set(q => q with { EyeLeft = v })));
        p.Children.Add(Colour("Right eye", P.EyeRight, v => Set(q => q with { EyeRight = v })));
        p.Children.Add(Row("Bed", Choice(Enum.GetValues<BedStyle>(), P.Bed, v => Set(q => q with { Bed = v }), v => Thumbs.Bed(P, v))));
        p.Children.Add(Colour("Bed colour", P.BedColourA, v => Set(q => q with { BedColourA = v })));
        p.Children.Add(Colour("Cloth colour", P.BedColourB, v => Set(q => q with { BedColourB = v })));
        return p;
    }

    private static CompanionProfile WithSpecies(CompanionProfile p, Species s) => p.Species == s ? p : p with
    {
        Species = s, Breed = Breeds.For(s)[0].Name, Coat = Breeds.For(s)[0].Coats[0], EyeLeft = s == Species.Cat ? "#7fbf3f" : "#8a5a2c", EyeRight = s == Species.Cat ? "#7fbf3f" : "#8a5a2c",
    };

    private StackPanel AddOns()
    {
        var p = new StackPanel { Spacing = 8 };
        string[] titles = ["Neck", "Eyes", "Head"];
        for (int g = 0; g < titles.Length; g++)
        {
            var group = CompanionProfile.AddOnGroups[g];
            double down = new[] { 20.0, 0, -12 }[g]; // neck, eyes, head
            p.Children.Add(Row(titles[g], Choice(["None", .. group.Select(AddOnName)], Array.FindIndex(group, P.AddOns.Contains) + 1,
                i => Set(q => q with { AddOns = [.. q.AddOns.Where(a => !group.Contains(a)), .. i > 0 ? new[] { group[i - 1] } : []] }),
                i => Thumbs.Head(P with { AddOns = [.. P.AddOns.Where(a => !group.Contains(a)), .. i > 0 ? new[] { group[i - 1] } : []] }, down))));
        }
        p.Children.Add(Colour("Main colour", P.AddOnColourA, v => Set(q => q with { AddOnColourA = v })));
        p.Children.Add(Colour("Detail colour", P.AddOnColourB, v => Set(q => q with { AddOnColourB = v })));
        p.Children.Add(Colour("Lens colour", P.LensColour, v => Set(q => q with { LensColour = v })));
        p.Children.Add(Note("Santa hat and pumpkin keep their own colours."));
        return p;
    }

    private static string AddOnName(string a) => a switch
    {
        "bell" => "Collar with bell", "tag" => "Collar with tag", "bowtie" => "Bow tie", "partyhat" => "Party hat", "tophat" => "Top hat", "santahat" => "Santa hat", CompanionProfile.Seasonal => "Seasonal (Santa hat, pumpkin)", _ => char.ToUpper(a[0]) + a[1..],
    };

    private StackPanel TemperamentTab()
    {
        var p = new StackPanel { Spacing = 8 };
        var presets = Temperament.Presets;
        p.Children.Add(Row("Preset", Choice([.. presets.Keys], presets.Values.ToList().IndexOf(P.Temperament), i => Set(q => q with { Temperament = presets.Values.ElementAt(i) }, true),
            i => Thumbs.Body(P, Mood(presets.Keys.ElementAt(i)).Animation, Mood(presets.Keys.ElementAt(i)).Frame))));
        void Trait(string text, double v, Func<Temperament, double, Temperament> set) =>
            p.Children.Add(Row(text, Slide(0, 1, .05, v, x => $"{x:0%}", x => Set(q => q with { Temperament = set(q.Temperament, x) }))));
        var t = P.Temperament;
        Trait("Energy", t.Energy, (q, v) => q with { Energy = v });
        Trait("Affection", t.Affection, (q, v) => q with { Affection = v });
        Trait("Curiosity", t.Curiosity, (q, v) => q with { Curiosity = v });
        Trait("Mischief", t.Mischief, (q, v) => q with { Mischief = v });
        Trait("Boldness", t.Boldness, (q, v) => q with { Boldness = v });
        return p;
    }

    /// <summary>A pose that shows a temperament.</summary>
    private static (string Animation, int Frame) Mood(string preset) => preset switch
    {
        "Lazy" => ("sleep", 0), "Cuddly" => ("petted", 2), "Playful" => ("play", 3), "Shy" => ("loaf", 0), "Rascal" => ("pounce", 2), _ => ("idle", 0),
    };

    private StackPanel Behaviour()
    {
        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(Check("Comes on its own", S.OwnVisits, v => Apply(S with { OwnVisits = v })));
        p.Children.Add(Row("How often", Choice(Enum.GetValues<VisitFrequency>(), S.Frequency, v => Apply(S with { Frequency = v }))));
        p.Children.Add(Row("At the same time", Slide(1, 4, 1, S.Together, v => $"up to {v:0}", v => Apply(S with { Together = (int)v }))));
        p.Children.Add(Note("How many companions may come on their own at once. You can call more."));
        p.Children.Add(Row("Longest visit", Slide(0, 120, 5, S.MaxVisitMinutes, v => v == 0 ? "until sent away" : $"{v:0} min", v => Apply(S with { MaxVisitMinutes = (int)v }))));
        p.Children.Add(Check("Walks on window tops", S.WindowTops, v => Apply(S with { WindowTops = v })));
        p.Children.Add(Check("Plays with the cursor", S.CursorPlay, v => Apply(S with { CursorPlay = v })));
        p.Children.Add(Check("Shows mood bubbles", S.Bubbles, v => Apply(S with { Bubbles = v })));
        p.Children.Add(Check("Follows the time of day (lively mornings, sleepy nights)", S.TimeOfDay, v => Apply(S with { TimeOfDay = v })));
        p.Children.Add(Check("Watches moving windows and naps while the computer is not in use", S.Reactions, v => Apply(S with { Reactions = v })));
        p.Children.Add(Check("Reacts to typing", S.TypingReaction, v => Apply(S with { TypingReaction = v })));
        p.Children.Add(Note("Only how fast you type is used, never which keys."));
        p.Children.Add(Row("Focus: work", Slide(5, 90, 5, S.FocusMinutes, v => $"{v:0} min", v => Apply(S with { FocusMinutes = (int)v }))));
        p.Children.Add(Row("Focus: break", Slide(1, 30, 1, S.BreakMinutes, v => $"{v:0} min", v => Apply(S with { BreakMinutes = (int)v }))));
        p.Children.Add(Check("Ghost: all clicks go through the companion", S.ClickThrough, v => Apply(S with { ClickThrough = v })));
        p.Children.Add(Check("Hides during fullscreen apps and presentations", S.HideInFullscreen, v => Apply(S with { HideInFullscreen = v })));
        p.Children.Add(Check("Quiet hours", S.QuietHours, v => Apply(S with { QuietHours = v })));
        string[] hours = [.. Enumerable.Range(0, 24).Select(h => $"{h:00}:00")];
        p.Children.Add(Row("Quiet from", Choice(hours, S.QuietFromHour, i => Apply(S with { QuietFromHour = i }))));
        p.Children.Add(Row("Quiet until", Choice(hours, S.QuietToHour, i => Apply(S with { QuietToHour = i }))));
        var key = new TextBox { Text = S.Hotkey };
        key.LostFocus += (_, _) => { if (key.Text != S.Hotkey) Apply(S with { Hotkey = key.Text ?? "" }); };
        p.Children.Add(Row("Hotkey", key));
        p.Children.Add(Note("Calls the companion or sends it away. Empty: no hotkey."));
        p.Children.Add(Check("Start with the computer", S.StartWithSystem, v => Apply(S with { StartWithSystem = v })));
        return p;
    }

    private StackPanel Reminders()
    {
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(new TextBlock { Text = "A companion brings each reminder as a note. Click the note to close it.", TextWrapping = TextWrapping.Wrap, FontSize = 14 });
        string[] repeats = ["Once", "Every day", "Weekdays", "Every week"];
        string[] hours = [.. Enumerable.Range(0, 24).Select(h => $"{h:00}")];
        string[] minutes = [.. Enumerable.Range(0, 12).Select(m => $"{m * 5:00}")];
        foreach (var r in S.Reminders)
        {
            string id = r.Id;
            void Edit(Func<Reminder, Reminder> f) // a changed time or day may be due again today
            {
                var now = S.Reminders.FirstOrDefault(q => q.Id == id);
                if (now is null || f(now) == now) return;
                Apply(S with { Reminders = [.. S.Reminders.Select(q => q.Id == id ? f(q) with { Done = default } : q)] });
            }
            var text = new TextBox { Text = r.Text, MaxLength = 200, PlaceholderText = "What to remember" };
            text.LostFocus += (_, _) => { if (text.Text != r.Text) Edit(q => q with { Text = text.Text ?? "" }); };
            var time = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            time.Children.Add(Choice(hours, r.Hour, i => Edit(q => q with { Hour = i })));
            time.Children.Add(new TextBlock { Text = ":", VerticalAlignment = VerticalAlignment.Center });
            time.Children.Add(Choice(minutes, Math.Min(11, r.Minute / 5), i => Edit(q => q with { Minute = i * 5 })));
            foreach (var c in time.Children.OfType<ComboBox>()) c.MinWidth = 70;
            var date = new CalendarDatePicker { SelectedDate = r.Date == default ? DateTime.Today : r.Date };
            date.SelectedDateChanged += (_, _) => { if (!_building && date.SelectedDate is { } d && d.Date != r.Date.Date) Edit(q => q with { Date = d.Date }); };
            var remove = new Button { Content = "Delete" };
            remove.Click += (_, _) => Apply(S with { Reminders = [.. S.Reminders.Where(q => q.Id != id)] }, true);
            var box = new StackPanel { Spacing = 4 };
            box.Children.Add(text);
            box.Children.Add(Row("Time", time));
            box.Children.Add(Row("Repeat", Choice(repeats, (int)r.Repeat, i => Edit(q => q with { Repeat = (ReminderRepeat)i }))));
            box.Children.Add(Row(r.Repeat == ReminderRepeat.Once ? "Day" : "From", date));
            var bottom = new DockPanel();
            var on = Check("On", r.Enabled, v => Edit(q => q with { Enabled = v }));
            DockPanel.SetDock(remove, Dock.Right);
            bottom.Children.Add(remove);
            bottom.Children.Add(on);
            box.Children.Add(bottom);
            p.Children.Add(new Border { BorderBrush = Brushes.Gray, BorderThickness = new(1), CornerRadius = new(6), Padding = new(8), Child = box });
        }
        var add = new Button { Content = "Add reminder" };
        add.Click += (_, _) => Apply(S with { Reminders = [.. S.Reminders, new Reminder { Date = DateTime.Today, Hour = Math.Min(23, DateTime.Now.Hour + 1) }] }, true);
        p.Children.Add(add);
        return p;
    }

    private Action? _aboutShow;

    private StackPanel About()
    {
        var p = new StackPanel { Spacing = 10 };
        var u = _app.Updater;
        p.Children.Add(new TextBlock { Text = $"Desk Companion {u.Current.ToString(3)}", FontSize = 18, FontWeight = FontWeight.SemiBold });
        var link = new Button { Content = "github.com/" + Release.Owner + "/" + Release.Repository };
        link.Click += (_, _) => Updates.Open($"https://github.com/{Release.Owner}/{Release.Repository}");
        p.Children.Add(link);
        int mode = !S.CheckUpdates ? 2 : S.AutoInstall ? 0 : 1;
        p.Children.Add(Row("Updates", Choice(["Install automatically", "Ask before installing", "Don't check"], mode,
            i => Apply(S with { CheckUpdates = i < 2, AutoInstall = i == 0 }))));
        p.Children.Add(Plain(u.Kind == UpdateKind.NotifyOnly
            ? "This copy cannot update itself (portable or not installed): a new version is announced, and the button opens the download page."
            : "Checks GitHub once a day; only the latest version number is asked for, nothing about you or this computer is sent. " +
              "Automatic updates install while no companion is out, and the app starts again by itself."));
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        var notes = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Opacity = .85 };
        var buttons = new WrapPanel();
        var check = new Button { Content = "Check now", Margin = new(0, 0, 6, 6) };
        var update = new Button { Content = "Update now", Margin = new(0, 0, 6, 6) };
        var skip = new Button { Content = "Skip this version", Margin = new(0, 0, 6, 6) };
        check.Click += (_, _) => _app.CheckForUpdates();
        update.Click += (_, _) => _app.UpdateNow();
        skip.Click += (_, _) => _app.SkipVersion();
        buttons.Children.Add(check);
        buttons.Children.Add(update);
        buttons.Children.Add(skip);
        void Show()
        {
            var r = u.Latest;
            string v = r?.Version.ToString(3) ?? "";
            status.Text = u.State switch
            {
                UpdateState.Checking => "Checking...",
                UpdateState.Downloading => $"Downloading {v}: {u.Progress:0%}",
                UpdateState.Ready => $"Version {v} is downloaded and checked.",
                UpdateState.Available => u.Kind == UpdateKind.NotifyOnly ? $"Version {v} is out. This copy cannot update itself; the button opens the download page." : $"Version {v} is out.",
                UpdateState.Failed => u.Error ?? "The check failed.",
                _ when u.LastCheckUtc != default => "This is the latest version.",
                _ => "",
            };
            bool newer = u.State is UpdateState.Available or UpdateState.Ready;
            update.IsVisible = skip.IsVisible = newer;
            update.Content = u.Kind == UpdateKind.NotifyOnly ? "Open download page" : $"Update to {v}";
            skip.IsEnabled = newer && S.SkippedVersion != v;
            check.IsEnabled = u.State is not (UpdateState.Checking or UpdateState.Downloading);
            notes.Text = newer && r is not null ? r.Notes : "";
        }
        Show();
        if (_aboutShow is not null) _app.UpdateChanged -= _aboutShow; // the tab is rebuilt with every refresh
        _app.UpdateChanged += _aboutShow = Show;
        p.Children.Add(buttons);
        p.Children.Add(status);
        p.Children.Add(notes);
        p.Children.Add(Plain("Settings and statistics are kept on this computer: " + Path.GetDirectoryName(SettingsStore.DefaultPath)));
        return p;
    }

    private StackPanel StatsTab()
    {
        var p = new StackPanel { Spacing = 6 };
        var c = _app.World.CompanionOf(P.Id);
        if (c is null) return p;
        var st = c.Stats;
        static string Time(double s) => s < 3600 ? $"{s / 60:0} min" : $"{s / 3600:0.#} h";
        var rows = new (string, string)[]
        {
            ("Together since", st.FirstDay == default ? "today" : st.FirstDay.ToString("d")), ("Days together", $"{st.DaysTogether}"), ("Visits", $"{st.Visits}"),
            ("Time on the desktop", Time(st.PresentSeconds)), ("Naps", $"{st.Naps}"), ("Time asleep", Time(st.SleepSeconds)), ("Treats eaten", $"{st.Treats}"),
            ("Times petted", $"{st.Pets}"), ("Pounces", $"{st.Pounces}"), ("Ball hits", $"{st.BallHits}"), ("Balls brought back", $"{st.Fetches}"), ("Tricks", $"{st.Tricks}"),
            ("Laser dots caught", $"{st.LaserCatches}"), ("Windows climbed", $"{st.Climbs}"), ("Games with friends", $"{st.Games}"), ("Notes brought", $"{st.Notes}"),
            ("Focus rounds", $"{st.FocusRounds}"), ("Distance walked", $"{st.Walked / 1000:0.0} k pixels"),
        };
        p.Children.Add(new TextBlock { Text = P.Name, FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new(0, 0, 0, 6) });
        foreach (var (name, value) in rows) p.Children.Add(Row(name, new TextBlock { Text = value, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }));
        p.Children.Add(Note("Updated when this tab opens."));
        return p;
    }

    // ---- profiles ----------------------------------------------------------------------------------------------------------
    private void Add(Species s)
    {
        string[] names = ["Miso", "Pip", "Luna", "Nube", "Coco", "Toby", "Rex", "Mochi"];
        var p = WithSpecies(new CompanionProfile(), s) with { Name = names.FirstOrDefault(n => S.Profiles.All(q => q.Name != n)) ?? "New" };
        Apply(S with { Profiles = [.. S.Profiles, p], ActiveProfile = p.Id }, true);
    }

    private void Duplicate()
    {
        var p = P with { Id = Guid.NewGuid().ToString("N"), Name = P.Name + " 2" };
        Apply(S with { Profiles = [.. S.Profiles, p], ActiveProfile = p.Id }, true);
    }

    private void Delete()
    {
        if (S.Profiles.Count < 2) return;
        Apply(S with { Profiles = [.. S.Profiles.Where(q => q.Id != P.Id)], ActiveProfile = "" }, true);
    }

    private static readonly FilePickerFileType JsonFile = new("Companion") { Patterns = ["*.json"], AppleUniformTypeIdentifiers = ["public.json"], MimeTypes = ["application/json"] };

    private async void Export()
    {
        try
        {
            var f = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = P.Name + ".json", FileTypeChoices = [JsonFile] });
            if (f is null) return;
            await using var s = await f.OpenWriteAsync();
            await using var w = new StreamWriter(s);
            await w.WriteAsync(SettingsStore.Export(P));
        }
        catch (Exception e) { _warning.Text = "Export failed: " + e.Message; }
    }

    private async void Import()
    {
        try
        {
            var f = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [JsonFile] });
            if (f.Count == 0) return;
            await using var s = await f[0].OpenReadAsync();
            using var r = new StreamReader(s);
            if (SettingsStore.Import(await r.ReadToEndAsync()) is not { } p) { _warning.Text = "This file is not a companion."; return; }
            Apply(S with { Profiles = [.. S.Profiles, p], ActiveProfile = p.Id }, true);
        }
        catch (Exception e) { _warning.Text = "Import failed: " + e.Message; }
    }

    // ---- controls ------------------------------------------------------------------------------------------------------------
    private static TabItem Tab(string title, Control content) =>
        new() { Header = title, FontSize = 14, Content = new ScrollViewer { Content = new Border { Padding = new(8, 8, 20, 8), Child = content, Width = 460, HorizontalAlignment = HorizontalAlignment.Left } } };

    private static Grid Row(string text, Control c)
    {
        var g = new Grid { ColumnDefinitions = new("150,*"), MinWidth = 300 };
        var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 };
        Grid.SetColumn(c, 1);
        c.HorizontalAlignment = HorizontalAlignment.Stretch;
        g.Children.Add(t);
        g.Children.Add(c);
        return g;
    }

    private static TextBlock Plain(string text) => new() { Text = text, FontSize = 12, Opacity = .7, TextWrapping = TextWrapping.Wrap };

    private static TextBlock Note(string text) => new() { Text = text, FontSize = 12, Opacity = .7, TextWrapping = TextWrapping.Wrap, Margin = new(150, 0, 0, 0) };

    /// <summary>One entry of a list: an optional picture and its name.</summary>
    private sealed class Entry(string text, Func<PixelImage>? thumb)
    {
        public string Text { get; } = text;
        private Bitmap? _picture;
        public Bitmap? Picture => thumb is null ? null : _picture ??= Bitmaps.From(thumb());
        public override string ToString() => Text;
    }

    private static readonly FuncDataTemplate<Entry> EntryTemplate = new((e, _) =>
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (e?.Picture is { } pic)
        {
            var im = new Image { Source = pic, Width = 40, Height = 40, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapInterpolationMode(im, BitmapInterpolationMode.HighQuality);
            row.Children.Add(im);
        }
        row.Children.Add(new TextBlock { Text = e?.Text, VerticalAlignment = VerticalAlignment.Center });
        return row;
    });

    /// <param name="thumb">The picture for an item, drawn with the profile as it is when the list opens.</param>
    private ComboBox Choice(string[] items, int selected, Action<int> set, Func<int, PixelImage>? thumb = null)
    {
        var c = new ComboBox { SelectedIndex = -1, FontSize = 14, MinWidth = 200 };
        if (thumb is null) c.ItemsSource = items;
        else
        {
            CompanionProfile drawnFor = P;
            Entry[] Entries() => [.. items.Select((t, i) => new Entry(t, () => thumb(i)))];
            c.ItemTemplate = EntryTemplate;
            c.ItemsSource = Entries();
            c.DropDownOpened += (_, _) =>
            {
                if (ReferenceEquals(drawnFor, P)) return;
                drawnFor = P; // colours changed since the list was made
                bool was = _building;
                _building = true;
                int i = c.SelectedIndex;
                c.ItemsSource = Entries();
                c.SelectedIndex = i;
                _building = was;
            };
        }
        c.SelectedIndex = selected;
        c.SelectionChanged += (_, _) => { if (!_building && c.SelectedIndex >= 0) set(c.SelectedIndex); };
        return c;
    }

    private ComboBox Choice<T>(T[] values, T selected, Action<T> set, Func<T, PixelImage>? thumb = null) where T : struct, Enum =>
        Choice([.. values.Select(v => Words(v.ToString()))], Array.IndexOf(values, selected), i => set(values[i]), thumb is null ? null : i => thumb(values[i]));

    private static string Words(string s) => string.Concat(s.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLower(c) : c.ToString()));

    private DockPanel Slide(double min, double max, double step, double value, Func<double, string> text, Action<double> set)
    {
        var label = new TextBlock { Text = text(value), Width = 110, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 0, 0), FontSize = 14 };
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step, Value = value };
        s.ValueChanged += (_, e) =>
        {
            label.Text = text(e.NewValue);
            if (!_building) set(e.NewValue);
        };
        DockPanel.SetDock(label, Dock.Right);
        return new DockPanel { Children = { label, s } };
    }

    private CheckBox Check(string text, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = text, IsChecked = value, FontSize = 14 };
        c.IsCheckedChanged += (_, _) => { if (!_building) set(c.IsChecked == true); };
        return c;
    }

    private Grid Colour(string text, string value, Action<string> set)
    {
        var c = new ColorPicker { Color = Color.Parse(value), IsAlphaEnabled = false, IsAlphaVisible = false, FontSize = 14 };
        c.ColorChanged += (_, e) => { if (!_building) set($"#{e.NewColor.R:x2}{e.NewColor.G:x2}{e.NewColor.B:x2}"); };
        return Row(text, c);
    }
}
