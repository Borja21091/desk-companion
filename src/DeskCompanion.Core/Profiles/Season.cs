namespace DeskCompanion.Core.Profiles;

public static class Season
{
    public static string? HatFor(DateTime d) => d switch
    {
        { Month: 10, Day: >= 20 } => "pumpkin",
        { Month: 12 } or { Month: 1, Day: <= 6 } => "santahat",
        _ => null,
    };
}
