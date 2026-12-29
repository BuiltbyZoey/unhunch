using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Unhunch.Core;

namespace Unhunch.App;

/// <summary>The exercises, eye tips and posture cues: switch them on or off, or add your own.</summary>
internal sealed class ExercisesPage : UserControl, IPage
{
    private static readonly (ReminderKind Kind, string Name)[] Types =
        [(ReminderKind.Move, "Move break"), (ReminderKind.Eyes, "Eye break"), (ReminderKind.Posture, "Posture nudge")];

    private readonly Host _host;
    private readonly StackPanel _lists = new();
    private readonly TextBox _name, _text;
    private readonly TextBlock _message = Parts.Text("", "Caption");
    private readonly List<RadioButton> _types = [];
    private readonly Border _undo;
    private readonly TextBlock _undoText = Parts.Text("", "Strong");
    private Idea? _removed;

    public ExercisesPage(Host host)
    {
        _host = host;
        _name = Parts.Styled(new TextBox { Tag = "Name, for example: Hip circles", MaxLength = 40 }, "Input");
        _text = Parts.Styled(new TextBox { Tag = "What to do, in a sentence or two", MaxLength = 240, MinHeight = 62, Margin = new Thickness(0, 8, 0, 8) }, "Input");
        AutomationProperties.SetName(_name, "Name");
        AutomationProperties.SetName(_text, "What to do");
        var types = Parts.Line();
        types.Margin = new Thickness(0, 10, 0, 4);
        foreach (var (kind, label) in Types)
        {
            var choice = Parts.Styled(new RadioButton { Content = label, Tag = kind, IsChecked = kind == ReminderKind.Move }, "Chip");
            _types.Add(choice);
            types.Children.Add(choice);
        }
        _message.VerticalAlignment = VerticalAlignment.Center;
        _undoText.VerticalAlignment = VerticalAlignment.Center;
        _undo = Parts.Card(Parts.Split(_undoText, Parts.Button("Undo", "SecondaryButton", Undo)));
        _undo.Visibility = Visibility.Collapsed;

        var stack = new StackPanel();
        stack.Children.Add(Parts.Text("One of these is shown at each break, taking turns. Do what feels fine and stop if anything hurts.", "Body", new Thickness(0, 0, 0, 14)));
        stack.Children.Add(_undo);
        stack.Children.Add(_lists);
        stack.Children.Add(Parts.Text("Add your own", "TitleSmall", new Thickness(0, 8, 0, 10)));
        stack.Children.Add(Parts.Card(Parts.Text("Show it during", "Strong"), types, _name, _text,
            Parts.Line(Parts.Button("Add", "PrimaryButton", Add), _message)));
        stack.Children.Add(Parts.Card(Parts.Row("Swap the icons", "Put a .png or .svg here with the same name as the one it replaces, such as air-squat.png. The README lists the names.",
            Parts.Button("Open icons folder", "SecondaryButton", () => host.OpenFolder(Path.Combine(host.Folder, "Icons"))))));
        Content = stack;
        Build();
    }

    private void Build()
    {
        _lists.Children.Clear();
        foreach (var (kind, label) in Types)
        {
            _lists.Children.Add(Parts.Text(label + "s", "TitleSmall", new Thickness(0, 8, 0, 10)));
            var why = Parts.Text("", "Caption", new Thickness(0, 8, 0, 0));
            why.Visibility = Visibility.Collapsed;
            why.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
            var card = Parts.Card();
            var stack = (StackPanel)card.Child;
            foreach (var idea in _host.Ideas.All(kind))
            {
                CheckBox toggle = null!;
                toggle = Parts.Switch(idea.Title, _host.Ideas.IsOn(idea), on =>
                {
                    var allowed = _host.Ideas.SetOn(idea, on);
                    why.Visibility = Parts.If(!allowed);
                    if (allowed) { _host.SaveIdeas(); return; }
                    toggle.IsChecked = true;
                    why.Text = $"\"{idea.Title}\" is the last one on, so it stays. To stop these reminders, turn off {label} in Settings.";
                });
                var right = Parts.Line();
                if (_host.Ideas.Data.Own.Contains(idea)) right.Children.Add(Parts.Button("Remove", "LinkButton", () => Remove(idea)));
                right.Children.Add(toggle);
                var left = new DockPanel();
                left.Children.Add(new IconView(idea.Icon, 36) { Margin = new Thickness(0, 0, 14, 0) });
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
                words.Children.Add(Parts.Text(idea.Title, "Strong"));
                if (idea.Text.Length > 0) words.Children.Add(Parts.Text(idea.Text, "Caption"));
                left.Children.Add(words);
                stack.Children.Add(Parts.Split(left, right, stack.Children.Count == 0 ? 0 : 14));
            }
            stack.Children.Add(why);
            _lists.Children.Add(card);
        }
    }

    private void Add()
    {
        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            Say("Give it a name first.", "Danger");
            _name.Focus();
            return;
        }
        var kind = (ReminderKind)_types.First(t => t.IsChecked == true).Tag;
        var idea = _host.Ideas.Add(kind, _name.Text, _text.Text);
        _name.Clear();
        _text.Clear();
        Say($"Added \"{idea.Title}\" to {Types.First(t => t.Kind == kind).Name}s.", "Good");
        Build();
        _host.SaveIdeas();
    }

    private void Say(string words, string colour)
    {
        _message.Text = words;
        _message.SetResourceReference(TextBlock.ForegroundProperty, colour);
    }

    private void Remove(Idea idea)
    {
        // Never leave a kind of break with nothing to show.
        _host.Ideas.Data.Own.Remove(idea);
        if (_host.Ideas.CountOn(idea.Kind) == 0) _host.Ideas.SetOn(_host.Ideas.All(idea.Kind).First(), true);
        _removed = idea;
        _undoText.Text = $"Removed \"{idea.Title}\"";
        _undo.Visibility = Visibility.Visible;
        _undo.BringIntoView();
        Build();
        _host.SaveIdeas();
    }

    private void Undo()
    {
        if (_removed is not null) _host.Ideas.Data.Own.Add(_removed);
        _removed = null;
        _undo.Visibility = Visibility.Collapsed;
        Build();
        _host.SaveIdeas();
    }

    public void Update() { }
}
