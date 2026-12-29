using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>The card in the middle of the dimmed screen during a break.</summary>
internal sealed class BreakWindow : PopupWindow
{
    private readonly Offer _offer;
    private readonly bool _strict;
    private readonly IconView _picture = new() { Width = 104, Height = 104, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _title = Parts.Text("", "Title", new Thickness(0, 12, 0, 4));
    private readonly TextBlock _text = Parts.Text("");
    private readonly TextBlock _time = Parts.Text("", "Number");
    private readonly Action<double> _setBar;
    private bool _over;

    public BreakWindow(Host host, Offer offer, Idea idea, Idea? cue, Func<Idea> another) : base(host, "break", Spot.Centre, 460)
    {
        _offer = offer;
        _strict = host.Settings.StrictMode && !offer.Manual;
        var stack = new StackPanel { Margin = new Thickness(28) };
        Content = stack;
        if (offer.HeldBecause is not null) stack.Children.Add(HeldLine(offer.HeldBecause));
        _time.VerticalAlignment = VerticalAlignment.Top;
        System.Windows.Documents.Typography.SetNumeralAlignment(_time, FontNumeralAlignment.Tabular);
        stack.Children.Add(Parts.Split(_picture, _time));
        stack.Children.Add(_title);
        stack.Children.Add(_text);
        if (cue is not null)
        {
            var also = Parts.Styled(new Border { Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(8),
                Child = Parts.Text($"And your posture: {char.ToLower(cue.Title[0]) + cue.Title[1..]}. {cue.Text}", "Caption") }, "Card");
            also.SetResourceReference(Border.BackgroundProperty, "AccentTint");
            stack.Children.Add(also);
        }
        if (offer.Kind == ReminderKind.Eyes)
            stack.Children.Add(Parts.Text("No need to watch the timer. The screen brightens when time is up.", "Caption", new Thickness(0, 12, 0, 0)));
        var (bar, set) = Bar();
        _setBar = set;
        stack.Children.Add(bar);

        var buttons = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) };
        if (offer.Kind == ReminderKind.Move)
        {
            buttons.Children.Add(Parts.Button("I'm done", "PrimaryButton", () => host.Do(host.Engine.Finish), "Finishing early still counts"));
            if (host.Ideas.CountOn(ReminderKind.Move) > 1)
                buttons.Children.Add(Parts.Button("Show another", "SecondaryButton", () => Show(another())));
        }
        if (_strict) buttons.Children.Add(EndButton());
        else if (offer.Manual) buttons.Children.Add(Parts.Button("Stop", "LinkButton", () => host.Do(host.Engine.Skip), "Ends this break without counting it"));
        else
        {
            buttons.Children.Add(SnoozeButton());
            buttons.Children.Add(Parts.Button("Skip", "LinkButton", () => host.Do(host.Engine.Skip)));
        }
        foreach (Button b in buttons.Children) b.Margin = new Thickness(0, 0, 8, 8);
        stack.Children.Add(buttons);
        if (!offer.Manual && SnoozeReason(offer.Kind) is { } why) { why.Margin = new Thickness(0, 2, 0, 0); stack.Children.Add(why); }

        Show(idea);
        Update();
        Loaded += (_, _) => { Announce(_title); if (_strict) TakeKeyboard(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || _strict || _over) return;
            e.Handled = true;
            host.Do(host.Engine.Skip);
        };
        // In strict mode Alt+F4 would leave a dark screen with no card, so the card stays until the break ends.
        Closing += (_, e) => e.Cancel = !_over;
    }

    private void Show(Idea idea)
    {
        _picture.Set(idea.Icon);
        _title.Text = idea.Title;
        _text.Text = idea.Text;
    }

    private Button EndButton()
    {
        var asked = false;
        Button end = null!;
        end = Parts.Button("End break", "SecondaryButton", () =>
        {
            if (asked) { Host.Do(Host.Engine.Skip); return; }
            asked = true;
            end.Content = "Sure? Click again to end";
        }, "Strict mode is on, so this asks twice");
        return end;
    }

    public void Update()
    {
        if (_over) return;
        _time.Text = Wording.Countdown(_offer.Remaining);
        _setBar(_offer.Remaining / _offer.Total);
    }

    /// <summary>Replaces the card with what just happened, then closes.</summary>
    public void Finish(string? icon, string title = "", string text = "")
    {
        _over = true;
        if (icon is null) { Close(); return; }
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var heading = Parts.Text(title, "TitleSmall");
        words.Children.Add(heading);
        if (text.Length > 0) words.Children.Add(Parts.Text(text));
        var row = new DockPanel { Margin = new Thickness(28) };
        row.Children.Add(new IconView(icon, 52) { Margin = new Thickness(0, 0, 16, 0) });
        row.Children.Add(words);
        Content = row;
        Announce(heading);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        Closed += (_, _) => timer.Stop();
        timer.Start();
    }
}
