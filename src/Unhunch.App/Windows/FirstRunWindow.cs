using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>The one screen shown the first time: three reminders, all on, and one button.</summary>
internal sealed class FirstRunWindow : Window
{
    private readonly Host _host;
    private readonly Border _banner;
    private readonly TextBlock _problem = Parts.Text("");
    private readonly Button _start;
    private bool _startWithWindows = true, _done;

    public FirstRunWindow(Host host)
    {
        _host = host;
        Title = "Welcome to Unhunch";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Background");
        SetResourceReference(FontFamilyProperty, "Sans");
        var s = host.Settings;

        var stack = new StackPanel { Margin = new Thickness(28, 24, 28, 28) };
        Content = stack;
        stack.Children.Add(Parts.Text("Welcome to Unhunch", "Title"));
        stack.Children.Add(Parts.Text("Gentle reminders that wait while you're in a call or a game. These work as they are, so you can just press Start.", "Body", new Thickness(0, 4, 0, 16)));
        stack.Children.Add(Reminder("sit-tall", "Posture nudge", "A small reminder every 20 minutes", s.Posture));
        stack.Children.Add(Reminder("look-far", "Eye break", "20 seconds every 20 minutes: look at something 20 feet (6 metres) away", s.Eyes));
        stack.Children.Add(Reminder("air-squat", "Move break", "5 minutes every 45 minutes, with an exercise such as air squats", s.Move));
        stack.Children.Add(Parts.Row("Start with Windows", "So you never have to remember to open it",
            Parts.Switch("Start with Windows", true, on => _startWithWindows = on), 6));

        _banner = Parts.Card(_problem);
        _banner.Margin = new Thickness(0, 16, 0, 0);
        _banner.SetResourceReference(Border.BackgroundProperty, "DangerTint");
        _banner.Visibility = Visibility.Collapsed;
        stack.Children.Add(_banner);

        _start = Parts.Button("Start Unhunch", "PrimaryButton", Finish);
        _start.IsDefault = true;
        _start.Height = 42;
        _start.Margin = new Thickness(0, 20, 0, 0);
        stack.Children.Add(_start);
        var hint = Parts.Text("You can change all of this later in Settings.", "Caption", new Thickness(0, 10, 0, 0));
        hint.TextAlignment = TextAlignment.Center;
        stack.Children.Add(hint);

        SourceInitialized += (_, _) => Theme.Frame(this);
        Loaded += (_, _) => { Screens.Place(this, null, Spot.Centre); _start.Focus(); };
        // Closing with X means "the defaults are fine": start anyway, and the toast says it is running.
        Closed += (_, _) => { if (!_done && !host.Quitting) host.CompleteFirstRun(); };
    }

    private static Border Reminder(string icon, string title, string detail, ReminderSettings reminder)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        words.Children.Add(Parts.Text(title, "Strong"));
        words.Children.Add(Parts.Text(detail, "Caption"));
        var left = new DockPanel();
        left.Children.Add(new IconView(icon, 44) { Margin = new Thickness(0, 0, 14, 0) });
        left.Children.Add(words);
        return Parts.Card(Parts.Split(left, Parts.Switch(title, reminder.On, on => reminder.On = on)));
    }

    private void Finish()
    {
        _start.Content = "Starting…";
        _start.IsEnabled = false;
        // Let "Starting…" appear before doing the work.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            var problem = _host.FinishFirstRun(_startWithWindows);
            if (problem is null) { _done = true; Close(); return; }
            _problem.Text = problem + " You can also turn off \"Start with Windows\" above, or close this window to start anyway.";
            _banner.Visibility = Visibility.Visible;
            _start.Content = "Try again";
            _start.IsEnabled = true;
        });
    }
}
