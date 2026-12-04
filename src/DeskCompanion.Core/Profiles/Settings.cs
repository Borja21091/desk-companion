using System.Text.Json.Serialization;

namespace DeskCompanion.Core.Profiles;

public enum VisitFrequency { Rare, Normal, Often }
public enum ItemKind { Post, Carton }

/// <summary>Furniture that the user placed on the desktop.</summary>
public sealed record PlacedItem(ItemKind Kind, double X, double Y);

public sealed record Settings
{
    public List<CompanionProfile> Profiles { get; init; } = [];
    public string ActiveProfile { get; init; } = "";
    public bool OwnVisits { get; init; } = true;
    public VisitFrequency Frequency { get; init; } = VisitFrequency.Normal;
    /// <summary>0 means that the companion stays until it is sent away.</summary>
    public int MaxVisitMinutes { get; init; } = 15;
    public bool QuietHours { get; init; }
    public int QuietFromHour { get; init; } = 22;
    public int QuietToHour { get; init; } = 7;
    public bool HideInFullscreen { get; init; } = true;
    public bool ClickThrough { get; init; }
    public bool WindowTops { get; init; } = true;
    public bool CursorPlay { get; init; } = true;
    public bool StartWithSystem { get; init; }
    public string Hotkey { get; init; } = "Ctrl+Alt+Shift+C";
    /// <summary>How many companions may be on the desktop after coming on their own.</summary>
    public int Together { get; init; } = 2;
    public bool Bubbles { get; init; } = true;
    public bool TimeOfDay { get; init; } = true;
    /// <summary>Watches moving windows and sleeps while the computer is not in use.</summary>
    public bool Reactions { get; init; } = true;
    public bool TypingReaction { get; init; } = true;
    /// <summary>Asks GitHub once a day whether there is a newer version. Nothing else is sent.</summary>
    public bool CheckUpdates { get; init; } = true;
    /// <summary>Downloads a newer version by itself and installs it when no companion is out; otherwise asks first.</summary>
    public bool AutoInstall { get; init; } = true;
    /// <summary>The version that ran last time, to tell the user about an update that installed itself.</summary>
    public string LastVersion { get; init; } = "";
    /// <summary>A version that the user chose to skip.</summary>
    public string SkippedVersion { get; init; } = "";
    public int FocusMinutes { get; init; } = 25;
    public int BreakMinutes { get; init; } = 5;
    public List<Reminder> Reminders { get; init; } = [];
    public List<PlacedItem> Items { get; init; } = [];
    // From version 0.1.0, when there was one bed for all; read only to move it to the profile.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool BedPlaced { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double BedX { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double BedY { get; init; }

    public CompanionProfile Active => Profiles.FirstOrDefault(p => p.Id == ActiveProfile) ?? Profiles[0];

    public Settings Sanitized()
    {
        var profiles = (Profiles ?? []).Where(p => p is not null).Select(p => p.Sanitized()).DistinctBy(p => p.Id).ToList();
        if (profiles.Count == 0) profiles.Add(new CompanionProfile());
        string active = profiles.Any(p => p.Id == ActiveProfile) ? ActiveProfile : profiles[0].Id;
        if (BedPlaced && !profiles.Any(p => p.BedPlaced))
            profiles = [.. profiles.Select(p => p.Id == active ? (p with { BedPlaced = true, BedX = BedX, BedY = BedY }).Sanitized() : p)];
        return this with
        {
            Profiles = profiles,
            ActiveProfile = active,
            BedPlaced = false, BedX = 0, BedY = 0,
            Together = Math.Clamp(Together, 1, 4),
            FocusMinutes = Math.Clamp(FocusMinutes, 5, 120),
            BreakMinutes = Math.Clamp(BreakMinutes, 1, 60),
            Reminders = [.. (Reminders ?? []).Where(r => r is not null).Select(r => r.Sanitized()).DistinctBy(r => r.Id)],
            Items = [.. (Items ?? []).Where(i => i is not null && Enum.IsDefined(i.Kind) && double.IsFinite(i.X) && double.IsFinite(i.Y)).DistinctBy(i => i.Kind)],
            Frequency = Enum.IsDefined(Frequency) ? Frequency : VisitFrequency.Normal,
            MaxVisitMinutes = Math.Clamp(MaxVisitMinutes, 0, 600),
            QuietFromHour = Math.Clamp(QuietFromHour, 0, 23),
            QuietToHour = Math.Clamp(QuietToHour, 0, 23),
            Hotkey = Hotkey ?? "",
            SkippedVersion = SkippedVersion ?? "",
            LastVersion = LastVersion ?? "",
        };
    }

    public bool IsQuietHour(int hour) => QuietHours && QuietFromHour != QuietToHour &&
        (QuietFromHour < QuietToHour ? hour >= QuietFromHour && hour < QuietToHour : hour >= QuietFromHour || hour < QuietToHour);

    public Settings WithProfile(CompanionProfile p) => this with
    {
        Profiles = [.. Profiles.Select(q => q.Id == p.Id ? p : q)],
    };
}
