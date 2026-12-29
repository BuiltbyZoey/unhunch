namespace Unhunch.Core;

/// <summary>The three kinds of reminder, smallest first. A bigger one can stand in for a smaller one.</summary>
public enum ReminderKind { Posture = 0, Eyes = 1, Move = 2 }

/// <summary>One reminder's choices: is it on, how often, how long.</summary>
public sealed class ReminderSettings
{
    public bool On { get; set; } = true;
    public int EveryMinutes { get; set; }
    public int LengthSeconds { get; set; }
}

/// <summary>The hours in which reminders are allowed. Off by default, so the app works at any time.</summary>
public sealed class WorkingHours
{
    public bool On { get; set; }
    public int StartMinute { get; set; } = 9 * 60;   // minutes after midnight
    public int EndMinute { get; set; } = 18 * 60;
    public List<DayOfWeek> Days { get; set; } =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    /// <summary>True if reminders are allowed at this moment. Handles shifts that run past midnight.</summary>
    public bool Contains(DateTimeOffset now)
    {
        if (!On) return true;
        var minute = now.Hour * 60 + now.Minute;
        if (StartMinute < EndMinute)
            return Days.Contains(now.DayOfWeek) && minute >= StartMinute && minute < EndMinute;
        // Night shift: the late part belongs to today, the early part to the day before.
        return (minute >= StartMinute && Days.Contains(now.DayOfWeek))
            || (minute < EndMinute && Days.Contains(now.AddDays(-1).DayOfWeek));
    }

    /// <summary>The next time working hours begin, or null if no day is chosen.</summary>
    public DateTimeOffset? NextStart(DateTimeOffset now)
    {
        for (var i = 0; i <= 7; i++)
        {
            var start = LocalTime.At(now, i, StartMinute);
            if (start > now && Days.Contains(start.DayOfWeek)) return start;
        }
        return null;
    }
}

public sealed class HotkeySettings
{
    /// <summary>Windows modifier flags: Alt 1, Ctrl 2, Shift 4, Win 8.</summary>
    public int Modifiers { get; set; } = 1 | 2;
    /// <summary>Windows virtual key code. 0x42 is B.</summary>
    public int Key { get; set; } = 0x42;
}

/// <summary>Where a window's top-left corner was last left, in screen pixels.</summary>
public sealed class WindowPlace
{
    public int X { get; set; }
    public int Y { get; set; }
    /// <summary>Size, for windows that can be resized. 0 means "use the normal size".</summary>
    public int Width { get; set; }
    public int Height { get; set; }
}

/// <summary>Everything the user can choose. Saved as settings.json.</summary>
public sealed class AppSettings
{
    public bool FirstRunDone { get; set; }
    public ReminderSettings Posture { get; set; } = new() { EveryMinutes = 20, LengthSeconds = 10 };
    public ReminderSettings Eyes { get; set; } = new() { EveryMinutes = 20, LengthSeconds = 20 };
    public ReminderSettings Move { get; set; } = new() { EveryMinutes = 45, LengthSeconds = 5 * 60 };
    public int SnoozeLimit { get; set; } = 2;
    public bool StrictMode { get; set; }
    public bool PauseInCalls { get; set; } = true;
    public bool PauseInFullScreen { get; set; } = true;
    public bool PauseInDoNotDisturb { get; set; } = true;
    /// <summary>Apps whose microphone or camera use should not pause reminders.</summary>
    public List<string> IgnoredApps { get; set; } = [];
    public WorkingHours WorkingHours { get; set; } = new();
    public HotkeySettings Hotkey { get; set; } = new();
    public bool StartWithWindows { get; set; } = true;
    public Dictionary<string, WindowPlace> Places { get; set; } = [];

    public ReminderSettings For(ReminderKind kind) => kind switch
    {
        ReminderKind.Posture => Posture,
        ReminderKind.Eyes => Eyes,
        _ => Move,
    };

    /// <summary>Brings hand-edited or damaged values back into a sensible range.</summary>
    public void Repair()
    {
        Posture ??= new() { EveryMinutes = 20, LengthSeconds = 10 };
        Eyes ??= new() { EveryMinutes = 20, LengthSeconds = 20 };
        Move ??= new() { EveryMinutes = 45, LengthSeconds = 300 };
        foreach (var kind in Enum.GetValues<ReminderKind>())
        {
            var r = For(kind);
            r.EveryMinutes = Math.Clamp(r.EveryMinutes, 5, 180);
            r.LengthSeconds = Math.Clamp(r.LengthSeconds, 5, 30 * 60);
        }
        SnoozeLimit = Math.Clamp(SnoozeLimit, 0, 5);
        IgnoredApps ??= [];
        Hotkey ??= new();
        Places ??= [];
        WorkingHours ??= new();
        WorkingHours.Days ??= [];
        WorkingHours.StartMinute = Math.Clamp(WorkingHours.StartMinute, 0, 1439);
        WorkingHours.EndMinute = Math.Clamp(WorkingHours.EndMinute, 0, 1439);
    }
}

public static class LocalTime
{
    /// <summary>A clock time on a day near "now", correct across daylight-saving changes.</summary>
    public static DateTimeOffset At(DateTimeOffset now, int daysAhead, int minuteOfDay)
    {
        var clock = DateTime.SpecifyKind(now.Date.AddDays(daysAhead).AddMinutes(minuteOfDay), DateTimeKind.Unspecified);
        // Tests may use a time zone other than this PC's; then keep the offset they gave.
        var offset = TimeZoneInfo.Local.GetUtcOffset(now) == now.Offset ? TimeZoneInfo.Local.GetUtcOffset(clock) : now.Offset;
        return new DateTimeOffset(clock, offset);
    }
}
