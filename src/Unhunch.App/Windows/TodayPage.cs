using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>What's next, and how today is going.</summary>
internal sealed class TodayPage : UserControl, IPage
{
    private readonly Host _host;
    private readonly TextBlock _main = Parts.Text("", "Title"), _more = Parts.Text("");
    private readonly Button _break, _pause;
    private readonly StackPanel _choices = Parts.Line();
    private readonly TextBlock _active, _taken, _takenMore, _skipped, _stretch, _streak, _streakMore, _hint;

    private readonly StackPanel _done = new();
    private string _doneDrawn = "";
    private int _back;   // how many days back we are looking; 0 is today
    private readonly TextBlock _day = Parts.Text("", "TitleSmall"), _doneTitle = Parts.Text("", "Strong");
    private readonly Button _older, _newer, _backToToday;
    private readonly Border _streakCard;

    public TodayPage(Host host)
    {
        _host = host;
        _main.Foreground = Brushes.White;
        _more.Foreground = Brushes.White;
        _break = OnBlue("", () => host.Do(host.Engine.TakeBreakNow), true);
        _pause = OnBlue("", TogglePause, false);
        var buttons = Parts.Line(_break, _pause);
        buttons.Margin = new Thickness(0, 18, 0, 0);
        foreach (var (text, length) in ((string, TimeSpan?)[])[("30 min", TimeSpan.FromMinutes(30)), ("1 hour", TimeSpan.FromHours(1)), ("Until tomorrow", null)])
            _choices.Children.Add(OnBlue(text, () => { _choices.Visibility = Visibility.Collapsed; host.Pause(length); }, false));
        _choices.Margin = new Thickness(0, 10, 0, 0);
        _choices.Visibility = Visibility.Collapsed;

        // The same gradient as Plainly's summary card.
        var hero = Parts.Card(_main, _more, buttons, _choices);
        hero.CornerRadius = new CornerRadius(20);
        hero.Padding = new Thickness(22);
        hero.Background = new LinearGradientBrush(Color.FromRgb(0x0A, 0x1A, 0x3F), Color.FromRgb(0x1E, 0x6B, 0xFF), 45);

        _older = Arrow("‹", "Earlier day", 1);
        _newer = Arrow("›", "Later day", -1);
        _backToToday = Parts.Button("Back to today", "LinkButton", () => { _back = 0; Update(); });
        _day.VerticalAlignment = VerticalAlignment.Center;
        var days = Parts.Split(_day, Parts.Line(_backToToday, _older, _newer));
        days.Margin = new Thickness(0, 6, 0, 12);
        days.MinHeight = 36;

        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-6, 0, -6, 0) };
        (_active, _) = Tile(tiles, "Active time", "Time at the keyboard");
        (_taken, _takenMore) = Tile(tiles, "Breaks taken", "");
        (_skipped, _) = Tile(tiles, "Breaks skipped", "Snoozing doesn't count as skipping");
        (_stretch, _) = Tile(tiles, "Longest stretch", "Without any break");

        _streak = Parts.Text("", "Strong");
        _streakMore = Parts.Text("", "Caption");
        _hint = Parts.Text("Your numbers fill in as you work. They stay in a file on this PC.", "Caption");

        var stack = new StackPanel();
        stack.Children.Add(hero);
        stack.Children.Add(days);
        stack.Children.Add(Parts.Card(_doneTitle, _done));
        stack.Children.Add(tiles);
        _streakCard = Parts.Card(_streak, _streakMore);
        stack.Children.Add(_streakCard);
        stack.Children.Add(_hint);
        Content = stack;
    }

    private Button Arrow(string sign, string name, int step)
    {
        var b = Parts.Button(sign, "SecondaryButton", () => { _back += step; Update(); });
        b.Width = b.Height = 32;
        b.Padding = default;
        b.FontSize = 18;
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        return b;
    }

    private static Button OnBlue(string text, Action click, bool strong)
    {
        var b = Parts.Button(text, "SecondaryButton", click);
        b.Background = strong ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x3D, 255, 255, 255));
        b.Foreground = strong ? new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x13)) : Brushes.White;
        return b;
    }

    private static (TextBlock Value, TextBlock Detail) Tile(Panel panel, string label, string detail)
    {
        var value = Parts.Text("", "Number");
        var more = Parts.Text(detail, "Caption");
        var card = Parts.Card(Parts.Text(label, "Strong"), value, more);
        card.Margin = new Thickness(6, 0, 6, 12);
        panel.Children.Add(card);
        return (value, more);
    }

    private void TogglePause()
    {
        if (_host.Engine.PausedUntil is not null) _host.Resume();
        else _choices.Visibility = Parts.If(_choices.Visibility != Visibility.Visible);
        Update();
    }

    /// <summary>One line per exercise or eye break, with how often and when. Redrawn only when it changes.</summary>
    private void ShowDone(DayStats day)
    {
        var state = $"{StatsTracker.DayKey(Host.Now)} {_back} {day.Done.Count} {day.Taken} {day.NaturalBreaks}";
        if (state == _doneDrawn) return;
        _doneDrawn = state;
        _done.Children.Clear();
        foreach (var g in day.DoneGroups())
        {
            var times = g.Times.Count <= 4 ? string.Join(", ", g.Times.Select(t => Wording.Clock(t.DateTime))) : $"Last at {Wording.Clock(g.Times[^1].DateTime)}";
            AddDone(g.Icon, g.Title, times, g.Times.Count);
        }
        if (day.NaturalBreaks > 0) AddDone("hello", "Stepped away", "Time away from the PC", day.NaturalBreaks);
        var unnamed = day.Taken - day.Done.Count;   // from before this list existed
        if (unnamed > 0)
            _done.Children.Add(Parts.Text($"{unnamed} {(unnamed == 1 ? "break was" : "breaks were")} finished before Unhunch started listing them.", "Caption", new Thickness(0, 10, 0, 0)));
        if (_done.Children.Count == 0)
            _done.Children.Add(Parts.Text(_back > 0 ? (day.ActiveSeconds > 0 ? "No finished breaks that day." : "Nothing was recorded that day.")
                : "Nothing yet. Exercises, stretches and eye breaks show up here when you finish them.", "Caption"));
    }

    private void AddDone(string icon, string title, string detail, int count)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Parts.Text(title));
        words.Children.Add(Parts.Text(detail, "Caption"));
        var left = new DockPanel();
        left.Children.Add(new IconView(icon, 34) { Margin = new Thickness(0, 0, 14, 0) });
        left.Children.Add(words);
        var times = Parts.Text(count == 1 ? "once" : $"{count} times", "Strong");
        times.VerticalAlignment = VerticalAlignment.Center;
        _done.Children.Add(Parts.Split(left, times, 12));
    }

    public void Update()
    {
        var s = _host.Status;
        var (main, more) = Wording.Status(s, Host.Now);
        _main.Text = main;
        _more.Text = more ?? "";
        _more.Visibility = Parts.If(more is not null);
        var onBreak = s.Kind == StatusKind.OnBreak;
        _break.IsEnabled = !onBreak;
        _break.Content = onBreak ? "Break in progress" : "Take a break now";
        _pause.Content = _host.Engine.PausedUntil is not null ? "Resume" : _choices.Visibility == Visibility.Visible ? "Cancel" : "Pause";

        var today = _host.Stats.Today(Host.Now);
        var oldest = _host.Stats.OldestDaysBack(Host.Now);
        _back = Math.Clamp(_back, 0, oldest);
        var past = _back > 0;
        var day = past ? _host.Stats.Earlier(Host.Now, _back) ?? new DayStats() : today;
        _day.Text = Wording.Day(Host.Now, _back);
        _older.IsEnabled = _back < oldest;
        _older.ToolTip = _older.IsEnabled ? "Earlier day" : _back == StatsTracker.DaysBack ? "You can look back 30 days" : "Nothing was recorded before this";
        _newer.IsEnabled = past;
        _newer.ToolTip = past ? "Later day" : "This is today";
        _backToToday.Visibility = _streakCard.Visibility = Visibility.Collapsed;
        (past ? _backToToday : (UIElement)_streakCard).Visibility = Visibility.Visible;
        _doneTitle.Text = past ? "What you did" : "What you did today";
        ShowDone(day);
        _active.Text = Wording.Total(day.ActiveSeconds);
        _taken.Text = day.Taken.ToString();
        _takenMore.Text = $"{day.MoveBreaks} Move, {day.EyeBreaks} eye" + (day.NaturalBreaks > 0 ? $". Plus {day.NaturalBreaks} by stepping away" : "");
        _skipped.Text = day.Skipped.ToString();
        _stretch.Text = Wording.Total(day.LongestStretchSeconds);

        var streak = _host.Stats.Streak(Host.Now);
        var left = StatsTracker.BreaksForStreak - day.Taken - day.NaturalBreaks;
        _streak.Text = streak == 0 ? "No streak yet" : streak == 1 ? "1 day streak" : $"{streak} day streak";
        _streakMore.Text = left > 0
            ? $"{left} more {(left == 1 ? "break" : "breaks")} today to {(streak == 0 ? "start one" : "keep it going")}. Stepping away counts too."
            : "Today counts. Days you don't use the PC never break it.";
        _hint.Visibility = Parts.If(!past && day.Taken + day.Skipped + day.NaturalBreaks == 0);
    }
}
