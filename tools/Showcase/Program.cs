// Records scripted scenes of the real simulation on a drawn desktop, for the README.
//   dotnet run -c Release --project tools/Showcase -- <folder>      then: python3 tools/showcase_gif.py <folder>
// Each scene is written as <name>.rgba (frames of raw RGBA, top row first) and <name>.json (size, frame time).
using System.Text.Json;
using DeskCompanion.Core.Profiles;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.World;

string folder = args.Length > 0 ? args[0] : "showcase";
Directory.CreateDirectory(folder);
const double Dt = 1 / 30.0;
var noon = new DateTime(2026, 6, 15, 12, 0, 0);

CompanionProfile Cat(string name, string breed, int pattern = 0, params string[] addOns)
{
    var b = Breeds.All.First(x => x.Name == breed);
    return new CompanionProfile { Name = name, Breed = breed, Coat = b.Coats[pattern], AddOns = [.. addOns], Species = b.Species,
        EyeLeft = b.Species == Species.Cat ? "#7fbf3f" : "#8a5a2c", EyeRight = b.Species == Species.Cat ? "#7fbf3f" : "#8a5a2c" };
}

Settings Quiet(params CompanionProfile[] p) => new()
{
    OwnVisits = false, MaxVisitMinutes = 0, CursorPlay = false, Reactions = false, TypingReaction = false, TimeOfDay = false,
    Profiles = [.. p], ActiveProfile = p[0].Id,
};

// A scene: desktop, settings, a script run on every tick (time, world), length, and the part of the screen to keep.
void Scene(string name, int w, int h, WindowInfo[] windows, Settings settings, Action<double, PetWorld, Func<DesktopSnapshot>> script, double seconds,
    int fps = 15, Func<double, (double X, double Y)>? cursor = null, int seed = 1)
{
    // The screen ends 50 px inside the picture, so that a companion at its end is still drawn whole.
    var screen = new ScreenInfo(new(50, 0, w - 50, h), new(50, 0, w - 50, h - 36));
    var world = new PetWorld(settings, new Random(seed), soon: false);
    double now = 0;
    DesktopSnapshot Snap()
    {
        var c = cursor?.Invoke(now) ?? (w * .5, h * .3);
        return new() { Screens = [screen], Windows = windows, CursorX = c.X, CursorY = c.Y, LocalTime = noon };
    }
    world.Tick(Dt, Snap());
    var background = Desktop(w, h, windows);
    using var file = File.Create(Path.Combine(folder, name + ".rgba"));
    int frames = 0;
    double next = 0;
    for (double t = 0; t < seconds; t += Dt)
    {
        now = t;
        script(t, world, Snap);
        world.Tick(Dt, Snap());
        if (t + 1e-9 < next) continue;
        next += 1.0 / fps;
        var im = (uint[])background.Clone();
        foreach (var v in world.Sprites()) Blend(im, w, h, v);
        var bytes = new byte[w * h * 4];
        for (int i = 0; i < im.Length; i++)
        {
            uint p = im[i];
            (bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]) = ((byte)(p >> 16), (byte)(p >> 8), (byte)p, 255);
        }
        file.Write(bytes);
        frames++;
    }
    File.WriteAllText(Path.Combine(folder, name + ".json"), JsonSerializer.Serialize(new { width = w, height = h, frames, ms = 1000 / fps }));
    Console.WriteLine($"{name}: {frames} frames");
}

// Wallpaper, windows (back to front), and a taskbar.
static uint[] Desktop(int w, int h, WindowInfo[] windows)
{
    var px = new uint[w * h];
    for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            double t = (x * .4 + y) / (w * .4 + h);
            px[y * w + x] = Rgb(Lerp(0x2e, 0x7a, t), Lerp(0x4b, 0x9b, t), Lerp(0x7c, 0xb8, t));
        }
    foreach (var win in windows.Reverse())
    {
        var r = win.Rect;
        Fill(px, w, h, (int)r.Left - 1, (int)r.Top - 1, (int)r.Right + 1, (int)r.Bottom + 1, Rgb(0x55, 0x5c, 0x66));
        Fill(px, w, h, (int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom, Rgb(0xf5, 0xf6, 0xf8));
        Fill(px, w, h, (int)r.Left, (int)r.Top, (int)r.Right, (int)r.Top + 26, Rgb(0xe3, 0xe6, 0xeb));
        for (int k = 0; k < 3; k++) Fill(px, w, h, (int)r.Right - 20 - k * 22, (int)r.Top + 9, (int)r.Right - 12 - k * 22, (int)r.Top + 17, Rgb(0x9a, 0xa0, 0xaa));
        for (int line = 0; (int)r.Top + 44 + line * 16 < (int)r.Bottom - 12; line++) // some text
            Fill(px, w, h, (int)r.Left + 16, (int)r.Top + 44 + line * 16, (int)(r.Left + 16 + (r.Width - 40) * (.5 + .45 * Math.Abs(Math.Sin(line * 1.7)))), (int)r.Top + 51 + line * 16, Rgb(0xc9, 0xcd, 0xd4));
    }
    Fill(px, w, h, 0, h - 36, w, h, Rgb(0x1d, 0x21, 0x2b));
    for (int k = 0; k < 5; k++) Fill(px, w, h, w / 2 - 70 + k * 30, h - 28, w / 2 - 50 + k * 30, h - 8, Rgb(0x4a, 0x55, 0x6a));
    return px;
}

// True on the one tick when the scene time passes a moment.
static bool At(double t, double at) => t >= at - 1e-9 && t - Dt < at - 1e-9;

static int Lerp(int a, int b, double t) => (int)(a + (b - a) * t);
static uint Rgb(int r, int g, int b) => 0xFF000000u | (uint)r << 16 | (uint)g << 8 | (uint)b;

static void Fill(uint[] px, int w, int h, int l, int t, int r, int b, uint c)
{
    for (int y = Math.Max(0, t); y < Math.Min(h, b); y++)
        for (int x = Math.Max(0, l); x < Math.Min(w, r); x++) px[y * w + x] = c;
}

static void Blend(uint[] px, int w, int h, SpriteView v)
{
    var im = v.Image;
    for (int y = 0; y < im.Height; y++)
    {
        int ty = v.Top + y;
        if (ty < 0 || ty >= h) continue;
        for (int x = 0; x < im.Width; x++)
        {
            int tx = v.Left + x;
            if (tx < 0 || tx >= w) continue;
            uint s = im.Pixels[y * im.Width + x], a = s >> 24;
            if (a == 0) continue;
            ref uint d = ref px[ty * w + tx];
            uint k = 255 - a, o = 0xFF000000;
            for (int sh = 0; sh < 24; sh += 8) o |= Math.Min(255, (s >> sh & 255) + ((d >> sh & 255) * k + 127) / 255) << sh;
            d = o;
        }
    }
}

// ---- scenes ---------------------------------------------------------------------------------------------------------
var miso = Cat("Miso", "Domestic cat");
var rex = Cat("Rex", "Golden Retriever", 0, "bandana");
var luna = Cat("Luna", "Siamese", 0, "bell");
var pip = Cat("Pip", "Border Collie") with { Young = true };

// Hero: a cat on a window and a dog below; the ball is thrown, the dog fetches, the cat climbs down.
{
    var win = new WindowInfo(1, new(300, 250, 820, 600));
    Scene("hero", 960, 540, [win], Quiet(miso with { BedPlaced = true, BedX = 160, BedY = 504 }, rex), (t, w, _) =>
    {
        if (At(t, 0)) { w.Spawn(); w.Spawn(rex.Id); }
        var cat = w.CompanionOf(miso.Id)!;
        var dog = w.CompanionOf(rex.Id)!;
        if (At(t, .1)) { cat.Place(560, 250, 1); dog.Place(700, 504, -1); }
        if (At(t, 1.5)) cat.Do("corner");
        if (At(t, 2)) { var b = w.AddBall(); (b.X, b.Y, b.VX, b.VY, b.Thrown) = (900, 380, -260, -150, w.Now); }
        if (At(t, 3.2)) dog.Do("fetch");
    }, 13, cursor: _ => (420, 440));
}

// Tricks: roll over, paw, spin.
Scene("tricks", 420, 260, [], Quiet(rex), (t, w, _) =>
{
    var d = w.Companion;
    if (At(t, 0)) { w.Spawn(); }
    if (At(t, .1)) d.Place(200, 224, 1);
    if (At(t, 1)) d.Trick("rollover");
    if (At(t, 4)) d.Trick("paw");
    if (At(t, 7.5)) d.Trick("spin");
}, 10, cursor: _ => (330, 150), seed: 2);

// Friends play tag on the taskbar.
Scene("friends", 720, 260, [], Quiet(miso, pip), (t, w, _) =>
{
    if (At(t, 0)) { w.Spawn(); w.Spawn(pip.Id); }
    var a = w.CompanionOf(miso.Id)!;
    var b = w.CompanionOf(pip.Id)!;
    if (At(t, .1)) { a.Place(260, 224, 1); b.Place(420, 224, -1); }
    if (At(t, 1)) a.Meet(b, tag: true);
}, 9, cursor: _ => (500, 40), seed: 3);

// Laser pointer: the dot runs along the taskbar and up onto a window.
{
    var win = new WindowInfo(1, new(330, 120, 620, 300));
    Scene("laser", 640, 340, [win], Quiet(luna), (t, w, _) =>
    {
        if (At(t, 0)) w.Spawn();
        if (At(t, .1)) { w.Companion.Place(120, 304, 1); w.SetLaser(true); }
    }, 12, cursor: t => t < 5 ? (160 + 300 * Math.Sin(t * .9) + 150, 290) : t < 8 ? (480 + 80 * Math.Sin(t * 2), 108) : (200 + 40 * Math.Sin(t * 3), 290), seed: 6);
}

// A cat floats down by parachute; a puppy dropped from a window opens one too.
Scene("parachute", 560, 420, [new WindowInfo(1, new(330, 80, 540, 200))], Quiet(miso with { AddOns = ["bell"] }, pip), (t, w, _) =>
{
    if (At(t, 0)) { w.Spawn(); w.Spawn(pip.Id); }
    if (At(t, .1)) { w.Companion.FloatIn(160, -40); w.CompanionOf(pip.Id)!.Place(440, 80, -1); }
    if (At(t, 2.2)) w.CompanionOf(pip.Id)!.Place(560, 80, 1); // off the edge: it falls
}, 9, cursor: _ => (530, 30), seed: 7);

// Sleeping in the bed.
Scene("sleep", 360, 220, [], Quiet(miso with { BedPlaced = true, BedX = 180, BedY = 184 }), (t, w, _) =>
{
    if (At(t, 0)) w.Spawn();
    if (At(t, .1)) w.Companion.Place(110, 184, 1);
    if (At(t, .5)) { w.Companion.Needs.Rest = 1; w.Companion.Do("sleep"); }
}, 12, cursor: _ => (340, 30), fps: 12, seed: 4);

// Scratching post and box.
Scene("furniture", 520, 240, [], Quiet(luna) with { Items = [new(ItemKind.Post, 90, 204), new(ItemKind.Carton, 400, 204)] }, (t, w, _) =>
{
    if (At(t, 0)) w.Spawn();
    if (At(t, .1)) w.Companion.Place(230, 204, -1);
    if (At(t, .6)) w.Companion.Do("scratch");
    if (At(t, 6.5)) w.Companion.Do("carton");
}, 13, cursor: _ => (500, 30), seed: 5);

// ---- stills: every breed and every add-on, for a picture sheet made by tools/showcase_gif.py ---------------------------
{
    var items = new List<(string Label, CompanionProfile P, string Animation)>();
    foreach (var b in Breeds.All.Where(b => !b.Name.StartsWith("Mixed")))
    {
        var p = Cat(b.Name, b.Name);
        items.Add((b.Name, p, b.Species == Species.Dog ? "sit" : "idle"));
    }
    WriteStills("breeds", items);
    var add = CompanionProfile.AddOnGroups.SelectMany(g => g).Where(a => a is not CompanionProfile.Seasonal and not "tag")
        .Select(a => (a == "bowtie" ? "bow tie" : a == "partyhat" ? "party hat" : a == "tophat" ? "top hat" : a == "santahat" ? "Santa hat" : a, Cat(a, "Domestic cat", 0, a), "sit")).ToList();
    WriteStills("addons", add);
}

void WriteStills(string name, List<(string Label, CompanionProfile P, string Animation)> items)
{
    using var file = File.Create(Path.Combine(folder, name + ".stills"));
    foreach (var (_, p, anim) in items)
    {
        var im = new Compositor(p).Compose(anim, 0);
        var bytes = new byte[im.Pixels.Length * 4];
        for (int i = 0; i < im.Pixels.Length; i++)
        {
            uint v = im.Pixels[i], a = v >> 24;
            // stored premultiplied; written straight
            byte U(int sh) => a == 0 ? (byte)0 : (byte)Math.Min(255, ((v >> sh) & 255) * 255 / a);
            (bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]) = (U(16), U(8), U(0), (byte)a);
        }
        file.Write(bytes);
    }
    File.WriteAllText(Path.Combine(folder, name + ".stills.json"), JsonSerializer.Serialize(new { size = 160, labels = items.Select(i => i.Label) }));
    Console.WriteLine($"{name}: {items.Count} stills");
}
