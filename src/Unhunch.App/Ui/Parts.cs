using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Unhunch.App;

/// <summary>Small helpers that build the pieces used on every page, so they all look and act the same.</summary>
internal static class Parts
{
    public static TextBlock Text(string text, string style = "Body", Thickness margin = default) =>
        Styled(new TextBlock { Text = text, Margin = margin }, style);

    public static T Styled<T>(T element, string style) where T : FrameworkElement
    {
        element.Style = (Style)Application.Current.FindResource(style);
        return element;
    }

    public static Button Button(string text, string style, Action click, string? tip = null)
    {
        var b = Styled(new Button { Content = text, ToolTip = tip, Margin = new Thickness(0, 0, 8, 0) }, style);
        b.Click += (_, _) => click();
        return b;
    }

    public static CheckBox Switch(string name, bool on, Action<bool> changed)
    {
        var s = Styled(new CheckBox { IsChecked = on }, "Switch");
        AutomationProperties.SetName(s, name);
        s.Click += (_, _) => changed(s.IsChecked == true);
        return s;
    }

    public static ToggleButton Chip(string text, bool on, Action<bool> changed)
    {
        var c = Styled(new ToggleButton { Content = text, IsChecked = on }, "Chip");
        c.Click += (_, _) => changed(c.IsChecked == true);
        return c;
    }

    public static Border Card(params UIElement[] content)
    {
        var stack = new StackPanel();
        foreach (var c in content) stack.Children.Add(c);
        return Styled(new Border { Child = stack }, "Card");
    }

    /// <summary>A label and explanation on the left, a control on the right.</summary>
    public static Grid Row(string title, string? detail, UIElement control, double top = 0)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        words.Children.Add(Text(title, "Strong"));
        if (detail is not null) words.Children.Add(Text(detail, "Caption"));
        return Split(words, control, top);
    }

    public static Grid Split(UIElement left, UIElement right, double top = 0)
    {
        var grid = new Grid { Margin = new Thickness(0, top, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        // The last button in a row carries a gap meant for a neighbour. Drop it so right edges line up.
        var last = right is StackPanel { Children: [.., Button b] } ? b : right as Button;
        if (last is not null) last.Margin = default;
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    public static StackPanel Line(params UIElement[] items)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in items) line.Children.Add(i);
        return line;
    }

    public static Visibility If(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>
/// A value with - and + buttons. There is nothing to type, so there is nothing to get wrong. At either end
/// the button greys out and its tooltip says why.
/// </summary>
internal sealed class Stepper : StackPanel
{
    private readonly int _min, _max, _step;
    private readonly Func<int, string> _show;
    private readonly bool _wrap;
    private readonly TextBlock _text;
    private readonly Button _less, _more;
    private int _value;

    public Stepper(string name, int value, int min, int max, int step, Func<int, string> show, Action<int> changed, bool wrap = false)
    {
        (_min, _max, _step, _show, _wrap, _value) = (min, max, step, show, wrap, value);
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        _text = Parts.Text("", "Strong");
        _text.MinWidth = 74;
        _text.TextAlignment = TextAlignment.Center;
        _text.VerticalAlignment = VerticalAlignment.Center;
        _less = Make("–", $"{name}: less", () => Go(-1, changed));
        _more = Make("+", $"{name}: more", () => Go(1, changed));
        Children.Add(_less);
        Children.Add(_text);
        Children.Add(_more);
        Draw();
    }

    public void Set(int value) { _value = value; Draw(); }

    private void Go(int way, Action<int> changed)
    {
        // Snap to the step first, so a hand-edited 22 becomes 20 or 25, not 27.
        var next = way > 0 ? (_value / _step + 1) * _step : ((_value + _step - 1) / _step - 1) * _step;
        if (_wrap) next = (next + _max) % _max;
        _value = _wrap ? next : Math.Clamp(next, _min, _max);
        Draw();
        changed(_value);
    }

    private void Draw()
    {
        _text.Text = _show(_value);
        _less.IsEnabled = _wrap || _value > _min;
        _more.IsEnabled = _wrap || _value < _max;
        _less.ToolTip = _less.IsEnabled ? "Less" : $"{_show(_min)} is the lowest";
        _more.ToolTip = _more.IsEnabled ? "More" : $"{_show(_max)} is the highest";
    }

    private static Button Make(string sign, string name, Action click)
    {
        var b = Parts.Button(sign, "SecondaryButton", click);
        b.Width = b.Height = 32;
        b.Padding = default;
        b.Margin = default;
        AutomationProperties.SetName(b, name);
        return b;
    }
}
