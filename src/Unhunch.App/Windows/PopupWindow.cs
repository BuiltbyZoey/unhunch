using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>
/// The base for toasts and the break card. It floats on top but never takes the keyboard, so nobody's
/// typing is interrupted. It can be dragged, and opens next time where it was left.
/// </summary>
internal abstract class PopupWindow : Window
{
    private const int ExStyle = -20, NoActivate = 0x8000000, ToolWindow = 0x80;
    private readonly string _place;
    private readonly Spot _spot;
    protected Host Host { get; }

    protected PopupWindow(Host host, string place, Spot spot, double width)
    {
        (Host, _place, _spot, Width) = (host, place, spot, width);
        Title = "Unhunch";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Popup");
        SetResourceReference(FontFamilyProperty, "Sans");
        // Windows 11 draws the edge itself. Windows 10 needs a line so the popup stands out.
        if (Environment.OSVersion.Version.Build < 22000)
        {
            BorderThickness = new Thickness(1);
            SetResourceReference(BorderBrushProperty, "Border");
        }
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(hwnd, ExStyle, Native.GetWindowLong(hwnd, ExStyle) | NoActivate | ToolWindow);
            Theme.Frame(this);
        };
        Loaded += (_, _) => MoveIntoPlace();
        SizeChanged += (_, _) => { if (IsLoaded) MoveIntoPlace(); };
        MouseLeftButtonDown += OnDrag;
    }

    private void MoveIntoPlace() => Screens.Place(this, Host.Settings.Places.GetValueOrDefault(_place), _spot);

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        var before = Screens.Read(this);
        DragMove();
        var after = Screens.Read(this);
        if (before is null || after is null) return;   // it closed while being dragged
        if (after.X != before.X || after.Y != before.Y) Host.RememberPlace(_place, after);
    }

    /// <summary>Gives this popup the keyboard. Only done when the user asks with the hotkey, or in strict mode.</summary>
    public void TakeKeyboard()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(hwnd, ExStyle, Native.GetWindowLong(hwnd, ExStyle) & ~NoActivate);
        Activate();
        MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    /// <summary>Lets screen readers speak a popup that never takes focus.</summary>
    protected static void Announce(TextBlock text)
    {
        System.Windows.Automation.AutomationProperties.SetLiveSetting(text, System.Windows.Automation.AutomationLiveSetting.Polite);
        (UIElementAutomationPeer.FromElement(text) ?? UIElementAutomationPeer.CreatePeerForElement(text))
            ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>Snooze, or a greyed-out Snooze. The reason goes in its own line, see <see cref="Wording.WhyNoSnooze"/>.</summary>
    protected Button SnoozeButton()
    {
        var left = Host.Settings.SnoozeLimit - Host.Engine.SnoozesUsed;
        var can = Host.Engine.CanSnooze;
        var b = Parts.Button(can ? $"Snooze 5 min ({left} left)" : "Snooze 5 min", "SecondaryButton", () => Host.Do(Host.Engine.Snooze));
        b.IsEnabled = can;
        return b;
    }

    protected TextBlock? SnoozeReason(ReminderKind kind) =>
        Wording.WhyNoSnooze(Host.Settings, Host.Engine.SnoozesUsed, kind) is { } why ? Parts.Text(why, "Caption", new Thickness(0, 10, 0, 0)) : null;

    protected static TextBlock HeldLine(Block held)
    {
        var line = Parts.Text(Wording.HeldBack(held), "Caption", new Thickness(0, 0, 0, 8));
        line.FontWeight = FontWeights.SemiBold;
        line.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        return line;
    }

    /// <summary>A thin bar that empties as time runs out.</summary>
    protected static (Grid Bar, Action<double> Set) Bar()
    {
        var full = new Border { CornerRadius = new CornerRadius(2) };
        full.SetResourceReference(Border.BackgroundProperty, "Accent");
        var track = new Border { CornerRadius = new CornerRadius(2) };
        track.SetResourceReference(Border.BackgroundProperty, "SurfaceSunken");
        var used = new ColumnDefinition();
        var rest = new ColumnDefinition();
        var bar = new Grid { Height = 4, Margin = new Thickness(0, 12, 0, 0) };
        bar.ColumnDefinitions.Add(used);
        bar.ColumnDefinitions.Add(rest);
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        bar.Children.Add(full);
        return (bar, part =>
        {
            part = Math.Clamp(part, 0, 1);
            used.Width = new GridLength(part, GridUnitType.Star);
            rest.Width = new GridLength(1 - part, GridUnitType.Star);
        });
    }
}
