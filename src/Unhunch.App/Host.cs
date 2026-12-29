using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>
/// The coordinator. About once a second it asks Windows what is going on, passes that to the engine, and
/// shows whatever the engine decides. The windows only ever talk to this class.
/// </summary>
internal sealed class Host
{
    private readonly JsonFile<AppSettings> _settingsFile;
    private readonly JsonFile<StatsData> _statsFile;
    private readonly JsonFile<IdeasData> _ideasFile;
    private readonly DispatcherTimer _timer = new();
    private readonly CallSource _calls;
    private readonly IPauseSource[] _pauseSources;   // calendar pausing would be added to this list
    private readonly TrayIcon _tray = new();
    private readonly Popups _popups;
    private readonly bool _testing;
    private readonly TimeSpan _minute;
    private MainWindow? _main;
    private FirstRunWindow? _firstRun;
    private bool _locked, _statsDirty;
    private Block? _block;
    private long _blockCheckedAt = long.MinValue / 2, _statsSavedAt;
    private Action? _retry;

    public Host(string folder, bool testing, TimeSpan minute, string? testCallStore)
    {
        Folder = folder;
        _testing = testing;
        _minute = minute;
        IconView.UserFolder = Path.Combine(folder, "Icons");
        _settingsFile = new(Path.Combine(folder, "settings.json"), JsonShapes.Default.AppSettings, "Your settings");
        _statsFile = new(Path.Combine(folder, "stats.json"), JsonShapes.Default.StatsData, "Your stats");
        _ideasFile = new(Path.Combine(folder, "ideas.json"), JsonShapes.Default.IdeasData, "Your own exercises");
        var (settings, p1) = _settingsFile.Load();
        var (stats, p2) = _statsFile.Load();
        var (ideas, p3) = _ideasFile.Load();
        settings.Repair();
        Settings = settings;
        Stats = new StatsTracker(stats);
        Ideas = new IdeaLibrary(ideas);
        _calls = new CallSource(testCallStore);
        _pauseSources = [_calls, new FullScreenSource(), new DoNotDisturbSource()];
        Engine = new BreakEngine(settings, Now, minute);
        Engine.Happened += OnEngine;
        _popups = new Popups(this);
        Keys = new Hotkey(_tray.Handle);
        Problem = p1 ?? p2 ?? p3;
    }

    public string Folder { get; }
    public AppSettings Settings { get; private set; }
    public StatsTracker Stats { get; }
    public IdeaLibrary Ideas { get; }
    public BreakEngine Engine { get; private set; }
    public Hotkey Keys { get; }
    public static DateTimeOffset Now => DateTimeOffset.Now;
    public EngineStatus Status => Engine.Status(Now);
    public (string Id, string Name)? AppInCall => _calls.Current;

    /// <summary>The problem to show, if any, with the words for its button.</summary>
    public string? Problem { get; private set; }
    public string? ProblemButton { get; private set; }

    /// <summary>Raised on every tick and after every change, so open windows can redraw.</summary>
    public event Action? Changed;
    public event Action? Saved;

    // ---- Starting and stopping ----

    public void Start(bool background)
    {
        _tray.Clicked += () => Open("Today");
        _tray.HotkeyPressed += OnHotkey;
        _tray.LockChanged += locked => { _locked = locked; Tick(); };
        _tray.ThemeChanged += Theme.Apply;
        _tray.ShuttingDown += SaveStats;
        _tray.BuildMenu = BuildMenu;
        _timer.Tick += (_, _) => Tick();

        var hotkeyProblem = Keys.Register(Settings.Hotkey);
        Tick();
        _timer.Start();

        if (Problem is not null) ReportProblem(Problem, null, null);
        else if (hotkeyProblem is not null && Settings.FirstRunDone) ReportProblem(hotkeyProblem, "Choose keys", () => Open("Settings"));

        if (!Settings.FirstRunDone) ShowFirstRun();
        else if (!background) Open("Today");
        else FreeMemorySoon();
    }

    private void ShowFirstRun()
    {
        _firstRun = new FirstRunWindow(this);
        _firstRun.Closed += (_, _) => { _firstRun = null; FreeMemorySoon(); };
        _firstRun.Show();
        _firstRun.Activate();
    }

    /// <summary>Called when the first-run screen is done or closed. Returns a problem, or null.</summary>
    public string? FinishFirstRun(bool startWithWindows)
    {
        Settings.StartWithWindows = startWithWindows;
        var problem = ApplyAutostart(startWithWindows) ?? _settingsFile.Save(Settings);
        if (problem is not null) return problem;
        CompleteFirstRun();
        return null;
    }

    public void CompleteFirstRun()
    {
        Settings.FirstRunDone = true;
        SaveSettings();
        foreach (var k in Enum.GetValues<ReminderKind>()) Engine.RestartTimer(k);
        Tick();
        var hotkey = Keys.Working ? $" Press {Hotkey.Name(Settings.Hotkey)} any time to take a break." : "";
        _popups.Info("done", "Unhunch is running",
            $"Look for its small tile near the clock, with the minutes to your next reminder. If it's hidden, click the ^ arrow and drag it out.{hotkey}", 12);
    }

    public void OpenFromShortcut()
    {
        if (_firstRun is not null) _firstRun.Activate(); else Open("Today");
    }

    public bool Quitting { get; private set; }

    public void Quit()
    {
        SaveStats();
        Quitting = true;
        _popups.CloseAll();
        _tray.Dispose();
        Application.Current.Shutdown();
    }

    // ---- The heartbeat ----

    private void Tick()
    {
        var now = Now;
        var clock = Environment.TickCount64;
        if (clock - _blockCheckedAt >= 3000)
        {
            _blockCheckedAt = clock;
            _block = null;
            foreach (var source in _pauseSources) _block ??= source.Check(Settings);
        }

        var input = new Native.LASTINPUTINFO { cbSize = 8 };
        Native.GetLastInputInfo(ref input);
        var idle = TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.dwTime));

        if (Settings.FirstRunDone)   // nothing starts until the first screen is answered
        {
            var active = Engine.Tick(new TickInput(now, idle, _locked, _block));
            Stats.AddActive(active, now);
            _statsDirty |= active > TimeSpan.Zero;
        }
        if (_statsDirty && clock - _statsSavedAt > 5 * 60_000) SaveStats();
        Refresh();

        // Look every second while something is on screen or about to happen, otherwise every five.
        var s = Status;
        var busy = _main is not null || _popups.Visible || s.Next?.In < TimeSpan.FromSeconds(75) || _minute < TimeSpan.FromMinutes(1)
            || s.Kind is StatusKind.OnBreak or StatusKind.HeadsUp;
        _timer.Interval = TimeSpan.FromSeconds(busy ? 1 : 5);
    }

    /// <summary>Asks Windows again right away, after a change to what counts as busy.</summary>
    public void RecheckPauses() { _blockCheckedAt = long.MinValue / 2; Tick(); }

    private void Refresh()
    {
        var s = Status;
        var (main, more) = Settings.FirstRunDone ? Wording.Status(s, Now) : ("Unhunch: finish the welcome screen to start", null);
        var look = s.Kind switch
        {
            StatusKind.OnBreak => TrayLook.Break,
            StatusKind.Counting or StatusKind.Snoozed or StatusKind.HeadsUp when Settings.FirstRunDone => TrayLook.Counting,
            _ => TrayLook.Paused,
        };
        _tray.Show(Settings.FirstRunDone ? Wording.IconText(s) : "–", look, more is null ? main : main + "\n" + more);
        _popups.Update();
        Changed?.Invoke();
    }

    private void OnEngine(EngineEvent e)
    {
        if (Stats.Record(e, Now, _popups.CurrentIdea)) { _statsDirty = true; SaveStats(); }
        _popups.Handle(e);
    }

    // ---- Things the user can do ----

    public void Do(Action action) { action(); Refresh(); }

    private void OnHotkey()
    {
        if (!Settings.FirstRunDone) { OpenFromShortcut(); return; }
        if (Engine.Phase == Phase.OnBreak) _popups.FocusBreak(); else Do(Engine.TakeBreakNow);
        Tick();
    }

    public void Pause(TimeSpan? length)
    {
        if (length is { } l) Engine.PauseUntil(Now + l); else Engine.PauseUntilTomorrow(Now);
        Refresh();
        _popups.Info("pause", Wording.Status(Status, Now).Main, "No reminders until then.", 6, ("Resume", Resume));
    }

    public void Resume()
    {
        Engine.Resume();
        Refresh();
        var (main, more) = Wording.Status(Status, Now);
        _popups.Info("done", "Reminders are back on", more is null ? main : $"{main}. {more}", 5);
    }

    private MenuLine[] BuildMenu()
    {
        if (!Settings.FirstRunDone) return [new("Finish the welcome screen", OpenFromShortcut), new("Quit Unhunch", Quit)];
        var s = Status;
        var (main, more) = Wording.Status(s, Now);
        var keys = Keys.Working ? "\t" + Hotkey.Name(Settings.Hotkey) : "";
        var lines = new List<MenuLine> { new(main) };
        if (more is not null) lines.Add(new(more));
        lines.Add(MenuLine.Separator);
        lines.Add(s.Kind == StatusKind.OnBreak ? new("Break in progress") : new("Take a break now" + keys, () => Do(Engine.TakeBreakNow)));
        lines.Add(s.Kind == StatusKind.PausedByUser
            ? new("Resume now", Resume)
            : new("Pause", Children: [new("For 30 minutes", () => Pause(TimeSpan.FromMinutes(30))), new("For 1 hour", () => Pause(TimeSpan.FromHours(1))), new("Until tomorrow", () => Pause(null))]));
        lines.AddRange([MenuLine.Separator, new("Today", () => Open("Today")), new("Exercises", () => Open("Exercises")),
            new("Settings", () => Open("Settings")), MenuLine.Separator, new("Quit Unhunch", Quit)]);
        return [.. lines];
    }

    public void Open(string page)
    {
        if (!Settings.FirstRunDone) { _firstRun?.Activate(); return; }
        if (_main is null)
        {
            _main = new MainWindow(this);
            _main.Closed += (_, _) => { _main = null; FreeMemorySoon(); };
        }
        _main.Go(page);
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _popups.HideProblem();   // the window shows it in its own banner
        Tick();
    }

    public void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            ReportProblem($"The folder couldn't be opened. You can find it yourself in File Explorer at {folder}", "Try again", () => OpenFolder(folder));
        }
    }

    // ---- Saving ----

    public void SaveSettings() => Finish(_settingsFile.Save(Settings), SaveSettings);

    public void SaveIdeas() => Finish(_ideasFile.Save(Ideas.Data), SaveIdeas);

    public void SaveStats()
    {
        _statsSavedAt = Environment.TickCount64;
        var problem = _statsFile.Save(Stats.Data);
        _statsDirty = problem is not null;
        if (problem is not null) ReportProblem(problem, "Try again", SaveStats);
        else if (_retry == SaveStats) ClearProblem();
    }

    private void Finish(string? problem, Action retry)
    {
        if (problem is not null) { ReportProblem(problem, "Try again", retry); return; }
        ClearProblem();
        Saved?.Invoke();
        Refresh();
    }

    public void ReportProblem(string words, string? button, Action? retry)
    {
        (Problem, ProblemButton, _retry) = (words, button, retry);
        if (_main is null) _popups.Problem(words, button);
        Changed?.Invoke();
    }

    public void ClearProblem()
    {
        (Problem, ProblemButton, _retry) = (null, null, null);
        _popups.HideProblem();
        Changed?.Invoke();
    }

    public void RetryProblem()
    {
        var retry = _retry;
        ClearProblem();
        retry?.Invoke();
    }

    public string? ApplyAutostart(bool on) => _testing ? null : Autostart.Set(on);

    /// <summary>Swaps in other settings (reset, or undo of a reset) and hands back the old ones.</summary>
    public AppSettings ReplaceSettings(AppSettings next)
    {
        var old = Settings;
        next.FirstRunDone = true;
        Settings = next;
        Engine.Settings = next;
        foreach (var k in Enum.GetValues<ReminderKind>()) Engine.RestartTimer(k);
        SaveSettings();
        if (Keys.Register(next.Hotkey) is { } p1) ReportProblem(p1, null, null);
        if (ApplyAutostart(next.StartWithWindows) is { } p2) ReportProblem(p2, null, null);
        Refresh();
        return old;
    }

    public StatsData ResetStats()
    {
        var old = Stats.Reset();
        SaveStats();
        Refresh();
        return old;
    }

    public void RestoreStats(StatsData old)
    {
        Stats.Restore(old);
        SaveStats();
        Refresh();
    }

    public void RememberPlace(string name, WindowPlace place)
    {
        Settings.Places[name] = place;
        if (_settingsFile.Save(Settings) is { } problem) ReportProblem(problem, "Try again", SaveSettings);
    }

    /// <summary>Runs something once the current click or close has finished.</summary>
    public void Later(Action action) => _timer.Dispatcher.BeginInvoke(action);

    /// <summary>A little after the last window closes, hand unused memory back to Windows.</summary>
    public void FreeMemorySoon()
    {
        var wait = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(4) };
        wait.Tick += (_, _) =>
        {
            wait.Stop();
            if (_main is not null || _firstRun is not null || _popups.Visible) return;
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
            using var me = Process.GetCurrentProcess();
            Native.SetProcessWorkingSetSize(me.Handle, -1, -1);
        };
        wait.Start();
    }
}
