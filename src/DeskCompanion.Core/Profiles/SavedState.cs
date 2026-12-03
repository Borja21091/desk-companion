using DeskCompanion.Core.Behaviour;

namespace DeskCompanion.Core.Profiles;

/// <summary>What happened with one companion since the first day.</summary>
public sealed class Stats
{
    public DateTime FirstDay { get; set; }
    public DateTime LastDay { get; set; }
    public int DaysTogether { get; set; }
    public int Visits { get; set; }
    public double PresentSeconds { get; set; }
    public double SleepSeconds { get; set; }
    public int Naps { get; set; }
    public int Treats { get; set; }
    public int Pets { get; set; }
    public int Pounces { get; set; }
    public int BallHits { get; set; }
    public int Fetches { get; set; }
    public int Tricks { get; set; }
    public int LaserCatches { get; set; }
    public int Climbs { get; set; }
    public int Games { get; set; }
    public int Notes { get; set; }
    public int FocusRounds { get; set; }
    /// <summary>In pixels of the desktop.</summary>
    public double Walked { get; set; }

    public void SeenOn(DateTime day)
    {
        day = day.Date;
        if (FirstDay == default) FirstDay = day;
        if (day > LastDay) { LastDay = day; DaysTogether++; }
    }
}

public sealed class CompanionState
{
    public Needs Needs { get; set; } = new();
    public Stats Stats { get; set; } = new();
}

public sealed class SavedState
{
    public DateTime SavedUtc { get; set; }
    /// <summary>By profile id.</summary>
    public Dictionary<string, CompanionState> Companions { get; set; } = [];

    public SavedState Sanitized()
    {
        Companions = (Companions ?? []).Where(c => c.Value is not null).ToDictionary(c => c.Key, c => c.Value);
        foreach (var c in Companions.Values)
        {
            c.Stats ??= new();
            c.Needs = (c.Needs ?? new()).Clamped();
        }
        return this;
    }
}
