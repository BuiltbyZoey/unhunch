namespace Unhunch.Core;

/// <summary>One finished break and what was on the card.</summary>
public sealed class DoneItem
{
    public DateTimeOffset At { get; set; }
    public ReminderKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Icon { get; set; } = "own";
}

/// <summary>The same exercise done several times, as one line for the Today page.</summary>
public sealed record DoneGroup(ReminderKind Kind, string Title, string Icon, IReadOnlyList<DateTimeOffset> Times);

public sealed class DayStats
{
    public double ActiveSeconds { get; set; }
    public int EyeBreaks { get; set; }
    public int MoveBreaks { get; set; }
    public int Skipped { get; set; }
    public int NaturalBreaks { get; set; }
    public double LongestStretchSeconds { get; set; }

    /// <summary>What was done in each finished break, oldest first.</summary>
    public List<DoneItem> Done { get; set; } = [];

    public int Taken => EyeBreaks + MoveBreaks;

    /// <summary>Exercises first, then eye breaks, each with the most recent on top.</summary>
    public List<DoneGroup> DoneGroups() =>
        [.. Done.GroupBy(d => (d.Kind, d.Title))
            .Select(g => new DoneGroup(g.Key.Kind, g.Key.Title, g.Last().Icon, [.. g.Select(d => d.At)]))
            .OrderByDescending(g => g.Kind).ThenByDescending(g => g.Times[^1])];
}

/// <summary>One entry per day, kept so weekly trends can be added later. Saved as stats.json.</summary>
public sealed class StatsData
{
    public Dictionary<string, DayStats> Days { get; set; } = [];
}

/// <summary>Adds up the day's numbers from what the engine reports.</summary>
public sealed class StatsTracker(StatsData data)
{
    /// <summary>A day joins the streak with this many breaks, counting times you stepped away.</summary>
    public const int BreaksForStreak = 3;

    private double _stretch;
    private string? _day;

    public StatsData Data { get; private set; } = data;

    public static string DayKey(DateTimeOffset now) => now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public DayStats Today(DateTimeOffset now)
    {
        var key = DayKey(now);
        if (_day != key) { _day = key; _stretch = 0; }
        if (!Data.Days.TryGetValue(key, out var day)) Data.Days[key] = day = new DayStats();
        return day;
    }

    /// <summary>How far back the Today page can go.</summary>
    public const int DaysBack = 30;

    /// <summary>An earlier day's numbers, or null if nothing was recorded that day.</summary>
    public DayStats? Earlier(DateTimeOffset now, int daysBack) => Data.Days.GetValueOrDefault(DayKey(now.AddDays(-daysBack)));

    /// <summary>How many days back the oldest record within reach is. 0 means there is only today.</summary>
    public int OldestDaysBack(DateTimeOffset now)
    {
        for (var back = DaysBack; back > 0; back--)
            if (Earlier(now, back) is not null) return back;
        return 0;
    }

    public void AddActive(TimeSpan time, DateTimeOffset now)
    {
        if (time <= TimeSpan.Zero) return;
        var day = Today(now);
        day.ActiveSeconds += time.TotalSeconds;
        _stretch += time.TotalSeconds;
        day.LongestStretchSeconds = Math.Max(day.LongestStretchSeconds, _stretch);
    }

    /// <summary>Returns true if something changed that is worth saving.</summary>
    /// <param name="idea">The exercise or tip that was on the card, if any.</param>
    public bool Record(EngineEvent e, DateTimeOffset now, Idea? idea = null)
    {
        var day = Today(now);
        switch (e)
        {
            case BreakEnded { Reason: EndReason.Taken } end:
                if (end.Offer.Kind == ReminderKind.Move) day.MoveBreaks++; else day.EyeBreaks++;
                if (idea is not null) day.Done.Add(new DoneItem { At = now, Kind = end.Offer.Kind, Title = idea.Title, Icon = idea.Icon });
                _stretch = 0;
                return true;
            case BreakEnded { Reason: EndReason.Skipped }:
                day.Skipped++;
                return true;
            case NaturalBreakStarted:
                day.NaturalBreaks++;
                _stretch = 0;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Days in a row with enough breaks. Days the PC wasn't used don't break it, nor does today until it's over.</summary>
    public int Streak(DateTimeOffset now)
    {
        var today = DayKey(now);
        var streak = 0;
        foreach (var (key, day) in Data.Days.Where(d => string.CompareOrdinal(d.Key, today) <= 0).OrderByDescending(d => d.Key, StringComparer.Ordinal))
        {
            if (day.Taken + day.NaturalBreaks >= BreaksForStreak) streak++;
            else if (key != today && day.ActiveSeconds >= 30 * 60) break;
        }
        return streak;
    }

    /// <summary>Clears everything and hands back the old numbers so it can be undone.</summary>
    public StatsData Reset()
    {
        var old = Data;
        Data = new StatsData();
        _stretch = 0;
        return old;
    }

    public void Restore(StatsData old) => Data = old;
}
