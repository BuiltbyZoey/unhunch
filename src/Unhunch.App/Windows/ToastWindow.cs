using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>The small popup in the corner: the heads-up before a break, and short messages.</summary>
internal sealed class ToastWindow : PopupWindow
{
    private readonly StackPanel _stack = new() { Margin = new Thickness(18) };
    private readonly TextBlock _title;
    private Action? _update;

    private ToastWindow(Host host, string icon, string title, string body, Block? held, bool closable) : base(host, "toast", Spot.BottomRight, 430)
    {
        Content = _stack;
        if (held is not null) _stack.Children.Add(HeldLine(held));
        _title = Parts.Text(title, "TitleSmall");
        Body = Parts.Text(body, "Body", new Thickness(0, 2, 0, 0));
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(_title);
        words.Children.Add(Body);

        var row = new DockPanel();
        var picture = new IconView(icon, 44) { Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(picture, Dock.Left);
        row.Children.Add(picture);
        if (closable)
        {
            var close = Parts.Button("✕", "LinkButton", Close, "Close");
            AutomationProperties.SetName(close, "Close");
            close.Margin = new Thickness(6, -6, -8, 0);
            close.VerticalAlignment = VerticalAlignment.Top;
            close.SetResourceReference(ForegroundProperty, "TextSecondary");
            DockPanel.SetDock(close, Dock.Right);
            row.Children.Add(close);
        }
        row.Children.Add(words);
        _stack.Children.Add(row);
        Loaded += (_, _) => Announce(_title);
    }

    private TextBlock Body { get; }

    /// <summary>"Starts in 10 s", with Start now, Snooze and Skip.</summary>
    public static ToastWindow HeadsUp(Host host, Offer offer, Idea idea)
    {
        var toast = new ToastWindow(host, idea.Icon, offer.Kind == ReminderKind.Move ? $"Move break: {char.ToLower(idea.Title[0]) + idea.Title[1..]}" : Wording.Title(offer.Kind), "", offer.HeldBecause, false);
        var (bar, set) = Bar();
        toast._stack.Children.Add(bar);
        var buttons = Parts.Line(Parts.Button("Start now", "PrimaryButton", () => host.Do(host.Engine.StartNow)));
        buttons.Margin = new Thickness(0, 14, 0, 0);
        if (!host.Settings.StrictMode)
        {
            buttons.Children.Add(toast.SnoozeButton());
            buttons.Children.Add(Parts.Button("Skip", "LinkButton", () => host.Do(host.Engine.Skip)));
        }
        toast._stack.Children.Add(buttons);
        if (toast.SnoozeReason(offer.Kind) is { } why) toast._stack.Children.Add(why);
        toast._update = () =>
        {
            toast.Body.Text = $"{Wording.Length(host.Settings.For(offer.Kind).LengthSeconds)}, starts in {Wording.Countdown(offer.Remaining)}";
            set(offer.Remaining / offer.Total);
        };
        toast._update();
        return toast;
    }

    /// <summary>A short message. Zero seconds means it stays until closed.</summary>
    public static ToastWindow Message(Host host, string icon, string title, string body, double seconds, Block? held = null, params (string Text, Action? Do)[] buttons)
    {
        var toast = new ToastWindow(host, icon, title, body, held, true);
        if (body.Length == 0) toast.Body.Visibility = Visibility.Collapsed;
        if (buttons.Length > 0)
        {
            var line = Parts.Line();
            line.Margin = new Thickness(58, 12, 0, 0);
            foreach (var (text, action) in buttons)
                line.Children.Add(Parts.Button(text, "SecondaryButton", () => { toast.Close(); action?.Invoke(); }));
            toast._stack.Children.Add(line);
        }
        if (seconds > 0)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            // Keep it while the mouse is on it: someone is reading or about to click.
            timer.Tick += (_, _) => { if (toast.IsMouseOver) return; timer.Stop(); toast.Close(); };
            toast.Closed += (_, _) => timer.Stop();
            timer.Start();
        }
        return toast;
    }

    public void Update() => _update?.Invoke();
}
