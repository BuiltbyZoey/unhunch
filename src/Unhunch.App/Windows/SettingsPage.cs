using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>Every setting. Changes apply and save at once, so there is no Save button to forget.</summary>
internal sealed class SettingsPage : UserControl, IPage
{
    private readonly Host _host;
    private readonly StackPanel _stack = new();
    private AppSettings S => _host.Settings;

    // Parts that change while the page is open
    private TextBlock _callNow = null!, _hotkeyText = null!, _hotkeyNote = null!, _startNote = null!;
    private Button _ignoreCall = null!, _changeKeys = null!, _openStartup = null!;
    private StackPanel _ignored = null!, _hours = null!;
    private CheckBox _startSwitch = null!;
    private bool _capturing;

    // Kept after a rebuild, so Undo is still there after resetting the settings
    private AppSettings? _oldSettings;
    private StatsData? _oldStats;

    public SettingsPage(Host host)
    {
        _host = host;
        Content = _stack;
        PreviewKeyDown += OnKey;
        Build();
    }

    private void Build()
    {
        _stack.Children.Clear();
        Heading("Reminders");
        Reminder(ReminderKind.Posture, "Posture nudge", "A small cue in the corner. When an eye break is due at the same time, it joins that instead.");
        Reminder(ReminderKind.Eyes, "Eye break", "Rests your eyes with the 20-20-20 rule.", 5, 60, 5);
        Reminder(ReminderKind.Move, "Move break", "Suggests an exercise, such as air squats.", 60, 15 * 60, 60);

        Heading("How firm");
        _stack.Children.Add(Parts.Card(
            Parts.Row("Snoozes in a row", "After this many, Snooze rests until the next break is done or skipped",
                new Stepper("Snoozes in a row", S.SnoozeLimit, 0, 5, 1, n => n == 0 ? "None" : n.ToString(), n => { S.SnoozeLimit = n; Save(); })),
            Parts.Row("Strict mode", "Darkens the screen and removes Snooze and Skip. You can still end a break by clicking twice.",
                Parts.Switch("Strict mode", S.StrictMode, on => { S.StrictMode = on; Save(); }), 16)));

        Heading("Wait while I'm busy");
        _callNow = Parts.Text("", "Caption");
        _callNow.VerticalAlignment = VerticalAlignment.Center;
        _ignoreCall = Parts.Button("Don't pause for this app", "SecondaryButton", IgnoreCurrentApp);
        _ignored = new StackPanel();
        _stack.Children.Add(Parts.Card(
            Parts.Row("In a call", "When an app is using the microphone or camera. Unhunch never listens or looks, it only asks Windows.",
                Parts.Switch("Pause in a call", S.PauseInCalls, on => { S.PauseInCalls = on; Save(); })),
            Parts.Split(_callNow, _ignoreCall, 8), _ignored,
            Parts.Row("Full screen", "Games, films and presentations",
                Parts.Switch("Pause in full screen", S.PauseInFullScreen, on => { S.PauseInFullScreen = on; Save(); }), 16),
            Parts.Row("Do Not Disturb", "When it's on in Windows",
                Parts.Switch("Pause during Do Not Disturb", S.PauseInDoNotDisturb, on => { S.PauseInDoNotDisturb = on; Save(); }), 16)));
        ShowIgnored();

        Heading("Working hours");
        _hours = Hours();
        _hours.Visibility = Parts.If(S.WorkingHours.On);
        _stack.Children.Add(Parts.Card(
            Parts.Row("Only remind me during working hours", "Quiet in the evening and on days off",
                Parts.Switch("Working hours", S.WorkingHours.On, on => { S.WorkingHours.On = on; _hours.Visibility = Parts.If(on); Save(); })),
            _hours));

        Heading("Shortcut and start-up");
        _hotkeyText = Parts.Text("", "Strong");
        _hotkeyText.VerticalAlignment = VerticalAlignment.Center;
        _hotkeyText.Margin = new Thickness(0, 0, 12, 0);
        _changeKeys = Parts.Button("Change", "SecondaryButton", ToggleCapture);
        _hotkeyNote = Parts.Text("", "Caption");
        _hotkeyNote.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        _startSwitch = Parts.Switch("Start with Windows", S.StartWithWindows, SetAutostart);
        _startNote = Parts.Text("", "Caption");
        _startNote.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        _openStartup = Parts.Button("Open Windows start-up settings", "SecondaryButton", OpenStartupSettings);
        _openStartup.HorizontalAlignment = HorizontalAlignment.Left;
        _stack.Children.Add(Parts.Card(
            Parts.Row("Take a break now", "Works in any app", Parts.Line(_hotkeyText, _changeKeys)), _hotkeyNote,
            Parts.Row("Start with Windows", null, _startSwitch, 16), _startNote, _openStartup));
        ShowHotkey(_host.Keys.Working ? null : $"Another app already uses {Hotkey.Name(S.Hotkey)}. Choose different keys.");
        ShowAutostart(null);

        Heading("Your data");
        _stack.Children.Add(Parts.Card(
            Parts.Row("Everything stays on this PC", "Unhunch never goes online", Parts.Button("Open data folder", "SecondaryButton", () => _host.OpenFolder(_host.Folder))),
            Reset("Reset stats", "Clears active time, breaks and your streak", "Stats cleared", () => _oldStats is not null,
                () => _oldStats = _host.ResetStats(), () => { _host.RestoreStats(_oldStats!); _oldStats = null; }),
            Reset("Reset settings", "Back to the defaults. Your exercises and stats stay.", "Settings reset", () => _oldSettings is not null,
                () => { _oldSettings = _host.ReplaceSettings(new AppSettings { Places = S.Places }); Rebuild(); },
                () => { _host.ReplaceSettings(_oldSettings!); _oldSettings = null; Rebuild(); })));
        var version = typeof(Host).Assembly.GetName().Version!;
        _stack.Children.Add(Parts.Text($"Unhunch {version.ToString(3)}. Free and open source, MIT licence.", "Caption", new Thickness(0, 4, 0, 0)));
    }

    /// <summary>Rebuilds after the current click has finished, keeping the scroll position.</summary>
    private void Rebuild() => _host.Later(() => { Build(); Update(); });

    private void Heading(string text) => _stack.Children.Add(Parts.Text(text, "TitleSmall", new Thickness(0, _stack.Children.Count == 0 ? 0 : 10, 0, 10)));

    private void Save() => _host.SaveSettings();

    private void Reminder(ReminderKind kind, string title, string detail, int min = 0, int max = 0, int step = 0)
    {
        var r = S.For(kind);
        var more = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), Visibility = Parts.If(r.On) };
        void Add(string label, UIElement control)
        {
            var words = Parts.Text(label, "Caption", new Thickness(0, 0, 8, 0));
            words.VerticalAlignment = VerticalAlignment.Center;
            var line = Parts.Line(words, control);
            line.Margin = new Thickness(0, 0, 24, 4);
            more.Children.Add(line);
        }
        Add("Every", new Stepper($"{title} every", r.EveryMinutes, 5, 180, 5, n => $"{n} min",
            n => { r.EveryMinutes = n; _host.Engine.RestartTimer(kind); Save(); }));
        if (max > 0)
            Add("For", new Stepper($"{title} length", r.LengthSeconds, min, max, step, Wording.Length, n => { r.LengthSeconds = n; Save(); }));
        _stack.Children.Add(Parts.Card(
            Parts.Row(title, detail, Parts.Switch(title, r.On, on =>
            {
                r.On = on;
                more.Visibility = Parts.If(on);
                _host.Engine.RestartTimer(kind);
                Save();
            })), more));
    }

    private StackPanel Hours()
    {
        var h = S.WorkingHours;
        var note = Parts.Text("", "Caption");
        void Note() => note.Text = h.Days.Count == 0 ? "Pick at least one day, or reminders stay paused."
            : h.StartMinute == h.EndMinute ? "Both times are the same, so this covers the whole day."
            : h.EndMinute < h.StartMinute ? "This runs past midnight into the next day." : "";
        string Clock(int m) => Wording.Clock(DateTime.Today.AddMinutes(m));
        var from = Parts.Text("From", "Caption", new Thickness(0, 0, 8, 0));
        var to = Parts.Text("to", "Caption", new Thickness(12, 0, 8, 0));
        from.VerticalAlignment = to.VerticalAlignment = VerticalAlignment.Center;
        var times = Parts.Line(from, new Stepper("Start time", h.StartMinute, 0, 1440, 30, Clock, m => { h.StartMinute = m; Note(); Save(); }, true),
            to, new Stepper("End time", h.EndMinute, 0, 1440, 30, Clock, m => { h.EndMinute = m; Note(); Save(); }, true));
        times.Margin = new Thickness(0, 14, 0, 10);

        var days = new WrapPanel();
        var format = CultureInfo.CurrentCulture.DateTimeFormat;
        for (var i = 0; i < 7; i++)
        {
            var day = (DayOfWeek)(((int)format.FirstDayOfWeek + i) % 7);
            days.Children.Add(Parts.Chip(format.GetAbbreviatedDayName(day), h.Days.Contains(day), on =>
            {
                if (on) h.Days.Add(day); else h.Days.Remove(day);
                Note();
                Save();
            }));
        }
        Note();
        var all = new StackPanel();
        all.Children.Add(times);
        all.Children.Add(days);
        all.Children.Add(note);
        return all;
    }

    // ---- Calls ----

    private void IgnoreCurrentApp()
    {
        if (_host.AppInCall is not { } app) return;
        S.IgnoredApps.Add(app.Id);
        _host.RecheckPauses();
        ShowIgnored();
        Save();
    }

    private void ShowIgnored()
    {
        _ignored.Children.Clear();
        foreach (var id in S.IgnoredApps.ToList())
        {
            var name = CallSource.NiceName(id);
            var words = Parts.Text($"Ignoring {name}", "Caption");
            words.VerticalAlignment = VerticalAlignment.Center;
            _ignored.Children.Add(Parts.Split(words, Parts.Button("Pause for it again", "LinkButton", () =>
            {
                S.IgnoredApps.Remove(id);
                _host.RecheckPauses();
                ShowIgnored();
                Save();
            })));
        }
    }

    // ---- Shortcut ----

    private void ToggleCapture()
    {
        if (_capturing) { StopCapture(null); return; }
        _capturing = true;
        _host.Keys.Release();   // so pressing the current keys doesn't start a break
        _hotkeyText.Text = "Press the new keys…";
        _changeKeys.Content = "Cancel";
        _hotkeyNote.Visibility = Visibility.Collapsed;
        Focusable = true;
        Focus();
    }

    private void StopCapture(string? problem)
    {
        _capturing = false;
        Focusable = false;
        var old = _host.Keys.Register(S.Hotkey);
        ShowHotkey(problem ?? old);
    }

    private void ShowHotkey(string? problem)
    {
        _hotkeyText.Text = Hotkey.Name(S.Hotkey);
        _changeKeys.Content = problem is null ? "Change" : "Try again";
        _hotkeyNote.Text = problem ?? "";
        _hotkeyNote.Visibility = Parts.If(problem is not null);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (!_capturing) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;   // so the keyboard can still reach Cancel
        if (e.OriginalSource == _changeKeys && key is Key.Enter or Key.Space) return;
        e.Handled = true;
        if (key == Key.Escape) { StopCapture(null); return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        var held = Keyboard.Modifiers;
        if ((held & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
        {
            StopCapture("Hold Ctrl or Alt together with another key, so it doesn't get in the way of typing.");
            return;
        }
        var wanted = new HotkeySettings { Modifiers = (int)held, Key = KeyInterop.VirtualKeyFromKey(key) };
        if (_host.Keys.Register(wanted) is not null)
        {
            StopCapture($"Another app already uses {Hotkey.Name(wanted)}, so your old keys were kept.");
            return;
        }
        S.Hotkey = wanted;
        StopCapture(null);
        Save();
    }

    // ---- Start-up ----

    private void SetAutostart(bool on)
    {
        var problem = _host.ApplyAutostart(on);
        if (problem is null) { S.StartWithWindows = on; Save(); }
        else _startSwitch.IsChecked = !on;
        ShowAutostart(problem is null ? null : problem + " Flip the switch to try again.");
    }

    private void ShowAutostart(string? problem)
    {
        var off = S.StartWithWindows && Autostart.TurnedOffInWindows();
        _startNote.Text = problem ?? (off ? "Windows itself has this switched off, so Unhunch won't start on its own. Turn Unhunch on in Windows' start-up settings." : "");
        _startNote.Visibility = Parts.If(_startNote.Text.Length > 0);
        _openStartup.Visibility = Parts.If(off);
    }

    private void OpenStartupSettings()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception)
        {
            _host.ReportProblem("Windows Settings couldn't be opened. Open it yourself, then go to Apps, then Startup.", "Try again", OpenStartupSettings);
        }
    }

    // ---- Resets ----

    /// <summary>A button that asks once, right there in the page, and then offers Undo.</summary>
    private static Grid Reset(string title, string detail, string doneText, Func<bool> isDone, Action reset, Action undo)
    {
        var holder = Parts.Line();
        var row = Parts.Row(title, detail, holder, 16);
        void Set(params UIElement[] items) { holder.Children.Clear(); foreach (var i in items) holder.Children.Add(i); if (items[^1] is Button last) last.Margin = default; }
        void Idle() => Set(Parts.Button(title + "…", "SecondaryButton", Ask));
        void Ask()
        {
            var cancel = Parts.Button("Cancel", "SecondaryButton", Idle);
            Set(Parts.Button("Reset", "DangerButton", () => { reset(); Done(); }), cancel);
            cancel.Focus();
        }
        void Done()
        {
            var words = Parts.Text(doneText, "Caption", new Thickness(0, 0, 10, 0));
            words.VerticalAlignment = VerticalAlignment.Center;
            Set(words, Parts.Button("Undo", "SecondaryButton", () => { undo(); Idle(); }));
        }
        if (isDone()) Done(); else Idle();
        return row;
    }

    public void Update()
    {
        var app = _host.AppInCall;
        _callNow.Text = app is { } a ? $"{a.Name} is using your mic or camera now." : "";
        _callNow.Visibility = _ignoreCall.Visibility = Parts.If(app is not null);
    }

    public void Leave()
    {
        if (_capturing) StopCapture(null);
    }
}
