using Unhunch.Core;

namespace Unhunch.App;

/// <summary>Decides which popup is on screen. There is only ever one toast and one break card.</summary>
internal sealed class Popups(Host host)
{
    private readonly Dimmer _dimmer = new();
    private ToastWindow? _toast;
    private BreakWindow? _card;
    private Idea? _idea, _cue;
    private (string Words, string? Button)? _problem;   // comes back if another toast covers it

    /// <summary>What is on the break card now, or was a moment ago.</summary>
    public Idea? CurrentIdea => _idea;

    /// <summary>"Show another" on the break card.</summary>
    public Idea NextIdea() => _idea = host.Ideas.Next(_idea!.Kind);

    public bool Visible => _toast is not null || _card is not null;

    public void Handle(EngineEvent e)
    {
        switch (e)
        {
            case HeadsUpShown { Offer: var offer }:
                Pick(offer);
                Show(ToastWindow.HeadsUp(host, offer, _idea!));
                break;
            case BreakStarted { Offer: var offer }:
                if (offer.Manual) Pick(offer);
                var quiet = _toast;
                _toast = null;
                if (quiet is { Tag: "problem" }) quiet.Tag = "covered";
                quiet?.Close();
                _card?.Finish(null);
                _dimmer.Show(host.Settings.StrictMode && !offer.Manual);
                var card = _card = new BreakWindow(host, offer, _idea!, _cue, NextIdea);
                card.Closed += (_, _) => { if (_card == card) _card = null; AfterClose(); };
                card.Show();
                break;
            case BreakEnded { Offer: var offer, Reason: var reason }:
                _dimmer.Hide();
                Result(offer, reason);
                break;
            case PostureNudge { HeldBecause: var held }:
                var cue = host.Ideas.Next(ReminderKind.Posture);
                Show(ToastWindow.Message(host, cue.Icon, cue.Title, cue.Text, 10, held, ("Got it", null)));
                break;
            case WelcomeBack:
                Info("hello", "Welcome back", "That counted as a break.", 5);
                break;
        }
    }

    private void Pick(Offer offer)
    {
        _idea = host.Ideas.Next(offer.Kind);
        _cue = offer.IncludesPosture ? host.Ideas.Next(ReminderKind.Posture) : null;
    }

    private void Result(Offer offer, EndReason reason)
    {
        var next = Wording.Status(host.Status, Host.Now).Main + ".";
        var (icon, title, text) = reason switch
        {
            EndReason.Taken => ("done", "Done. Nice work.", next),
            EndReason.Skipped => ("done", "Skipped", next),
            EndReason.Snoozed => ("pause", "Snoozed", "Back in 5 min."),
            EndReason.Cancelled when offer.Manual => ("done", "Stopped", next),
            _ => (null, "", ""),   // a call started or reminders were paused: just get out of the way
        };
        if (_card is not null) { _card.Finish(icon, title, text); return; }
        if (icon is not null) { Info(icon, title, text, 3); return; }
        var toast = _toast;
        _toast = null;
        toast?.Close();
    }

    public void Info(string icon, string title, string text, double seconds, params (string, Action?)[] buttons) =>
        Show(ToastWindow.Message(host, icon, title, text, seconds, null, buttons));

    public void Problem(string words, string? button)
    {
        _problem = (words, button);
        if (Visible) return;   // AfterClose shows it once the current popup is gone
        ShowProblem();
    }

    public void HideProblem()
    {
        if (_problem is null) return;
        _problem = null;
        if (_toast is { Tag: "problem" }) _toast.Close();
    }

    private void ShowProblem()
    {
        var (words, button) = _problem!.Value;
        var toast = ToastWindow.Message(host, "problem", "Something needs attention", words, 0, null,
            button is null ? [] : [(button, host.RetryProblem)]);
        toast.Tag = "problem";
        toast.Closed += (_, _) => { if (toast.Tag is "problem") _problem = null; };
        Show(toast);
    }

    private void Show(ToastWindow toast)
    {
        var old = _toast;
        if (old is { Tag: "problem" }) old.Tag = "covered";
        _toast = toast;
        old?.Close();
        toast.Closed += (_, _) => { if (_toast == toast) _toast = null; AfterClose(); };
        toast.Show();
    }

    private void AfterClose()
    {
        if (Visible) return;
        if (_problem is not null) host.Later(() => { if (!Visible && _problem is not null) ShowProblem(); });
        host.FreeMemorySoon();
    }

    public void Update()
    {
        _toast?.Update();
        _card?.Update();
    }

    public void FocusBreak() => _card?.TakeKeyboard();

    public void CloseAll()
    {
        _problem = null;
        _dimmer.Hide();
        _card?.Finish(null);
        _toast?.Close();
    }
}
