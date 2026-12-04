using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.Updates;
using DeskCompanion.Core.World;
using DeskCompanion.Platforms;

namespace DeskCompanion;

public sealed class App : Application
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new();
    private SettingsStore _store = null!;
    private IPlatform _platform = null!;
    private PetWorld _world = null!;
    private SettingsWindow? _window;
    private NativeMenuItem _toggleItem = null!, _profiles = null!, _pauseItem = null!, _laserItem = null!, _postItem = null!, _boxItem = null!, _focusItem = null!;
    private readonly Dictionary<string, (NativeMenuItem Call, NativeMenuItem Bed)> _profileItems = [];
    private NativeMenuItem _updateItem = null!;
    private TrayIcon _tray = null!;
    private double _nextUpdateCheck = 60;
    private double _last, _lastSave;
    private string _hotkeyText = "";
    private bool? _autoStart;

    /// <summary>A problem to show in the settings window, for example a taken hotkey.</summary>
    public string? Warning { get; private set; }
    public PetWorld World => _world;
    public Updater Updater { get; } = new(Updater.Client(Updates.Current), Updates.Current, Updates.Detect(), Updates.Arm64, Updates.Folder);
    /// <summary>Raised on the UI thread when the update state changes.</summary>
    public event Action? UpdateChanged;

    public override void Initialize()
    {
        Name = "Desk Companion";
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://DeskCompanion/")) { Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml") });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Start(desktop.Args ?? []);
            desktop.Exit += (_, _) => { SaveState(); _platform.Dispose(); };
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void Start(string[] args)
    {
        _store = new SettingsStore(SettingsStore.DefaultPath);
        bool firstStart = !File.Exists(_store.Path);
        var settings = _store.Load();
        _platform = IPlatform.Create();
        _world = new PetWorld(settings) { TextRenderer = NoteText };
        try { _world.Load(_store.LoadState(), DateTime.UtcNow); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        _world.SettingsChanged += s => { Save(s); _window?.Refresh(); BuildProfileMenu(); };
        _platform.Pointer += OnPointer;
        BuildTray();
        string current = Updates.Current.ToString(3);
        if (settings.LastVersion != current)
        {
            if (settings.LastVersion != "") _tray.ToolTipText = $"Desk Companion was updated to {current}";
            _world.Apply(_world.Settings with { LastVersion = current });
            Save(_world.Settings);
        }
        ApplySystem(settings);
        Updater.Changed += () => Dispatcher.UIThread.Post(() => { UpdateTray(); UpdateChanged?.Invoke(); });
        _timer.Tick += (_, _) => Tick();
        _timer.Interval = TimeSpan.FromMilliseconds(33);
        _timer.Start();
        if (firstStart) Save(_world.Settings);
        if (firstStart || args.Contains("--settings")) ShowSettings();
        if (args.Contains("--spawn")) Dispatcher.UIThread.Post(() => { Tick(); _world.Spawn(); });
    }

    private void OnPointer(PointerInput p)
    {
        switch (p.Kind)
        {
            case PointerKind.Down: _world.PointerDown(p.Id, p.X, p.Y); break;
            case PointerKind.Move: _world.PointerMove(p.Id, p.X, p.Y, p.DX, p.DY, p.Pressed); break;
            case PointerKind.Up: _world.PointerUp(p.Id, p.X, p.Y); break;
            case PointerKind.Secondary: _world.PointerSecondary(p.Id); break;
        }
    }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds, dt = now - _last;
        _last = now;
        var snapshot = _platform.Snapshot(_world.Companion.Present || _world.Props.Count > 0);
        _world.Tick(dt, snapshot);
        _platform.Show(_world.Sprites(), _world.Settings.ClickThrough);
        bool near = _world.Companion.Present && _world.Companion.Body is var b && b.Contains(snapshot.CursorX, snapshot.CursorY);
        var next = TimeSpan.FromSeconds(near ? 1 / 30.0 : _world.Interval);
        if (_timer.Interval != next) _timer.Interval = next;
        UpdateTray();
        if (now - _lastSave > 300) SaveState();
        if (now > _nextUpdateCheck)
        {
            _nextUpdateCheck = now + 24 * 3600;
            if (_world.Settings.CheckUpdates) _ = Updater.CheckAsync();
        }
        AutoUpdate(now, snapshot);
    }

    // ---- updates ---------------------------------------------------------------------------------------------------
    private double _awaySince, _readySince = -1;

    /// <summary>With automatic updates on: downloads a newer version as soon as it is found, and installs it at a quiet
    /// moment (see <see cref="UpdatePolicy"/>). The installer starts the new version again.</summary>
    private void AutoUpdate(double now, DesktopSnapshot desktop)
    {
        if (_world.Companions.Any(c => c.Present)) _awaySince = now;
        var s = _world.Settings;
        var u = Updater;
        if (!s.CheckUpdates || !s.AutoInstall || u.Kind == UpdateKind.NotifyOnly || u.Latest is not { } r || r.Version.ToString(3) == s.SkippedVersion) return;
        if (u.State == UpdateState.Available) { _ = u.DownloadAsync(); return; }
        if (u.State != UpdateState.Ready) { _readySince = -1; return; }
        if (_readySince < 0) _readySince = now;
        var moment = new AppMoment(now - _awaySince, _window is not null, _world.Focus.Phase != FocusPhase.Off, _world.Laser,
            _world.Props.Any(p => p.Kind == PropKind.Note), now - _readySince, desktop.IdleSeconds);
        if (UpdatePolicy.MayInstallNow(moment)) UpdateNow();
    }

    public void CheckForUpdates() => _ = Updater.CheckAsync();

    /// <summary>Downloads, checks, and installs the newer version, then quits; or opens the release page when this copy
    /// cannot update itself (portable exe, Linux, an app folder that cannot be written).</summary>
    public async void UpdateNow()
    {
        if (Updater.Latest is not { } r) return;
        if (Updater.Kind == UpdateKind.NotifyOnly) { Updates.Open(r.PageUrl); return; }
        if (Updater.State != UpdateState.Ready && !await Updater.DownloadAsync()) return;
        try
        {
            Updates.Install(Updater.Kind, Updater.File!);
            SaveState();
            (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            Warning = "The update could not be started: " + e.Message;
            UpdateChanged?.Invoke();
        }
    }

    public void SkipVersion()
    {
        if (Updater.Latest is { } r) Change(_world.Settings with { SkippedVersion = r.Version.ToString(3) });
        UpdateTray();
    }

    private void SaveState()
    {
        _lastSave = _clock.Elapsed.TotalSeconds;
        try { _store.SaveState(_world.Save(DateTime.UtcNow)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Warning = "Statistics could not be saved: " + e.Message; }
    }

    /// <summary>A reminder note: the text on a small card. Pixels are premultiplied BGRA, as in <see cref="PixelImage"/>.</summary>
    private static PixelImage NoteText(string text, int percent)
    {
        double k = percent / 100.0;
        var ink = new SolidColorBrush(Color.Parse("#1d2233"));
        var t = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 14 * k, ink) { MaxTextWidth = 240 * k };
        double pad = 10 * k, w = Math.Ceiling(t.WidthIncludingTrailingWhitespace + 2 * pad), h = Math.Ceiling(t.Height + 1.2 * pad);
        var size = new PixelSize((int)w, (int)h);
        using var bitmap = new RenderTargetBitmap(size);
        using (var g = bitmap.CreateDrawingContext())
        {
            g.DrawRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.Parse("#3c4358")), 2 * k), new Rect(k, k, w - 2 * k, h - 2 * k), 8 * k, 8 * k);
            g.DrawText(t, new Point(pad, .6 * pad));
        }
        var im = new PixelImage(size.Width, size.Height);
        unsafe
        {
            fixed (uint* p = im.Pixels) bitmap.CopyPixels(new PixelRect(size), (nint)p, im.Pixels.Length * 4, size.Width * 4);
        }
        return im;
    }

    // ---- settings ----------------------------------------------------------------------------------------------------
    public void Change(Settings s)
    {
        _world.Apply(s);
        Save(_world.Settings);
        ApplySystem(_world.Settings);
        BuildProfileMenu();
    }

    private void Save(Settings s)
    {
        try { _store.Save(s); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Warning = "Settings could not be saved: " + e.Message; }
    }

    private void ApplySystem(Settings s)
    {
        if (s.Hotkey != _hotkeyText)
        {
            _hotkeyText = s.Hotkey;
            var key = Hotkey.Parse(s.Hotkey);
            if (key is null && s.Hotkey.Trim() != "") { _platform.SetHotkey(null, Toggle); Warning = "The hotkey is not valid. Use Ctrl, Alt or Cmd with a letter, digit, or F key."; }
            else Warning = _platform.SetHotkey(key, Toggle) ? null : $"Another program uses {key}. Choose a different hotkey.";
        }
        if (_autoStart is null ? s.StartWithSystem : s.StartWithSystem != _autoStart) _platform.SetAutoStart(s.StartWithSystem);
        _autoStart = s.StartWithSystem;
    }

    private void Toggle()
    {
        Tick();
        _world.Toggle();
        Tick();
    }

    private void ShowSettings()
    {
        if (_window is null)
        {
            _window = new SettingsWindow(this);
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }
        _window.Activate();
    }

    // ---- tray ----------------------------------------------------------------------------------------------------------
    private static NativeMenuItem Item(string text, Action click, bool check = false)
    {
        var i = new NativeMenuItem(text);
        if (check) i.ToggleType = MenuItemToggleType.CheckBox;
        i.Click += (_, _) => click();
        return i;
    }

    private void Do(Action a)
    {
        Tick();
        a();
        Tick();
    }

    private void BuildTray()
    {
        _toggleItem = Item("Call", Toggle);
        _profiles = new NativeMenuItem("Companions") { Menu = [] };
        _pauseItem = Item("Come on their own", () => Change(_world.Settings with { OwnVisits = !_world.Settings.OwnVisits }), true);
        _laserItem = Item("Laser pointer", () => Do(() => _world.SetLaser(!_world.Laser)), true);
        _postItem = Item("Scratching post", () => Do(() => { if (_world.Item(ItemKind.Post) is null) _world.PlaceItem(ItemKind.Post); else _world.RemoveItem(ItemKind.Post); }), true);
        _boxItem = Item("Cardboard box", () => Do(() => { if (_world.Item(ItemKind.Carton) is null) _world.PlaceItem(ItemKind.Carton); else _world.RemoveItem(ItemKind.Carton); }), true);
        _updateItem = Item("Update", UpdateNow);
        _updateItem.IsVisible = false;
        _focusItem = Item("Start focus timer", () => Do(() => { if (_world.Focus.Phase == FocusPhase.Off) _world.StartFocus(); else _world.StopFocus(); }));
        NativeMenu menu =
        [
            _toggleItem,
            new NativeMenuItemSeparator(),
            Item("Give a treat", () => Do(() => _world.AddTreat())),
            Item("Throw a ball", () => Do(() => _world.AddBall())),
            _laserItem,
            Item("Pick up toys", () => Do(_world.PickUpToys)),
            new NativeMenuItem("Furniture") { Menu = [_postItem, _boxItem] },
            new NativeMenuItemSeparator(),
            _profiles,
            _focusItem,
            _pauseItem,
            _updateItem,
            Item("Settings...", ShowSettings),
            new NativeMenuItemSeparator(),
            Item("Quit", () => (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown()),
        ];
        _tray = new TrayIcon { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DeskCompanion/Assets/tray.png"))), ToolTipText = "Desk Companion", Menu = menu };
        _tray.Clicked += (_, _) => Toggle(); // Windows; macOS opens the menu
        TrayIcon.SetIcons(this, [_tray]);
        BuildProfileMenu();
    }

    /// <summary>One submenu per companion: call, tricks, bed, and choosing it for the settings window.</summary>
    private void BuildProfileMenu()
    {
        if (_profiles.Menu is not { } menu) return;
        menu.Items.Clear();
        _profileItems.Clear();
        foreach (var p in _world.Settings.Profiles)
        {
            string id = p.Id;
            var call = Item("Call", () => Do(() => _world.Toggle(id)));
            var bed = Item("Place bed", () => Do(() => { if (_world.CompanionOf(id) is { } c && _world.BedOf(c) is not null) _world.RemoveBed(id); else _world.PlaceBed(id); }));
            var tricks = new NativeMenu();
            foreach (var (name, text) in Companion.Tricks) tricks.Items.Add(Item(text, () => Do(() => _world.CompanionOf(id)?.Trick(name))));
            var edit = Item("Edit in settings", () => { if (_world.Settings.ActiveProfile != id) Change(_world.Settings with { ActiveProfile = id }); ShowSettings(); _window?.Refresh(); });
            menu.Items.Add(new NativeMenuItem(p.Name) { Menu = [call, new NativeMenuItem("Tricks") { Menu = tricks }, bed, edit] });
            _profileItems[id] = (call, bed);
        }
    }

    private void UpdateTray()
    {
        bool any = _world.Companions.Any(c => c is { Present: true, Leaving: false });
        string text = any ? "Send away" : $"Call {_world.Settings.Active.Name}";
        if (_toggleItem.Header != text) _toggleItem.Header = text;
        foreach (var c in _world.Companions)
            if (_profileItems.TryGetValue(c.Profile.Id, out var items))
            {
                string call = c is { Present: true, Leaving: false } ? "Send away" : "Call";
                if (items.Call.Header != call) items.Call.Header = call;
                string bed = _world.BedOf(c) is null ? "Place bed" : "Remove bed";
                if (items.Bed.Header != bed) items.Bed.Header = bed;
            }
        if (_pauseItem.IsChecked != _world.Settings.OwnVisits) _pauseItem.IsChecked = _world.Settings.OwnVisits;
        if (_laserItem.IsChecked != _world.Laser) _laserItem.IsChecked = _world.Laser;
        bool post = _world.Item(ItemKind.Post) is not null, box = _world.Item(ItemKind.Carton) is not null;
        if (_postItem.IsChecked != post) _postItem.IsChecked = post;
        if (_boxItem.IsChecked != box) _boxItem.IsChecked = box;
        var f = _world.Focus;
        string focus = f.Phase switch
        {
            FocusPhase.Work => $"Stop focus timer (work, {Math.Ceiling(f.Left / 60)} min left)",
            FocusPhase.Break => $"Stop focus timer (break, {Math.Ceiling(f.Left / 60)} min left)",
            _ => $"Start focus timer ({_world.Settings.FocusMinutes} + {_world.Settings.BreakMinutes} min)",
        };
        if (_focusItem.Header != focus) _focusItem.Header = focus;
        var u = Updater;
        bool show = u.Latest is { } latest && u.State is UpdateState.Available or UpdateState.Ready or UpdateState.Downloading &&
            latest.Version.ToString(3) != _world.Settings.SkippedVersion;
        string update = u.State == UpdateState.Downloading ? $"Downloading update ({u.Progress:0%})..." :
            u.Kind == UpdateKind.NotifyOnly ? $"Version {u.Latest?.Version.ToString(3)} is out (open page)" : $"Update to {u.Latest?.Version.ToString(3)}";
        if (_updateItem.IsVisible != show) _updateItem.IsVisible = show;
        if (_updateItem.Header != update) _updateItem.Header = update;
        _updateItem.IsEnabled = u.State != UpdateState.Downloading;
    }
}
