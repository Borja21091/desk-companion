namespace DeskCompanion.Core.Profiles;

/// <summary>A breed: the coat patterns it can have, each with colours that suit it. The first pattern is the usual one.</summary>
public sealed record Breed(string Name, Species Species, IReadOnlyList<Coat> Coats)
{
    public IEnumerable<CoatKind> Kinds => Coats.Select(c => c.Kind);
    public Coat CoatFor(CoatKind k) => Coats.FirstOrDefault(c => c.Kind == k) ?? Coats[0];
}

public static class Breeds
{
    private const string W = "#eeeae4";

    private static Coat C(CoatKind k, string b, string? pattern = null, string? second = null, string? belly = null, string white = W) =>
        new() { Kind = k, Base = b, Pattern = pattern ?? b, Second = second ?? b, White = white, Belly = belly ?? b };

    /// <summary>For each species, a mixed breed with every pattern comes last.</summary>
    public static readonly IReadOnlyList<Breed> All =
    [
        new("Domestic cat", Species.Cat,
        [
            C(CoatKind.Tabby, "#e0913f", "#b4601f", belly: "#f3cf9c"), C(CoatKind.Solid, "#2d2c35"), C(CoatKind.Tuxedo, "#2d2c35"),
            C(CoatKind.Bicolour, "#8f6f52"), C(CoatKind.Calico, W, "#d98434", "#35323a"), C(CoatKind.Tortoiseshell, "#3a3136", "#b5672c"),
            C(CoatKind.Colourpoint, "#eaddc8", "#5a4436"),
        ]),
        new("British Shorthair", Species.Cat, [C(CoatKind.Solid, "#7f8ba0"), C(CoatKind.Tabby, "#b9bcc4", "#4d5059", belly: "#d9d9dc"), C(CoatKind.Bicolour, "#7f8ba0")]),
        new("Maine Coon", Species.Cat,
            [C(CoatKind.Tabby, "#8a6a4a", "#3e2e22", belly: "#c9ad8a"), C(CoatKind.Solid, "#2d2c35"), C(CoatKind.Bicolour, "#8a6a4a"), C(CoatKind.Tortoiseshell, "#3a3136", "#b5672c")]),
        new("Siamese", Species.Cat, [C(CoatKind.Colourpoint, "#eaddc8", "#4a3428")]),
        new("Ragdoll", Species.Cat, [C(CoatKind.Colourpoint, "#efe6da", "#7a6a64"), C(CoatKind.Bicolour, "#8a7a74")]),
        new("Persian", Species.Cat, [C(CoatKind.Solid, W), C(CoatKind.Colourpoint, "#efe4d2", "#6a5040"), C(CoatKind.Calico, W, "#d98434", "#35323a"), C(CoatKind.Bicolour, "#5a5f6e")]),
        new("Bengal", Species.Cat, [C(CoatKind.Tabby, "#d3a15a", "#3a2a1c", belly: "#efd9b2")]),
        new("Bombay", Species.Cat, [C(CoatKind.Solid, "#1f1e26")]),
        new("Mixed (all patterns)", Species.Cat,
        [
            C(CoatKind.Tabby, "#9a9ca3", "#55575f", belly: "#cfcfd2"), C(CoatKind.Solid, "#2d2c35"), C(CoatKind.Tuxedo, "#2d2c35"),
            C(CoatKind.Bicolour, "#8f6f52"), C(CoatKind.Calico, W, "#d98434", "#35323a"), C(CoatKind.Tortoiseshell, "#3a3136", "#b5672c"),
            C(CoatKind.Colourpoint, "#eaddc8", "#5a4436"),
        ]),

        new("Golden Retriever", Species.Dog, [C(CoatKind.Light, "#d9a45a", belly: "#f0d6a4"), C(CoatKind.Solid, "#c0803e")]),
        new("Labrador", Species.Dog, [C(CoatKind.Solid, "#2d2c35"), C(CoatKind.Light, "#e3c58f", belly: "#f3e2c0")]),
        new("German Shepherd", Species.Dog, [C(CoatKind.Saddle, "#c28b4e", "#34302f"), C(CoatKind.Solid, "#2f2c33")]),
        new("Border Collie", Species.Dog,
            [C(CoatKind.Bicolour, "#2f2c35"), C(CoatKind.Tricolour, "#c47f3c", "#2f2c33"), C(CoatKind.Merle, "#a3abb8", "#4a4f5c")]),
        new("Beagle", Species.Dog, [C(CoatKind.Tricolour, "#c47f3c", "#2f2c33"), C(CoatKind.WhiteMarkings, "#d7a35a")]),
        new("Dalmatian", Species.Dog, [C(CoatKind.Spotted, W, "#2f2c33")]),
        new("Boxer", Species.Dog, [C(CoatKind.Mask, "#d3ac78", "#3a312d"), C(CoatKind.Brindle, "#a5763f", "#4a3324")]),
        new("Greyhound", Species.Dog, [C(CoatKind.Brindle, "#a5763f", "#4a3324"), C(CoatKind.Solid, "#8a8f9a"), C(CoatKind.WhiteMarkings, "#b5652e")]),
        new("Dachshund", Species.Dog, [C(CoatKind.Light, "#2f2c33", belly: "#b8742f"), C(CoatKind.Solid, "#a2582c"), C(CoatKind.Merle, "#7a5a44", "#3a2a22")]),
        new("Mixed (all patterns)", Species.Dog,
        [
            C(CoatKind.Light, "#d9a45a", belly: "#f0d6a4"), C(CoatKind.Solid, "#6d4630"), C(CoatKind.Tricolour, "#c47f3c", "#2f2c33"),
            C(CoatKind.Bicolour, "#2f2c35"), C(CoatKind.Saddle, "#c28b4e", "#34302f"), C(CoatKind.Spotted, W, "#2f2c33"),
            C(CoatKind.Brindle, "#a5763f", "#4a3324"), C(CoatKind.Merle, "#a3abb8", "#4a4f5c"), C(CoatKind.WhiteMarkings, "#b5652e"),
            C(CoatKind.Mask, "#d3ac78", "#3a312d"),
        ]),
    ];

    public static IReadOnlyList<Breed> For(Species s) => [.. All.Where(b => b.Species == s)];

    public static Breed Mixed(Species s) => For(s)[^1];

    /// <summary>The breed of a profile. An unknown or missing name (profiles from version 0.2.0 and earlier) is found from
    /// the coat: the breed whose usual colours it has, otherwise the mixed breed.</summary>
    public static Breed Of(CompanionProfile p)
    {
        var list = For(p.Species);
        if (list.FirstOrDefault(b => b.Name == p.Breed && b.Kinds.Contains(p.Coat.Kind)) is { } named) return named;
        return list.FirstOrDefault(b => b.Coats.Any(c => Same(c, p.Coat))) ?? Mixed(p.Species);
    }

    /// <summary>The colours that a pattern uses are equal.</summary>
    public static bool Same(Coat a, Coat b) => a.Kind == b.Kind && CoatPresets.ColoursOf(a.Kind).All(n => Get(a, n) == Get(b, n));

    private static string Get(Coat c, string n) => n switch { "Base" => c.Base, "Pattern" => c.Pattern, "Second" => c.Second, "White" => c.White, _ => c.Belly };
}
