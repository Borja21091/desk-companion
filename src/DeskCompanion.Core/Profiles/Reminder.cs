namespace DeskCompanion.Core.Profiles;

public enum ReminderRepeat { Once, Daily, Weekdays, Weekly }

/// <summary>A note that a companion brings at a set time. Date is the only day (Once), or the first day (other kinds).</summary>
public sealed record Reminder
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Text { get; init; } = "";
    public int Hour { get; init; } = 9;
    public int Minute { get; init; }
    public ReminderRepeat Repeat { get; init; } = ReminderRepeat.Daily;
    public DateTime Date { get; init; }
    public bool Enabled { get; init; } = true;
    /// <summary>The last time that was shown or passed over.</summary>
    public DateTime Done { get; init; }

    /// <summary>A repeated reminder that is later than this is passed over; a single one is always shown.</summary>
    private static readonly TimeSpan Late = TimeSpan.FromHours(2);

    /// <summary>The newest scheduled time up to now that has not been shown, or null.</summary>
    public DateTime? Due(DateTime now)
    {
        if (!Enabled || Text.Trim() == "") return null;
        for (int back = 0; back <= (Repeat == ReminderRepeat.Once ? 0 : 7); back++)
        {
            var t = (Repeat == ReminderRepeat.Once ? Date.Date : now.Date.AddDays(-back)).AddHours(Hour).AddMinutes(Minute);
            if (t > now || t.Date < Date.Date || !On(t)) continue;
            return t > Done && (Repeat == ReminderRepeat.Once || now - t < Late) ? t : null;
        }
        return null;
    }

    private bool On(DateTime t) => Repeat switch
    {
        ReminderRepeat.Weekdays => t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
        ReminderRepeat.Weekly => t.DayOfWeek == Date.DayOfWeek,
        _ => true,
    };

    /// <summary>Marks the time as shown; a single reminder is then switched off.</summary>
    public Reminder Shown(DateTime time) => this with { Done = time, Enabled = Enabled && Repeat != ReminderRepeat.Once };

    public Reminder Sanitized() => this with
    {
        Id = string.IsNullOrWhiteSpace(Id) ? Guid.NewGuid().ToString("N") : Id,
        Text = (Text ?? "").Length > 200 ? Text![..200] : Text ?? "",
        Hour = Math.Clamp(Hour, 0, 23), Minute = Math.Clamp(Minute, 0, 59),
        Repeat = Enum.IsDefined(Repeat) ? Repeat : ReminderRepeat.Daily,
    };
}
