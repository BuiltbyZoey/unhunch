using System.Globalization;
using Unhunch.Core;

namespace Unhunch.Tests;

public class EngineTests
{
    private static readonly Block Call = new(BlockKind.Call, "Teams");
    private static readonly Block Game = new(BlockKind.FullScreen);

    /// <summary>A pretend PC: move its clock and see what the engine does.</summary>
    private sealed class Pc
    {
        public DateTimeOffset Now = new(2026, 3, 4, 10, 0, 0, TimeSpan.Zero);   // a Wednesday
        public readonly AppSettings Settings = new();
        public readonly List<EngineEvent> Events = [];
        public readonly BreakEngine Engine;
        public readonly StatsTracker Stats = new(new StatsData());

        public Pc(Action<AppSettings>? change = null)
        {
            change?.Invoke(Settings);
            Engine = new BreakEngine(Settings, Now);
            Engine.Happened += e => { Events.Add(e); Stats.Record(e, Now); };
        }

        public void Work(double minutes, Block? block = null) => Run(minutes * 60, _ => TimeSpan.Zero, block);
        public void Still(double minutes, Block? block = null) => Run(minutes * 60, s => TimeSpan.FromSeconds(s), block);
        public void Locked(double minutes) => Run(minutes * 60, s => TimeSpan.FromSeconds(s), null, true);

        private void Run(double seconds, Func<int, TimeSpan> idle, Block? block, bool locked = false)
        {
            for (var s = 1; s <= seconds; s++)
            {
                Now = Now.AddSeconds(1);
                Stats.AddActive(Engine.Tick(new TickInput(Now, idle(s), locked, block)), Now);
            }
        }

        public void Sleep(double minutes)
        {
            Now = Now.AddMinutes(minutes);
            Engine.Tick(new TickInput(Now, TimeSpan.Zero));
        }

        public int Count<T>() where T : EngineEvent => Events.OfType<T>().Count();
        public string Tip => Wording.Status(Engine.Status(Now), Now) is var (a, b) && b is not null ? a + "\n" + b : Wording.Status(Engine.Status(Now), Now).Main;
    }

    private static void OnlyMove(AppSettings s) { s.Posture.On = false; s.Eyes.On = false; }
    private static void OnlyEyes(AppSettings s) { s.Posture.On = false; s.Move.On = false; }

    [Fact]
    public void Eye_break_after_20_minutes_absorbs_the_posture_nudge()
    {
        var pc = new Pc();
        pc.Work(19.9);
        Assert.Empty(pc.Events);
        pc.Work(0.2);
        var offer = Assert.Single(pc.Events.OfType<HeadsUpShown>()).Offer;
        Assert.Equal(ReminderKind.Eyes, offer.Kind);
        Assert.True(offer.IncludesPosture);
        Assert.Equal(0, pc.Count<PostureNudge>());
        pc.Work(0.2);
        Assert.Equal(1, pc.Count<BreakStarted>());
        pc.Work(0.4);
        Assert.Equal(EndReason.Taken, Assert.Single(pc.Events.OfType<BreakEnded>()).Reason);
        Assert.Equal(1, pc.Stats.Today(pc.Now).EyeBreaks);
    }

    [Fact]
    public void Move_break_comes_after_45_minutes()
    {
        var pc = new Pc(OnlyMove);
        pc.Work(44.9);
        Assert.Empty(pc.Events);
        pc.Work(0.2);
        Assert.Equal(ReminderKind.Move, Assert.Single(pc.Events.OfType<HeadsUpShown>()).Offer.Kind);
    }

    [Fact]
    public void Posture_alone_is_only_a_nudge()
    {
        var pc = new Pc(s => { s.Eyes.On = false; s.Move.On = false; });
        pc.Work(41);
        Assert.Equal(2, pc.Count<PostureNudge>());
        Assert.Equal(0, pc.Count<HeadsUpShown>());
    }

    [Fact]
    public void Reminders_due_close_together_become_one()
    {
        var pc = new Pc(s => { s.Posture.On = false; s.Eyes.EveryMinutes = 44; });
        pc.Work(44.5);
        Assert.Empty(pc.Events);
        pc.Work(1);
        Assert.Equal(ReminderKind.Move, Assert.Single(pc.Events.OfType<HeadsUpShown>()).Offer.Kind);
    }

    [Fact]
    public void Stepping_away_resets_and_welcomes_back()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(15);
        pc.Still(6);
        Assert.Equal(1, pc.Count<NaturalBreakStarted>());
        Assert.Equal(0, pc.Count<WelcomeBack>());
        pc.Work(1);
        Assert.Equal(1, pc.Count<WelcomeBack>());
        pc.Work(18);
        Assert.Equal(0, pc.Count<HeadsUpShown>());
        pc.Work(2);
        Assert.Equal(1, pc.Count<HeadsUpShown>());
    }

    [Fact]
    public void A_short_pause_does_not_reset()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(15);
        pc.Still(3);          // two minutes count as reading, the third doesn't
        pc.Work(2.9);
        Assert.Equal(0, pc.Count<HeadsUpShown>());
        pc.Work(0.3);
        Assert.Equal(1, pc.Count<HeadsUpShown>());
        Assert.Equal(0, pc.Count<NaturalBreakStarted>());
    }

    [Fact]
    public void Lock_and_sleep_count_as_breaks()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(15);
        pc.Locked(0.5);
        pc.Work(10);
        Assert.Equal(1, pc.Count<WelcomeBack>());
        pc.Sleep(120);
        Assert.Equal(2, pc.Count<WelcomeBack>());
        Assert.Equal(2, pc.Stats.Today(pc.Now).NaturalBreaks);
        Assert.InRange(pc.Stats.Today(pc.Now).ActiveSeconds, 24 * 60, 26 * 60);   // sleep isn't active time
    }

    [Fact]
    public void Listening_quietly_in_a_call_is_not_stepping_away()
    {
        var pc = new Pc(OnlyMove);
        pc.Still(30, Call);
        Assert.Equal(0, pc.Count<NaturalBreakStarted>());
        Assert.InRange(pc.Stats.Today(pc.Now).ActiveSeconds, 29 * 60, 30 * 60);
    }

    [Fact]
    public void Break_waits_for_the_call_then_says_why()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(19);
        pc.Work(20, Call);
        Assert.Empty(pc.Events);
        Assert.Equal("Paused: you're in a call\nTeams is using your mic or camera. Eye break is waiting", pc.Tip);
        pc.Work(0.2);
        var offer = Assert.Single(pc.Events.OfType<HeadsUpShown>()).Offer;
        Assert.Equal("Held back while you were in a call.", Wording.HeldBack(offer.HeldBecause!));
        Assert.Equal(BreakEngine.HeldOfferLength, offer.Total);
    }

    [Fact]
    public void Heads_up_disappears_when_a_game_starts()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(20.05);
        Assert.Equal(Phase.HeadsUp, pc.Engine.Phase);
        pc.Work(1, Game);
        Assert.Equal(Phase.Held, pc.Engine.Phase);
        pc.Work(0.2);
        Assert.Equal(Phase.HeadsUp, pc.Engine.Phase);
    }

    [Fact]
    public void Only_a_call_interrupts_a_running_break()
    {
        var pc = new Pc(OnlyMove);
        pc.Work(45.5);
        Assert.Equal(Phase.OnBreak, pc.Engine.Phase);
        pc.Work(1, Game);
        Assert.Equal(Phase.OnBreak, pc.Engine.Phase);
        pc.Work(0.1, Call);
        Assert.Equal(Phase.Held, pc.Engine.Phase);
    }

    [Fact]
    public void Snooze_runs_out_after_two_and_explains_itself()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(20.05);
        for (var i = 0; i < 2; i++)
        {
            Assert.True(pc.Engine.CanSnooze);
            pc.Engine.Snooze();
            Assert.Equal("Snoozed: eye break in 5 min", pc.Tip);
            pc.Work(4.9);
            Assert.Equal(Phase.Counting, pc.Engine.Phase);
            pc.Work(0.15);
            Assert.Equal(Phase.HeadsUp, pc.Engine.Phase);
        }
        Assert.False(pc.Engine.CanSnooze);
        Assert.Equal("You've snoozed twice in a row, so Snooze rests until after this eye break.",
            Wording.WhyNoSnooze(pc.Settings, pc.Engine.SnoozesUsed, ReminderKind.Eyes));
        pc.Engine.Snooze();
        Assert.Equal(Phase.HeadsUp, pc.Engine.Phase);
        pc.Engine.Skip();
        Assert.Equal(0, pc.Engine.SnoozesUsed);
        Assert.Equal(1, pc.Stats.Today(pc.Now).Skipped);
    }

    [Fact]
    public void Break_taken_while_away_from_the_keyboard_is_counted_once()
    {
        var pc = new Pc(OnlyMove);
        pc.Work(45.05);
        pc.Still(12);         // walks off during the heads-up and stays away
        pc.Work(1);
        Assert.Equal(1, pc.Stats.Today(pc.Now).MoveBreaks);
        Assert.Equal(0, pc.Count<NaturalBreakStarted>());
        Assert.Equal(0, pc.Count<WelcomeBack>());
    }

    [Fact]
    public void Manual_break_works_in_a_call_and_stopping_is_not_a_skip()
    {
        var pc = new Pc();
        pc.Work(1, Call);
        pc.Engine.TakeBreakNow();
        pc.Work(1, Call);
        Assert.Equal(Phase.OnBreak, pc.Engine.Phase);
        Assert.False(pc.Engine.CanSnooze);
        pc.Engine.Skip();
        Assert.Equal(0, pc.Stats.Today(pc.Now).Skipped);
        pc.Engine.TakeBreakNow();
        pc.Engine.Finish();
        Assert.Equal(1, pc.Stats.Today(pc.Now).MoveBreaks);
    }

    [Fact]
    public void Pause_is_quiet_and_starts_fresh()
    {
        var pc = new Pc(OnlyEyes);
        pc.Work(20.05);
        pc.Engine.PauseUntil(pc.Now.AddMinutes(30));
        Assert.Equal(Phase.Counting, pc.Engine.Phase);
        pc.Work(29);
        Assert.Equal(1, pc.Count<HeadsUpShown>());
        pc.Work(20);
        Assert.Equal(1, pc.Count<HeadsUpShown>());
        pc.Work(2);
        Assert.Equal(2, pc.Count<HeadsUpShown>());
    }

    [Fact]
    public void Working_hours_stop_the_evening_nag()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        var pc = new Pc(s => { OnlyEyes(s); s.WorkingHours.On = true; s.WorkingHours.EndMinute = 10 * 60 + 15; });
        pc.Work(60);
        Assert.Empty(pc.Events);
        Assert.Equal("Paused until 9 AM\nOutside your working hours", pc.Tip);
        pc.Engine.PauseUntilTomorrow(pc.Now);
        Assert.Equal("Paused until 9 AM", pc.Tip);
    }

    [Fact]
    public void Night_shift_hours_cross_midnight()
    {
        var h = new WorkingHours { On = true, StartMinute = 22 * 60, EndMinute = 6 * 60, Days = [DayOfWeek.Wednesday] };
        DateTimeOffset At(int day, int hour) => new(2026, 3, day, hour, 0, 0, TimeSpan.Zero);
        Assert.True(h.Contains(At(4, 23)));
        Assert.True(h.Contains(At(5, 5)));
        Assert.False(h.Contains(At(4, 5)));
        Assert.False(h.Contains(At(5, 23)));
        Assert.Null(new WorkingHours { On = true, Days = [] }.NextStart(At(4, 1)));
    }

    [Fact]
    public void Changing_a_timer_never_fires_at_once()
    {
        var pc = new Pc(OnlyMove);
        pc.Work(40);
        pc.Settings.Move.EveryMinutes = 30;
        pc.Engine.RestartTimer(ReminderKind.Move);
        pc.Work(29);
        Assert.Empty(pc.Events);
    }

    [Fact]
    public void Turning_everything_off_is_explained()
    {
        var pc = new Pc(s => { OnlyMove(s); s.Move.On = false; });
        pc.Work(100);
        Assert.Empty(pc.Events);
        Assert.Equal("All reminders are off\nTurn one on in Settings", pc.Tip);
    }

    [Fact]
    public void Strict_mode_removes_snooze_and_says_so()
    {
        var pc = new Pc(s => { OnlyEyes(s); s.StrictMode = true; });
        pc.Work(20.05);
        Assert.False(pc.Engine.CanSnooze);
        Assert.StartsWith("Strict mode is on", Wording.WhyNoSnooze(pc.Settings, 0, ReminderKind.Eyes));
    }
}

public class StorageTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("unhunch").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Settings_survive_a_round_trip_and_a_damaged_file()
    {
        var file = new JsonFile<AppSettings>(Path.Combine(_dir, "settings.json"), JsonShapes.Default.AppSettings);
        Assert.Null(file.Load().Problem);
        var s = new AppSettings { StrictMode = true };
        s.WorkingHours.Days = [DayOfWeek.Sunday];
        Assert.Null(file.Save(s));
        Assert.Null(file.Save(s));
        Assert.Equal([DayOfWeek.Sunday], file.Load().Value.WorkingHours.Days);

        File.WriteAllText(file.Path, "{ oops");
        var (value, problem) = file.Load();
        Assert.True(value.StrictMode);
        Assert.Contains("last good copy", problem);
        Assert.True(File.Exists(file.Path + ".damaged"));
    }

    [Fact]
    public void A_save_that_fails_says_what_to_do()
    {
        var file = new JsonFile<StatsData>(Path.Combine(_dir, "stats.json"), JsonShapes.Default.StatsData);
        file.Save(new StatsData());
        using var busy = File.Open(file.Path, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Contains("try again", file.Save(new StatsData()));
    }

    [Fact]
    public void Streak_ignores_unused_days_and_today()
    {
        var now = new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.Zero);
        var stats = new StatsTracker(new StatsData());
        stats.Data.Days["2026-03-04"] = new() { ActiveSeconds = 9000, Skipped = 4 };
        stats.Data.Days["2026-03-05"] = new() { ActiveSeconds = 9000, EyeBreaks = 3 };
        stats.Data.Days["2026-03-06"] = new() { ActiveSeconds = 9000, NaturalBreaks = 2, MoveBreaks = 1 };
        stats.Data.Days["2026-03-08"] = new() { ActiveSeconds = 60 };
        stats.Data.Days["2026-03-09"] = new() { ActiveSeconds = 9000 };
        Assert.Equal(2, stats.Streak(now));
        var old = stats.Reset();
        Assert.Equal(0, stats.Streak(now));
        stats.Restore(old);
        Assert.Equal(2, stats.Streak(now));
    }

    [Fact]
    public void Finished_exercises_are_listed_and_saved()
    {
        var now = new DateTimeOffset(2026, 3, 9, 10, 0, 0, TimeSpan.Zero);
        var stats = new StatsTracker(new StatsData());
        void End(string id, EndReason reason, int minute)
        {
            var idea = IdeaLibrary.BuiltIn.First(i => i.Id == id);
            stats.Record(new BreakEnded(new Offer { Kind = idea.Kind, Total = TimeSpan.Zero }, reason), now.AddMinutes(minute), idea);
        }
        End("air-squat", EndReason.Taken, 0);
        End("blink", EndReason.Taken, 20);
        End("march", EndReason.Skipped, 45);
        End("calf-raise", EndReason.Taken, 90);
        End("air-squat", EndReason.Taken, 135);
        var file = new JsonFile<StatsData>(Path.Combine(_dir, "s.json"), JsonShapes.Default.StatsData);
        Assert.Null(file.Save(stats.Data));
        var groups = file.Load().Value.Days["2026-03-09"].DoneGroups();
        Assert.Equal(["Air squats", "Calf raises", "Blink slowly"], groups.Select(g => g.Title));
        Assert.Equal(2, groups[0].Times.Count);
    }

    [Fact]
    public void Looking_back_stops_at_the_oldest_day_within_30()
    {
        var now = new DateTimeOffset(2026, 3, 31, 10, 0, 0, TimeSpan.Zero);
        var stats = new StatsTracker(new StatsData());
        Assert.Equal(0, stats.OldestDaysBack(now));
        stats.Data.Days["2026-02-01"] = new();   // too old
        Assert.Equal(0, stats.OldestDaysBack(now));
        stats.Data.Days["2026-03-01"] = new() { Skipped = 7 };
        Assert.Equal(30, stats.OldestDaysBack(now));
        Assert.Equal(7, stats.Earlier(now, 30)!.Skipped);
        Assert.Null(stats.Earlier(now, 5));
        Assert.Equal("Yesterday", Wording.Day(now, 1));
    }

    [Fact]
    public void Ideas_rotate_and_the_last_one_stays_on()
    {
        var lib = new IdeaLibrary(new IdeasData());
        Assert.Equal("Air squats", lib.Next(ReminderKind.Move).Title);
        var seen = Enumerable.Range(0, 3).Select(_ => lib.Next(ReminderKind.Eyes).Id).ToHashSet();
        Assert.Equal(3, seen.Count);
        var eyes = lib.All(ReminderKind.Eyes).ToList();
        Assert.True(lib.SetOn(eyes[0], false));
        Assert.True(lib.SetOn(eyes[1], false));
        Assert.False(lib.SetOn(eyes[2], false));
        Assert.Equal(eyes[2], lib.Next(ReminderKind.Eyes));
    }
}
