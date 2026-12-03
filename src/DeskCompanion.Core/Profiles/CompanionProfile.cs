using DeskCompanion.Core.Sprites;

namespace DeskCompanion.Core.Profiles;

public enum Species { Cat, Dog }
public enum EarType { Floppy, Pointed }
public enum BedStyle { Cushion, Basket }

public enum CoatKind
{
    Solid, Bicolour,
    Tabby, Tuxedo, Calico, Tortoiseshell, Colourpoint,
    Light, Tricolour, Saddle, Spotted, Brindle, Merle, WhiteMarkings, Mask,
}

public sealed record Coat
{
    public CoatKind Kind { get; init; } = CoatKind.Tabby;
    public string Base { get; init; } = "#e0913f";
    public string Pattern { get; init; } = "#b4601f";
    public string Second { get; init; } = "#35323a";
    public string White { get; init; } = "#eeeae4";
    public string Belly { get; init; } = "#f3cf9c";
}

/// <summary>Five traits, each 0 to 1.</summary>
public sealed record Temperament(double Energy = .5, double Affection = .5, double Curiosity = .5, double Mischief = .5, double Boldness = .5)
{
    public static readonly IReadOnlyDictionary<string, Temperament> Presets = new Dictionary<string, Temperament>
    {
        ["Balanced"] = new(),
        ["Lazy"] = new(.1, .5, .3, .2, .5),
        ["Cuddly"] = new(.4, .95, .5, .2, .7),
        ["Playful"] = new(.85, .6, .8, .6, .7),
        ["Shy"] = new(.4, .4, .5, .2, .05),
        ["Rascal"] = new(.8, .3, .8, 1, .95),
    };

    public Temperament Clamped() => new(C(Energy), C(Affection), C(Curiosity), C(Mischief), C(Boldness));
    private static double C(double v) => double.IsFinite(v) ? Math.Clamp(v, 0, 1) : .5;
}

public sealed record CompanionProfile
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = "Miso";
    public Species Species { get; init; }
    public bool Young { get; init; }
    public EarType Ears { get; init; }
    public Coat Coat { get; init; } = new();
    /// <summary>Name of a breed in <see cref="Breeds"/>; it decides which coat patterns are offered.</summary>
    public string Breed { get; init; } = "";
    public string EyeLeft { get; init; } = "#7fbf3f";
    public string EyeRight { get; init; } = "#7fbf3f";
    public List<string> AddOns { get; init; } = [];
    public string AddOnColourA { get; init; } = "#c8324a";
    public string AddOnColourB { get; init; } = "#f2c230";
    public string LensColour { get; init; } = "#1d2233";
    public Temperament Temperament { get; init; } = new();
    public int SizePercent { get; init; } = 100;
    public BedStyle Bed { get; init; }
    public string BedColourA { get; init; } = "#6f86b8";
    public string BedColourB { get; init; } = "#efe6d6";
    public bool BedPlaced { get; init; }
    public double BedX { get; init; }
    public double BedY { get; init; }
    /// <summary>Takes part in visits that companions make on their own.</summary>
    public bool Visits { get; init; } = true;

    /// <summary>Add-ons that share a place; only one of each group can be worn.</summary>
    public static readonly string[][] AddOnGroups =
        [["collar", "bell", "tag", "bowtie", "bandana"], ["glasses", "sunglasses"], ["partyhat", "beanie", "tophat", "flower", "santahat", "pumpkin", Seasonal]];

    /// <summary>A head choice: the hat of the season (Santa hat, pumpkin) when there is one, otherwise nothing.</summary>
    public const string Seasonal = "seasonal";

    public static IReadOnlyDictionary<string, Coat> CoatsFor(Species s) => s == Species.Cat ? CoatPresets.Cat : CoatPresets.Dog;

    /// <summary>The profile as it looks on a date: the seasonal choice becomes the hat of the season, or no hat.</summary>
    public CompanionProfile InSeason(DateTime day) => !AddOns.Contains(Seasonal) ? this : this with
    {
        AddOns = [.. AddOns.Where(a => a != Seasonal), .. Season.HatFor(day) is { } hat ? new[] { hat } : []],
    };

    /// <summary>Repairs values that a hand-edited or imported file may hold.</summary>
    public CompanionProfile Sanitized()
    {
        static string Col(string? c, string fallback) => Palette.IsColour(c) ? c! : fallback;
        var d = new CompanionProfile();
        var k = Coat ?? d.Coat;
        var kinds = CoatPresets.KindsFor(Species);
        var worn = AddOns ?? [];
        var r = this with
        {
            Id = string.IsNullOrWhiteSpace(Id) ? d.Id : Id,
            Name = string.IsNullOrWhiteSpace(Name) ? d.Name : Name.Trim()[..Math.Min(40, Name.Trim().Length)],
            Species = Enum.IsDefined(Species) ? Species : default,
            Ears = Enum.IsDefined(Ears) ? Ears : default,
            Bed = Enum.IsDefined(Bed) ? Bed : default,
            Coat = new Coat
            {
                Kind = kinds.Contains(k.Kind) ? k.Kind : CoatKind.Solid,
                Base = Col(k.Base, d.Coat.Base), Pattern = Col(k.Pattern, d.Coat.Pattern), Second = Col(k.Second, d.Coat.Second),
                White = Col(k.White, d.Coat.White), Belly = Col(k.Belly, d.Coat.Belly),
            },
            EyeLeft = Col(EyeLeft, d.EyeLeft), EyeRight = Col(EyeRight, d.EyeRight),
            AddOnColourA = Col(AddOnColourA, d.AddOnColourA), AddOnColourB = Col(AddOnColourB, d.AddOnColourB), LensColour = Col(LensColour, d.LensColour),
            BedColourA = Col(BedColourA, d.BedColourA), BedColourB = Col(BedColourB, d.BedColourB),
            AddOns = [.. AddOnGroups.Select(g => g.FirstOrDefault(worn.Contains)).OfType<string>()],
            Temperament = (Temperament ?? d.Temperament).Clamped(),
            BedX = double.IsFinite(BedX) ? BedX : 0, BedY = double.IsFinite(BedY) ? BedY : 0,
            SizePercent = Math.Clamp((int)Math.Round(SizePercent / 25.0) * 25, 50, 400),
        };
        return r with { Breed = Breeds.Of(r).Name };
    }
}

public static class CoatPresets
{
    private const string W = "#eeeae4";

    // Unused colours follow the base colour, as in art/preview.py.
    private static Coat C(CoatKind k, string b, string? pattern = null, string? second = null, string? belly = null) =>
        new() { Kind = k, Base = b, Pattern = pattern ?? b, Second = second ?? b, White = W, Belly = belly ?? b };

    public static readonly IReadOnlyDictionary<string, Coat> Cat = new Dictionary<string, Coat>
    {
        ["orange tabby"] = C(CoatKind.Tabby, "#e0913f", "#b4601f", belly: "#f3cf9c"),
        ["grey tabby"] = C(CoatKind.Tabby, "#9a9ca3", "#55575f", belly: "#cfcfd2"),
        ["black"] = C(CoatKind.Solid, "#2d2c35"),
        ["white"] = C(CoatKind.Solid, W),
        ["blue-grey"] = C(CoatKind.Solid, "#7f8ba0"),
        ["tuxedo"] = C(CoatKind.Tuxedo, "#2d2c35"),
        ["bicolour"] = C(CoatKind.Bicolour, "#8f6f52"),
        ["calico"] = C(CoatKind.Calico, W, "#d98434", "#35323a"),
        ["tortoiseshell"] = C(CoatKind.Tortoiseshell, "#3a3136", "#b5672c"),
        ["colourpoint"] = C(CoatKind.Colourpoint, "#eaddc8", "#5a4436"),
    };

    public static readonly IReadOnlyDictionary<string, Coat> Dog = new Dictionary<string, Coat>
    {
        ["golden"] = C(CoatKind.Light, "#d9a45a", belly: "#f0d6a4"),
        ["black"] = C(CoatKind.Solid, "#2d2c35"),
        ["chocolate"] = C(CoatKind.Solid, "#6d4630"),
        ["black and tan"] = C(CoatKind.Light, "#2f2c33", belly: "#b8742f"),
        ["tricolour"] = C(CoatKind.Tricolour, "#c47f3c", "#2f2c33"),
        ["collie"] = C(CoatKind.Bicolour, "#2f2c35"),
        ["saddle"] = C(CoatKind.Saddle, "#c28b4e", "#34302f"),
        ["spotted"] = C(CoatKind.Spotted, W, "#2f2c33"),
        ["brindle"] = C(CoatKind.Brindle, "#a5763f", "#4a3324"),
        ["merle"] = C(CoatKind.Merle, "#a3abb8", "#4a4f5c"),
        ["red and white"] = C(CoatKind.WhiteMarkings, "#b5652e"),
        ["masked fawn"] = C(CoatKind.Mask, "#d3ac78", "#3a312d"),
    };

    public static IReadOnlyList<CoatKind> KindsFor(Species s) => [.. (s == Species.Cat ? Cat : Dog).Values.Select(c => c.Kind).Distinct()];

    /// <summary>Which of the five coat colours a kind uses.</summary>
    public static IReadOnlyList<string> ColoursOf(CoatKind k) => k switch
    {
        CoatKind.Solid => ["Base"],
        CoatKind.Tabby => ["Base", "Pattern", "Belly"],
        CoatKind.Calico => ["Base", "Pattern", "Second"],
        CoatKind.Light => ["Base", "Belly"],
        CoatKind.Tricolour => ["Base", "Pattern", "White"],
        CoatKind.Tuxedo or CoatKind.Bicolour or CoatKind.WhiteMarkings => ["Base", "White"],
        _ => ["Base", "Pattern"],
    };
}
