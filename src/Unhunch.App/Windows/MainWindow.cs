using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>A page inside the main window.</summary>
internal interface IPage
{
    /// <summary>Called every second while the page is open.</summary>
    void Update();
    void Leave() { }
}

/// <summary>The main window: three tabs, a "Saved" note, and a banner for problems.</summary>
internal sealed class MainWindow : Window
{
    private readonly Host _host;
    private readonly Dictionary<string, RadioButton> _tabs = [];
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Focusable = false };
    private readonly TextBlock _saved = Parts.Text("✓ Saved", "Caption");
    private readonly DispatcherTimer _savedTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Border _banner;
    private readonly TextBlock _problem = Parts.Text("");
    private readonly Button _retry, _dismiss;
    private IPage? _page;

    public MainWindow(Host host)
    {
        _host = host;
        Title = "Unhunch";
        var place = host.Settings.Places.GetValueOrDefault("main");
        Width = place?.Width > 0 ? place.Width : 600;
        Height = place?.Height > 0 ? place.Height : 700;
        MinWidth = 520;
        MinHeight = 420;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Background");
        SetResourceReference(FontFamilyProperty, "Sans");

        var tabs = Parts.Line();
        foreach (var name in (string[])["Today", "Exercises", "Settings"])
        {
            var tab = Parts.Styled(new RadioButton { Content = name, GroupName = "tabs" }, "Chip");
            tab.Checked += (_, _) => ShowPage(name);
            _tabs[name] = tab;
            tabs.Children.Add(tab);
        }
        _saved.VerticalAlignment = VerticalAlignment.Center;
        _saved.Visibility = Visibility.Hidden;
        _saved.SetResourceReference(TextBlock.ForegroundProperty, "Good");
        _savedTimer.Tick += (_, _) => { _savedTimer.Stop(); _saved.Visibility = Visibility.Hidden; };

        _retry = Parts.Button("Try again", "DangerButton", host.RetryProblem);
        _dismiss = Parts.Button("Dismiss", "LinkButton", host.ClearProblem);
        var buttons = Parts.Line(_retry, _dismiss);
        buttons.Margin = new Thickness(0, 8, 0, 0);
        _banner = Parts.Card(_problem, buttons);
        _banner.SetResourceReference(Border.BackgroundProperty, "DangerTint");

        var top = new StackPanel { Margin = new Thickness(24, 16, 24, 6) };
        top.Children.Add(Parts.Split(tabs, _saved));
        top.Children.Add(_banner);
        var all = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        all.Children.Add(top);
        all.Children.Add(_scroll);
        Content = all;

        host.Changed += Update;
        host.Saved += FlashSaved;
        SourceInitialized += (_, _) => Theme.Frame(this);
        Loaded += (_, _) => Screens.Place(this, place, Spot.Centre);
        Closing += (_, _) =>
        {
            _page?.Leave();
            if (WindowState != WindowState.Normal || Screens.Read(this) is not { } now) return;
            (now.Width, now.Height) = ((int)ActualWidth, (int)ActualHeight);
            host.RememberPlace("main", now);
        };
        Closed += (_, _) => { host.Changed -= Update; host.Saved -= FlashSaved; };
        Update();
    }

    public void Go(string page) => _tabs[page].IsChecked = true;

    private void ShowPage(string name)
    {
        _page?.Leave();
        UserControl page = name switch
        {
            "Today" => new TodayPage(_host),
            "Exercises" => new ExercisesPage(_host),
            _ => new SettingsPage(_host),
        };
        page.Margin = new Thickness(24, 8, 14, 12);
        page.Focusable = false;
        _page = (IPage)page;
        _scroll.Content = page;
        _scroll.ScrollToTop();
        Update();
    }

    private void Update()
    {
        _banner.Visibility = Parts.If(_host.Problem is not null);
        _problem.Text = _host.Problem ?? "";
        _retry.Visibility = Parts.If(_host.ProblemButton is not null);
        _retry.Content = _host.ProblemButton;
        if (_host.Problem is not null) _saved.Visibility = Visibility.Hidden;
        _page?.Update();
    }

    private void FlashSaved()
    {
        _saved.Visibility = Visibility.Visible;
        _savedTimer.Stop();
        _savedTimer.Start();
    }
}
