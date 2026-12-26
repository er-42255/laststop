using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LastStop.ViewModels;

public enum Mode { Planning, Rehearsing, Cooking }

/// <summary>One line of the timetable.</summary>
public sealed record Row(string Time, string What, string Dish, string Long, SolidColorBrush Ink, double Fade, FontWeight Weight, int Index);

/// <summary>One dish in the list.</summary>
public sealed record Course(string Name, string About, SolidColorBrush Ink, int Index);

/// <summary>Tonight: what is being cooked, when each part of it happens, and what time it is.</summary>
public sealed partial class EveningViewModel : ObservableObject
{
    private Menu _menu;
    private Timetable _plan;
    private Mode _mode;
    private double _now;
    private int _dish = -1;
    private string _name = "", _steps = "", _problem = "", _news = "", _shared = "", _help = "";
    private double _quiet = 1;       // seconds since the last change, before asking what would help
    private bool _asked, _scrubbing, _paused;
    private int _begun = -1;

    public EveningViewModel(params string?[] from)
    {
        _menu = from.Select(Ticket.Read).FirstOrDefault(m => m is not null && m.Dishes.Length > 0) ?? Cookbook.Menus[0].Menu;
        _plan = Planner.Plan(_menu);
        _now = _plan.First;
        Fill();
    }

    public event Action? Drawn;
    public event Action? Kept;

    public Menu Menu => _menu;
    public Timetable Plan => _plan;
    public string Code => Ticket.Write(_menu);
    public Mode Mode => _mode;
    public double Now => _now;
    public bool ShowsNow => _mode != Mode.Planning || _scrubbing || _now > _plan.First;

    public static string Clock(double minutes)
    {
        var m = ((int)Math.Floor(minutes) % 1440 + 1440) % 1440;
        return $"{m / 60}:{m % 60:00}";
    }

    private static string Long(double m) => m < 60 ? $"{m:0} min" : (int)Math.Round(m) is var r && r % 60 == 0 ? $"{r / 60} h" : $"{r / 60} h {r % 60} min";

    // The sign at the top

    public string Sign
    {
        get
        {
            if (_plan.Stops.Count == 0) return "Pick something to cook";
            if (_mode == Mode.Planning) return $"Start at {Clock(_plan.First)}, eat at {Clock(_plan.Dinner)}";
            if (_now < _plan.First) return $"First step in {Long(_plan.First - _now)}";
            if (_now >= _plan.Dinner) return "Dinner is ready";
            return Doing is { } s ? s.Step.Name : Heating is { } o ? o.On ? $"Turn the oven on, {o.Heat}°" : $"Turn the oven to {o.Heat}°" : "Nothing to do right now";
        }
    }

    public string UnderSign
    {
        get
        {
            if (_plan.Stops.Count == 0) return "";
            if (_mode == Mode.Planning)
            {
                var wait = Enumerable.Range(0, _menu.Dishes.Length).Select(d => (D: d, W: _plan.Wait(d))).MaxBy(x => x.W);
                return wait.W < 2 ? "Everything is ready at the same moment." : $"Everything is ready together. {_menu.Dishes[wait.D].Name} waits longest, {Long(wait.W)}.";
            }

            if (_now >= _plan.Dinner) return "Sit down.";
            var next = _plan.Stops.Where(s => s.Start > _now).OrderBy(s => s.Start).FirstOrDefault();
            var after = next is null ? "" : $"Next, at {Clock(next.Start)}: {Small(next.Step.Name)} ({_menu.Dishes[next.Dish].Name}).";
            return Doing is { } on ? $"{_menu.Dishes[on.Dish].Name}, {Long(Math.Ceiling(on.End - _now))} left. {after}" : after;
        }
    }

    private static string Small(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
    private Stop? Doing => _plan.Stops.Where(s => s.Step.Hands && s.Start <= _now && _now < s.End).OrderByDescending(s => s.Start).FirstOrDefault();
    private (int Time, int Heat, bool On)? Heating => Planner.Oven(_plan).Where(o => o.Time <= _now && _now < o.Time + 4).Cast<(int, int, bool)?>().LastOrDefault();
    private int Begun => _plan.Stops.Count(s => s.Start <= _now) + Planner.Oven(_plan).Count(o => o.Time <= _now);
    public SolidColorBrush SignInk => _mode != Mode.Planning && Doing is { } s ? Lines.Brush(s.Dish) : White;
    private static readonly SolidColorBrush White = new(Microsoft.UI.Colors.White);

    public string News => _news;
    public string TimeNow => Clock(_now);
    public bool Planning => _mode == Mode.Planning;
    public bool Running => _mode != Mode.Planning;

    // Running the evening

    [RelayCommand]
    private void Rehearse()
    {
        if (_mode != Mode.Rehearsing || _now >= _plan.Dinner) { Run(Mode.Rehearsing); return; }
        _paused = !_paused;
        Everything();
    }

    public string RehearseWord => _mode != Mode.Rehearsing ? "Rehearse" : _now >= _plan.Dinner ? "Again" : _paused ? "Go on" : "Pause";
    public bool NotCooking => _mode != Mode.Cooking;

    [RelayCommand]
    private void Cook()
    {
        Run(Mode.Cooking);
        Link.Awake(true);
        Link.Chime();
    }

    private void Run(Mode mode)
    {
        if (_plan.Stops.Count == 0) return;
        (_mode, _paused) = (mode, false);
        _news = "";
        _now = mode == Mode.Cooking ? WallClock() : _plan.First - 1;
        _begun = Begun;
        Everything();
    }

    [RelayCommand]
    private void Stop()
    {
        if (_mode == Mode.Cooking) Link.Awake(false);
        _mode = Mode.Planning;
        _news = "";
        _plan = Planner.Plan(_menu);
        _now = _plan.First;
        Everything();
    }

    /// <summary>The time on the wall, on the same day as dinner.</summary>
    private double WallClock()
    {
        var t = DateTime.Now.TimeOfDay.TotalMinutes;
        while (t < _plan.Dinner - 1200) t += 1440;
        while (t > _plan.Dinner + 240) t -= 1440;
        return t;
    }

    /// <summary>Whatever is in hand takes five minutes longer. Of the rest, only what has to move moves.</summary>
    [RelayCommand]
    private void Late()
    {
        if (_mode == Mode.Planning || _now >= _plan.Dinner) return;
        var was = _plan.Dinner;
        var now = (int)Math.Ceiling(_now);
        var begun = _plan.Stops.Where(s => s.Start <= _now).ToList();
        if (Doing is { } on) begun[begun.IndexOf(on)] = on with { End = on.End + 5 };
        else now += 5;
        _plan = Planner.Nudge(_plan, begun, now);
        _news = _plan.Dinner == was ? $"Five minutes late. Dinner is still at {Clock(was)}." : $"Dinner moves to {Clock(_plan.Dinner)}.";
        Everything();
    }

    public void Tick(double seconds)
    {
        if (!_asked && _mode == Mode.Planning && (_quiet += seconds) > .6)
        {
            _asked = true;
            _help = Planner.Help(_plan) is { } h ? $"With {h.What} you could start {Long(h.Later)} later." : "";
            OnPropertyChanged(nameof(Help));
            OnPropertyChanged(nameof(HasHelp));
        }

        if (_mode == Mode.Planning || _scrubbing || _paused) return;
        var before = Clock(_now);
        if (_mode == Mode.Rehearsing) _now = Math.Min(_plan.Dinner, _now + seconds * 4); // four minutes a second
        else _now = WallClock();
        var begun = Begun;
        if (begun > _begun && _mode == Mode.Cooking) Link.Chime();
        if (begun != _begun || before != Clock(_now)) { _begun = begun; Told(); }
        Drawn?.Invoke();
    }

    /// <summary>Drag across the map to look at any minute.</summary>
    public void Look(double minute, bool holding)
    {
        if (_mode == Mode.Cooking) return;
        (_scrubbing, _paused) = (holding, true);
        _now = Math.Clamp(minute, _plan.First, _plan.Dinner);
        if (_mode == Mode.Planning && holding) _mode = Mode.Rehearsing;
        Everything();
    }

    public void LetGo() { _scrubbing = false; }

    private void Told()
    {
        foreach (var n in new[] { nameof(Sign), nameof(UnderSign), nameof(SignInk), nameof(TimeNow), nameof(RehearseWord) }) OnPropertyChanged(n);
        Fill();
    }

    // The timetable

    public IReadOnlyList<Row> Rows { get; private set; } = [];
    public IReadOnlyList<Course> Courses { get; private set; } = [];

    private void Fill()
    {
        var oven = Planner.Oven(_plan).Select(o => (T: o.Time, R: new Row(Clock(o.Time), o.On ? $"Oven on, {o.Heat}°" : $"Oven to {o.Heat}°", "", "", Dark, Fade(o.Time, o.Time + 1), Weight(false), -1)));
        Rows = [.. _plan.Stops.Select(s => (T: s.Start, R: new Row(Clock(s.Start), s.Step.Name, _menu.Dishes[s.Dish].Name, Long(s.End - s.Start), Lines.Brush(s.Dish), Fade(s.Start, s.End), Weight(On(s)), s.Dish))).Concat(oven).OrderBy(x => x.T).Select(x => x.R)];
        Courses = [.. _menu.Dishes.Select((d, i) => new Course(d.Name, $"{d.Steps.Length} step{(d.Steps.Length == 1 ? "" : "s")}, {Long(d.Minutes)}", Lines.Brush(i), i))];
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(Courses));
        bool On(Stop s) => _mode != Mode.Planning && s.Start <= _now && _now < s.End;
        double Fade(int a, int b) => _mode != Mode.Planning && b <= _now ? .35 : 1;
        FontWeight Weight(bool on) => on ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal;
    }

    private static readonly SolidColorBrush Dark = new(Windows.UI.Color.FromArgb(255, 0x14, 0x16, 0x18));

    // Changing the menu

    private void Change(Menu menu)
    {
        if (_mode == Mode.Cooking) Link.Awake(false);
        _menu = menu;
        _mode = Mode.Planning;
        _plan = Planner.Plan(menu);
        _now = _plan.First;
        (_news, _shared, _help, _asked, _quiet) = ("", "", "", false, 0);
        Kept?.Invoke();
        Everything();
    }

    public void Serve(string name) { _dish = -1; Change(Cookbook.Menus.First(m => m.Name == name).Menu); }

    public bool Open(string text)
    {
        if (Ticket.Read(text) is not { } m) return false;
        _dish = -1;
        Change(m);
        return true;
    }

    public string Help => _help;
    public bool HasHelp => _help.Length > 0;

    public TimeSpan Dinner
    {
        get => TimeSpan.FromMinutes(_menu.Dinner);
        set { if ((int)value.TotalMinutes != _menu.Dinner) Change(_menu with { Dinner = (int)value.TotalMinutes }); }
    }

    public string DinnerWord => Clock(_menu.Dinner);
    public double DinnerSlide { get => _menu.Dinner; set { if ((int)value != _menu.Dinner) Change(_menu with { Dinner = (int)value }); } }
    public double Cooks { get => _menu.Cooks; set { if ((int)value != _menu.Cooks && value >= 1) Change(_menu with { Cooks = (int)value }); } }
    public double Burners { get => _menu.Burners; set { if ((int)value != _menu.Burners && value >= 1) Change(_menu with { Burners = (int)value }); } }
    public double Shelves { get => _menu.Shelves; set { if ((int)value != _menu.Shelves && value >= 1) Change(_menu with { Shelves = (int)value }); } }

    // The dish in hand

    public int Picked => _dish;
    public bool HasDish => _dish >= 0;
    public bool HasNoDish => _dish < 0;
    public string DishName { get => _name; set { if (_name == value) return; _name = value; if (HasDish && value.Trim().Length > 0) Put(_menu.Dishes[_dish] with { Name = value.Trim() }); } }
    public string Steps
    {
        get => _steps;
        set
        {
            if (_steps == value) return;
            _steps = value;
            var (steps, problem) = Recipe.Lines(value);
            Problem = problem ?? "";
            if (problem is null && HasDish && !steps.SequenceEqual(_menu.Dishes[_dish].Steps)) Put(_menu.Dishes[_dish] with { Steps = steps });
        }
    }

    public string Problem { get => _problem; private set => SetProperty(ref _problem, value); }
    public double Keeps { get => HasDish ? _menu.Dishes[_dish].Keeps : 0; set { if (HasDish && (int)value != _menu.Dishes[_dish].Keeps) Put(_menu.Dishes[_dish] with { Keeps = (int)value }); } }
    public string KeepsWord => HasDish ? $"Can wait {Long(_menu.Dishes[_dish].Keeps)} once it is cooked" : "";

    private void Put(Dish d) => Change(_menu with { Dishes = _menu.Dishes.SetItem(_dish, d) });

    public void Pick(int dish)
    {
        _dish = dish < _menu.Dishes.Length ? dish : -1;
        _problem = "";
        (_name, _steps) = _dish >= 0 ? (_menu.Dishes[_dish].Name, Recipe.Write(_menu.Dishes[_dish])) : ("", "");
        Everything();
    }

    [RelayCommand]
    private void Back() => Pick(-1);

    [RelayCommand]
    private void Remove()
    {
        var d = _dish;
        if (d < 0) return;
        _dish = -1;
        Change(_menu with { Dishes = _menu.Dishes.RemoveAt(d) });
    }

    public void Add(string name)
    {
        if (_menu.Dishes.Length >= 12) return;
        var known = Cookbook.Dishes.FirstOrDefault(d => d.Name == name);
        Change(_menu with { Dishes = _menu.Dishes.Add(known ?? new Dish("My dish", [new("Chop", 10, Place.Counter, true), new("Simmer", 20, Place.Hob, false)])) });
        if (known is null) Pick(_menu.Dishes.Length - 1);
    }

    public string Shared { get => _shared; set => SetProperty(ref _shared, value); }

    private void Everything()
    {
        Fill();
        OnPropertyChanged(string.Empty);
        Drawn?.Invoke();
    }
}
