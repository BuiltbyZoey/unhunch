namespace Unhunch.Core;

/// <summary>One exercise, eye tip or posture cue.</summary>
public sealed class Idea
{
    public string Id { get; set; } = "";
    public ReminderKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>File name in the Icons folder, without the ending.</summary>
    public string Icon { get; set; } = "own";
}

/// <summary>The user's own ideas and which built-in ones they switched off. Saved as ideas.json.</summary>
public sealed class IdeasData
{
    public List<Idea> Own { get; set; } = [];
    public List<string> Off { get; set; } = [];
}

/// <summary>The rotating set. To change a built-in text, edit the list below.</summary>
public sealed class IdeaLibrary(IdeasData data)
{
    public static readonly IReadOnlyList<Idea> BuiltIn =
    [
        Make("air-squat", ReminderKind.Move, "Air squats", "15 slow squats. Feet shoulder-width, sit back as if into a chair, then stand tall. Rest, and repeat if you like."),
        Make("calf-raise", ReminderKind.Move, "Calf raises", "20 raises. Hold the desk lightly, rise onto your toes, pause, and lower slowly."),
        Make("desk-push-up", ReminderKind.Move, "Desk push-ups", "10 push-ups with your hands on the edge of a sturdy desk. Keep your body in one straight line."),
        Make("reverse-lunge", ReminderKind.Move, "Reverse lunges", "8 on each side. Step back, bend both knees, then push up through the front foot."),
        Make("march", ReminderKind.Move, "March on the spot", "One minute of marching with high knees and swinging arms. Then walk to get some water."),
        Make("wall-sit", ReminderKind.Move, "Wall sit", "Back flat on a wall, slide down as far as is comfortable, and hold for 30 seconds. Do it twice."),
        Make("chest-opener", ReminderKind.Move, "Chest opener", "Clasp your hands behind you, draw your shoulders back and lift your chest. Hold for 20 seconds, three times."),
        Make("side-reach", ReminderKind.Move, "Side reaches", "Stand, reach one arm overhead and lean gently to the other side. 5 slow reaches each way."),
        Make("walk", ReminderKind.Move, "Take a short walk", "Leave the desk and walk until the time is up. Stairs count double."),

        Make("look-far", ReminderKind.Eyes, "Look far away", "Pick something about 20 feet (6 metres) away and let your eyes rest on it."),
        Make("blink", ReminderKind.Eyes, "Blink slowly", "Look away from the screen and do 10 slow, full blinks."),
        Make("eyes-closed", ReminderKind.Eyes, "Rest your eyes", "Close your eyes, unclench your jaw and breathe out slowly."),

        Make("sit-tall", ReminderKind.Posture, "Sit tall", "Imagine a string lifting the top of your head."),
        Make("shoulders", ReminderKind.Posture, "Drop your shoulders", "Roll them up, back and down, then let them go heavy."),
        Make("chin", ReminderKind.Posture, "Bring your chin back", "Slide your head back until your ears sit over your shoulders."),
        Make("feet", ReminderKind.Posture, "Feet flat", "Uncross your legs and put both feet on the floor."),
        Make("lower-back", ReminderKind.Posture, "Support your back", "Slide your hips to the back of the chair and lean on the backrest."),
    ];

    private readonly Dictionary<ReminderKind, string> _lastShown = [];

    public IdeasData Data { get; } = data;

    public IEnumerable<Idea> All(ReminderKind kind) => BuiltIn.Concat(Data.Own).Where(i => i.Kind == kind);

    public bool IsOn(Idea idea) => !Data.Off.Contains(idea.Id);

    public int CountOn(ReminderKind kind) => All(kind).Count(IsOn);

    /// <summary>The next idea in turn. Each one comes round before any repeats.</summary>
    public Idea Next(ReminderKind kind)
    {
        var on = All(kind).Where(IsOn).ToList();
        if (on.Count == 0) on = All(kind).ToList();
        var last = _lastShown.TryGetValue(kind, out var id) ? on.FindIndex(i => i.Id == id) : -1;
        var pick = on[(last + 1) % on.Count];
        _lastShown[kind] = pick.Id;
        return pick;
    }

    /// <summary>Returns false if it is the last one on, which has to stay so breaks aren't empty.</summary>
    public bool SetOn(Idea idea, bool on)
    {
        if (on) { Data.Off.Remove(idea.Id); return true; }
        if (CountOn(idea.Kind) <= 1) return false;
        if (IsOn(idea)) Data.Off.Add(idea.Id);
        return true;
    }

    public Idea Add(ReminderKind kind, string title, string text)
    {
        var idea = new Idea { Id = "own-" + Guid.NewGuid().ToString("N")[..8], Kind = kind, Title = title.Trim(), Text = text.Trim() };
        Data.Own.Add(idea);
        return idea;
    }

    private static Idea Make(string id, ReminderKind kind, string title, string text) =>
        new() { Id = id, Kind = kind, Title = title, Text = text, Icon = id };
}
