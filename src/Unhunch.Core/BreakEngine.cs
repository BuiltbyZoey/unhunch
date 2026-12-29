namespace Unhunch.Core;

/// <summary>Reasons to hold a break back. Calendar pausing can add "Meeting" here later.</summary>
public enum BlockKind { Call, FullScreen, DoNotDisturb }

public sealed record Block(BlockKind Kind, string? AppName = null);

/// <summary>What the engine is told, about once a second.</summary>
public readonly record struct TickInput(DateTimeOffset Now, TimeSpan Idle, bool Locked = false, Block? Block = null);

public enum Phase { Counting, Held, HeadsUp, OnBreak }

public enum EndReason { Taken, Skipped, Snoozed, Held, Cancelled }

/// <summary>One break being offered or taken.</summary>
public sealed class Offer
{
    public required ReminderKind Kind { get; init; }
    /// <summary>A posture reminder was due too, so it is shown inside this break.</summary>
    public bool IncludesPosture { get; init; }
    /// <summary>Why it was held back earlier, or null if it is on time.</summary>
    public Block? HeldBecause { get; init; }
    /// <summary>The user asked for this one, so nothing holds it back.</summary>
    public bool Manual { get; init; }
    public required TimeSpan Total { get; set; }
    public TimeSpan Remaining { get; set; }
}

public abstract record EngineEvent;
public sealed record HeadsUpShown(Offer Offer) : EngineEvent;
public sealed record BreakStarted(Offer Offer) : EngineEvent;
public sealed record BreakEnded(Offer Offer, EndReason Reason) : EngineEvent;
public sealed record PostureNudge(Block? HeldBecause) : EngineEvent;
public sealed record NaturalBreakStarted : EngineEvent;
public sealed record WelcomeBack : EngineEvent;

public enum StatusKind { Counting, Snoozed, HeadsUp, OnBreak, Blocked, PausedByUser, OutsideHours, Away, AllOff }

public sealed record NextUp(ReminderKind Kind, TimeSpan In);

public sealed record EngineStatus(
    StatusKind Kind,
    NextUp? Next = null,
    NextUp? Then = null,
    Block? Block = null,
    ReminderKind? Waiting = null,
    DateTimeOffset? Until = null,
    Offer? Offer = null);

/// <summary>
/// Decides when to remind. It never touches the screen or Windows: it is fed the time and what the
/// PC is doing, and it raises events. That is why every rule can be tested without waiting 45 minutes.
/// </summary>
public sealed class BreakEngine
{
    public static readonly TimeSpan HeadsUpLength = TimeSpan.FromSeconds(10);
    /// <summary>After a call or game, give people longer to finish up.</summary>
    public static readonly TimeSpan HeldOfferLength = TimeSpan.FromSeconds(30);
    /// <summary>This long without keyboard or mouse counts as a natural break.</summary>
    public static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(5);
    /// <summary>Reading without touching anything still counts as screen time, up to this long.</summary>
    public static readonly TimeSpan StopCountingAfter = TimeSpan.FromMinutes(2);
    /// <summary>In a call or a film you sit still, so stillness only means "away" after this long.</summary>
    public static readonly TimeSpan BusyAwayAfter = TimeSpan.FromMinutes(45);
    /// <summary>A gap this long between ticks means the PC was asleep.</summary>
    public static readonly TimeSpan SleepGap = TimeSpan.FromSeconds(60);
    /// <summary>The call must be over for this long, so a brief mic drop-out doesn't trigger a break.</summary>
    public static readonly TimeSpan HoldGrace = TimeSpan.FromSeconds(5);
    /// <summary>Reminders due this close together become one.</summary>
    private TimeSpan MergeWindow => _minute * 2;

    private static readonly ReminderKind[] Kinds = Enum.GetValues<ReminderKind>();

    private readonly TimeSpan _minute;
    private readonly TimeSpan[] _since = new TimeSpan[3];   // active time since each reminder last happened
    private DateTimeOffset _last;
    private Phase _phase = Phase.Counting;
    private Offer? _offer;
    private Block? _block;
    private Block? _heldBecause;
    private TimeSpan _clearFor;
    private TimeSpan _snoozeLeft;
    private DateTimeOffset? _pausedUntil;
    private bool _outsideHours;
    private bool _away;
    private bool _breakCoversAbsence;   // a break just ended and the user hasn't come back yet
    private bool _absenceCounted;

    /// <param name="minute">How long a "minute" lasts. Only tests and demos change it.</param>
    public BreakEngine(AppSettings settings, DateTimeOffset now, TimeSpan? minute = null)
    {
        Settings = settings;
        _last = now;
        _minute = minute ?? TimeSpan.FromMinutes(1);
        _outsideHours = !settings.WorkingHours.Contains(now);
    }

    public event Action<EngineEvent>? Happened;

    public AppSettings Settings { get; set; }
    public Phase Phase => _phase;
    public Offer? Offer => _offer;
    public DateTimeOffset? PausedUntil => _pausedUntil;
    public int SnoozesUsed { get; private set; }
    public bool CanSnooze => _offer is { Manual: false } && !Settings.StrictMode && SnoozesUsed < Settings.SnoozeLimit;
    public TimeSpan SnoozeLength => _minute * 5;

    /// <summary>Moves time forward. Returns how much active time to add to today's stats.</summary>
    public TimeSpan Tick(TickInput t)
    {
        var step = t.Now - _last;
        _last = t.Now;
        if (step < TimeSpan.Zero) step = TimeSpan.Zero;   // the clock was set back
        var slept = step >= SleepGap;
        if (slept) step = TimeSpan.Zero;
        _block = t.Block;

        if (t.Idle < StopCountingAfter && !t.Locked && !slept && step > t.Idle) _breakCoversAbsence = false;

        UpdatePause(t.Now);
        var active = UpdateAway(t, slept) ? TimeSpan.Zero : step;

        if (_phase == Phase.OnBreak)
        {
            RunBreak(step, t.Locked || slept);
            return active;
        }
        if (_away || IsPaused) return active;

        if (active > TimeSpan.Zero)
            foreach (var k in Kinds)
                if (Settings.For(k).On) _since[(int)k] += active;

        switch (_phase)
        {
            case Phase.Counting:
                if (_snoozeLeft > TimeSpan.Zero)
                {
                    _snoozeLeft -= active;
                    if (_snoozeLeft > TimeSpan.Zero) break;
                    _snoozeLeft = TimeSpan.Zero;
                }
                if (active == TimeSpan.Zero || FindNext() is not { } next || next.In > TimeSpan.Zero) break;
                if (_block is not null)
                {
                    _heldBecause = _block;
                    _clearFor = TimeSpan.Zero;
                    _phase = Phase.Held;
                }
                else MakeOffer(next.Kind, null);
                break;

            case Phase.Held:
                if (_block is not null) { _clearFor = TimeSpan.Zero; break; }
                _clearFor += active;
                if (_clearFor < HoldGrace) break;
                if (FindNext() is { } held && held.In <= TimeSpan.Zero) MakeOffer(held.Kind, _heldBecause);
                else _phase = Phase.Counting;   // the reminder was switched off meanwhile
                break;

            case Phase.HeadsUp:
                if (_block is not null) { HoldOffer(); break; }
                _offer!.Remaining -= step;
                if (_offer.Remaining <= TimeSpan.Zero) BeginBreak(_offer);
                break;
        }
        return active;
    }

    // ---- What the user can do ----

    /// <summary>"Start now" on the heads-up toast.</summary>
    public void StartNow()
    {
        if (_phase == Phase.HeadsUp) BeginBreak(_offer!);
    }

    public void Snooze()
    {
        if (!CanSnooze || _phase is not (Phase.HeadsUp or Phase.OnBreak)) return;
        SnoozesUsed++;
        _snoozeLeft = SnoozeLength;
        End(EndReason.Snoozed);
    }

    public void Skip()
    {
        if (_phase is not (Phase.HeadsUp or Phase.OnBreak)) return;
        var offer = _offer!;
        if (!offer.Manual) ResetAfter(offer.Kind);
        End(offer.Manual ? EndReason.Cancelled : EndReason.Skipped);
    }

    /// <summary>"I'm done": finishing a break early still counts.</summary>
    public void Finish()
    {
        if (_phase == Phase.OnBreak) Complete();
    }

    /// <summary>Hotkey or menu. Starts straight away, even in a call, because the user asked.</summary>
    public void TakeBreakNow()
    {
        if (_phase == Phase.OnBreak) return;
        if (_phase == Phase.HeadsUp) { StartNow(); return; }
        _away = false;
        BeginBreak(new Offer { Kind = ReminderKind.Move, Manual = true, Total = TimeSpan.Zero });
    }

    public void PauseUntil(DateTimeOffset until)
    {
        _pausedUntil = until;
        CancelOffer();
        ResetTimers();
    }

    public void PauseUntilTomorrow(DateTimeOffset now)
    {
        // Just after midnight, "tomorrow" means after you've slept, not a day later.
        var days = now.Hour < 4 ? 0 : 1;
        var hours = Settings.WorkingHours;
        PauseUntil(LocalTime.At(now, days, hours.On ? hours.StartMinute : 9 * 60));
    }

    public void Resume()
    {
        _pausedUntil = null;
        ResetTimers();
    }

    /// <summary>Call after a reminder's settings change, so a shorter time doesn't fire at once.</summary>
    public void RestartTimer(ReminderKind kind)
    {
        _since[(int)kind] = TimeSpan.Zero;
        if (_phase == Phase.Held && FindNext() is not { In.Ticks: <= 0 }) _phase = Phase.Counting;
    }

    // ---- What to show ----

    public EngineStatus Status(DateTimeOffset now)
    {
        if (_phase == Phase.OnBreak) return new(StatusKind.OnBreak, Offer: _offer);
        if (_pausedUntil is { } until) return new(StatusKind.PausedByUser, Until: until);
        if (_outsideHours) return new(StatusKind.OutsideHours, Until: Settings.WorkingHours.NextStart(now));
        if (_phase == Phase.HeadsUp) return new(StatusKind.HeadsUp, Offer: _offer);
        var next = FindNext();
        if (next is null) return new(StatusKind.AllOff);
        if (_block is not null)
            return new(StatusKind.Blocked, next, Block: _block, Waiting: _phase == Phase.Held ? next.Kind : null);
        if (_away) return new(StatusKind.Away, next);
        if (_snoozeLeft > TimeSpan.Zero) return new(StatusKind.Snoozed, next);
        return new(StatusKind.Counting, next, FindThen(next));
    }

    // ---- Rules ----

    private bool IsPaused => _pausedUntil is not null || _outsideHours;

    private void UpdatePause(DateTimeOffset now)
    {
        var was = IsPaused;
        if (_pausedUntil <= now) _pausedUntil = null;
        _outsideHours = !Settings.WorkingHours.Contains(now);
        if (IsPaused && !was) CancelOffer();
        if (IsPaused != was) ResetTimers();   // start fresh, never with an instant break
    }

    /// <summary>Works out whether the user has stepped away. Returns true while no active time should count.</summary>
    private bool UpdateAway(TickInput t, bool slept)
    {
        var busy = t.Block?.Kind is BlockKind.Call or BlockKind.FullScreen;
        var gone = t.Locked || t.Idle >= (busy ? BusyAwayAfter : AwayAfter) || (_away && t.Idle >= StopCountingAfter);

        // Being still is the whole point of a break, so it isn't "stepping away".
        if (_phase == Phase.OnBreak && !t.Locked && !slept) return t.Idle >= StopCountingAfter;

        if ((gone || slept) && !_away)
        {
            _away = true;
            _absenceCounted = !_breakCoversAbsence;
            if (_phase == Phase.OnBreak) _absenceCounted = false;   // the break itself gets the credit
            else { CancelOffer(); ResetTimers(); }
            if (_absenceCounted) Happened?.Invoke(new NaturalBreakStarted());
        }
        if (_away && !gone)
        {
            _away = false;
            if (_absenceCounted && !IsPaused && _block is null) Happened?.Invoke(new WelcomeBack());
        }
        return _away || (!busy && t.Idle >= StopCountingAfter);
    }

    private void RunBreak(TimeSpan step, bool leftThePc)
    {
        var offer = _offer!;
        if (leftThePc) { Complete(); return; }
        // Only a call interrupts a running break: our own dimmed screen can look like a full-screen app.
        if (!offer.Manual && _block?.Kind == BlockKind.Call) { HoldOffer(); return; }
        offer.Remaining -= step;
        if (offer.Remaining <= TimeSpan.Zero) Complete();
    }

    private void MakeOffer(ReminderKind kind, Block? held)
    {
        if (kind == ReminderKind.Posture)
        {
            _phase = Phase.Counting;
            _since[(int)kind] = TimeSpan.Zero;
            Happened?.Invoke(new PostureNudge(held));
            return;
        }
        var length = held is null ? HeadsUpLength : HeldOfferLength;
        _offer = new Offer
        {
            Kind = kind,
            HeldBecause = held,
            IncludesPosture = Settings.Posture.On && Left(ReminderKind.Posture) <= MergeWindow,
            Total = length,
            Remaining = length,
        };
        _phase = Phase.HeadsUp;
        Happened?.Invoke(new HeadsUpShown(_offer));
    }

    private void BeginBreak(Offer offer)
    {
        _offer = offer;
        offer.Total = offer.Remaining = TimeSpan.FromSeconds(Settings.For(offer.Kind).LengthSeconds);
        _phase = Phase.OnBreak;
        Happened?.Invoke(new BreakStarted(offer));
    }

    private void Complete()
    {
        ResetAfter(_offer!.Kind);
        _breakCoversAbsence = true;
        End(EndReason.Taken);
    }

    private void HoldOffer()
    {
        _heldBecause = _block;
        _clearFor = TimeSpan.Zero;
        End(EndReason.Held);
        _phase = Phase.Held;
    }

    private void CancelOffer()
    {
        if (_offer is not null) End(EndReason.Cancelled);
        _phase = Phase.Counting;
    }

    private void End(EndReason reason)
    {
        var offer = _offer!;
        _offer = null;
        _phase = Phase.Counting;
        Happened?.Invoke(new BreakEnded(offer, reason));
    }

    /// <summary>After a break, restart its timer and any smaller reminder it covered.</summary>
    private void ResetAfter(ReminderKind kind)
    {
        SnoozesUsed = 0;
        _snoozeLeft = TimeSpan.Zero;
        foreach (var k in Kinds)
            if (k == kind || (k < kind && (kind == ReminderKind.Move || Left(k) <= MergeWindow)))
                _since[(int)k] = TimeSpan.Zero;
    }

    private void ResetTimers()
    {
        Array.Clear(_since);
        SnoozesUsed = 0;
        _snoozeLeft = TimeSpan.Zero;
    }

    private TimeSpan Left(ReminderKind k)
    {
        var left = _minute * Settings.For(k).EveryMinutes - _since[(int)k];
        if (left < _snoozeLeft) left = _snoozeLeft;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>The next reminder. If a bigger one is due within two minutes, wait and do just that one.</summary>
    private NextUp? FindNext()
    {
        NextUp? next = null;
        foreach (var k in Kinds)
            if (Settings.For(k).On && (next is null || Left(k) <= next.In)) next = new(k, Left(k));
        if (next is null) return null;
        for (var k = next.Kind + 1; k <= ReminderKind.Move; k++)
            if (Settings.For(k).On && Left(k) <= next.In + MergeWindow) next = new(k, Left(k));
        return next;
    }

    private NextUp? FindThen(NextUp first)
    {
        NextUp? then = null;
        foreach (var k in Kinds)
            if (k > first.Kind && Settings.For(k).On && (then is null || Left(k) < then.In)) then = new(k, Left(k));
        return then;
    }
}
