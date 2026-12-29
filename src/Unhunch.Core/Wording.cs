using System.Globalization;

namespace Unhunch.Core;

/// <summary>All the status wording in one place, so the tray, the toasts and the windows always agree.</summary>
public static class Wording
{
    public static string Name(ReminderKind k) => k switch
    {
        ReminderKind.Posture => "posture nudge",
        ReminderKind.Eyes => "eye break",
        _ => "Move break",
    };

    public static string Title(ReminderKind k) => Capital(Name(k));

    public static string Capital(string s) => s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..];

    /// <summary>"in 12 min". Rounds up, so it never says 0 while there is time left.</summary>
    public static string In(TimeSpan t) => t < TimeSpan.FromMinutes(1) ? "in less than a minute" : "in " + Minutes(t);

    public static string Minutes(TimeSpan t)
    {
        var m = (int)Math.Ceiling(t.TotalMinutes);
        return m < 60 ? $"{m} min" : m % 60 == 0 ? $"{m / 60} h" : $"{m / 60} h {m % 60} min";
    }

    /// <summary>For totals: "1 h 20 min". Rounds down, so it never claims more than happened.</summary>
    public static string Total(double seconds)
    {
        var m = (int)(seconds / 60);
        return m < 60 ? $"{m} min" : $"{m / 60} h {m % 60} min";
    }

    public static string Countdown(TimeSpan t)
    {
        var s = Math.Max(0, (int)Math.Ceiling(t.TotalSeconds));
        return s < 60 ? $"{s} s" : $"{s / 60}:{s % 60:00}";
    }

    public static string Length(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";

    /// <summary>"9 AM", "3:45 PM", or "15:45" where people use the 24-hour clock.</summary>
    public static string Clock(DateTime t, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        if (!culture.DateTimeFormat.ShortTimePattern.Contains('t')) return t.ToString("HH:mm", culture);
        return t.ToString(t.Minute == 0 ? "h tt" : "h:mm tt", culture).ToUpper(culture);
    }

    /// <summary>"Today", "Yesterday", or "Monday, December 22" in the user's own date style.</summary>
    public static string Day(DateTimeOffset now, int daysBack)
    {
        if (daysBack == 0) return "Today";
        if (daysBack == 1) return "Yesterday";
        var day = now.Date.AddDays(-daysBack);
        return $"{day:dddd}, {day.ToString("M", CultureInfo.CurrentCulture)}";
    }

    /// <summary>"9 AM", or "Monday 9 AM" when it is further off than tomorrow.</summary>
    public static string Until(DateTimeOffset until, DateTimeOffset now)
    {
        var clock = Clock(until.DateTime);
        return (until.Date - now.Date).TotalDays > 1 ? $"{until:dddd} {clock}" : clock;
    }

    public static string PausedBecause(Block b) => b.Kind switch
    {
        BlockKind.Call => "Paused: you're in a call",
        BlockKind.FullScreen => "Paused: a full-screen app is running",
        _ => "Paused: Do Not Disturb is on",
    };

    /// <summary>Shown when a break that had to wait is finally offered.</summary>
    public static string HeldBack(Block b) => b.Kind switch
    {
        BlockKind.Call => "Held back while you were in a call.",
        BlockKind.FullScreen => "Held back while a full-screen app or game was running.",
        _ => "Held back while Do Not Disturb was on.",
    };

    /// <summary>The main line and, if there is more to say, a second line.</summary>
    public static (string Main, string? More) Status(EngineStatus s, DateTimeOffset now)
    {
        switch (s.Kind)
        {
            case StatusKind.OnBreak:
                return ($"{Title(s.Offer!.Kind)}: {Countdown(s.Offer.Remaining)} left", null);
            case StatusKind.HeadsUp:
                return ($"{Title(s.Offer!.Kind)} starts in {Countdown(s.Offer.Remaining)}", null);
            case StatusKind.PausedByUser:
                return ($"Paused until {Until(s.Until!.Value, now)}", null);
            case StatusKind.OutsideHours:
                return s.Until is { } u
                    ? ($"Paused until {Until(u, now)}", "Outside your working hours")
                    : ("Paused: no working days chosen", "Pick a day in Settings");
            case StatusKind.AllOff:
                return ("All reminders are off", "Turn one on in Settings");
            case StatusKind.Away:
                return ("You're away", "Timers start again when you're back");
            case StatusKind.Snoozed:
                return ($"Snoozed: {Name(s.Next!.Kind)} {In(s.Next.In)}", null);
            case StatusKind.Blocked:
                var app = s.Block!.AppName is { } a ? $"{a} is using your mic or camera" : null;
                var waiting = s.Waiting is { } w ? $"{Title(w)} is waiting" : null;
                return (PausedBecause(s.Block), app is null ? waiting : waiting is null ? app : $"{app}. {waiting}");
            default:
                return ($"Next: {Name(s.Next!.Kind)} {In(s.Next.In)}",
                    s.Then is null ? null : $"Then: {Name(s.Then.Kind)} {In(s.Then.In)}");
        }
    }

    /// <summary>What is written on the tray icon: minutes, or null for the pause bars.</summary>
    public static string? IconText(EngineStatus s) => s.Kind switch
    {
        StatusKind.Counting or StatusKind.Snoozed => IconMinutes(s.Next!.In),
        StatusKind.OnBreak or StatusKind.HeadsUp => IconMinutes(s.Offer!.Remaining),
        StatusKind.AllOff or StatusKind.Away => "–",
        _ => null,
    };

    private static string IconMinutes(TimeSpan t) =>
        t < TimeSpan.FromMinutes(1) ? "<1" : t > TimeSpan.FromMinutes(99) ? "99" : ((int)Math.Ceiling(t.TotalMinutes)).ToString();

    /// <summary>Why Snooze can't be used, in words, or null if it can.</summary>
    public static string? WhyNoSnooze(AppSettings s, int used, ReminderKind kind)
    {
        if (s.StrictMode) return "Strict mode is on, so breaks can't be snoozed. You can change that in Settings.";
        if (s.SnoozeLimit == 0) return "Snooze is turned off in Settings.";
        if (used < s.SnoozeLimit) return null;
        var times = used == 1 ? "once" : used == 2 ? "twice" : $"{used} times";
        return $"You've snoozed {times} in a row, so Snooze rests until after this {Name(kind)}.";
    }
}
