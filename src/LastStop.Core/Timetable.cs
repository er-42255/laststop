namespace LastStop.Core;

/// <summary>A step with its time. Minutes count from midnight and may be negative for an early start.</summary>
public sealed record Stop(int Dish, int Index, Step Step, int Start, int End);

public sealed record Timetable(Menu Menu, int Dinner, IReadOnlyList<Stop> Stops, double Cost)
{
    /// <summary>The first thing anyone has to do, which may be turning the oven on.</summary>
    public int First => Stops.Count == 0 ? Dinner : Math.Min(Stops.Min(s => s.Start), Planner.Oven(this) is [var o, ..] ? o.Time : Dinner);
    public Stop At(int dish, int index) => Stops.First(s => s.Dish == dish && s.Index == index);

    /// <summary>How long a dish stands finished before dinner.</summary>
    public int Wait(int dish) => Dinner - Stops.Where(s => s.Dish == dish).Max(s => s.End);
}

/// <summary>
/// Builds the timetable backwards from dinner. Every dish wants its last step to end as everyone sits down;
/// a step moves earlier only when the oven, the hob or the cook is taken. The order in which dishes get
/// first pick is improved by trying swaps.
/// </summary>
public static class Planner
{
    public const int Warm = 10;      // minutes to bring the oven from one heat to another
    public const int Alike = 10;     // dishes this many degrees apart share an oven happily
    private const int Back = 1500;   // how far before dinner a plan may reach

    /// <summary>Fixed are steps already under way or done; nothing else may start before Now, and a cold oven has to warm up first.</summary>
    public static Timetable Plan(Menu menu, int tries = 400, IReadOnlyList<Stop>? fixedStops = null, int? now = null, bool warm = false)
    {
        fixedStops ??= [];
        var left = menu.Dishes.Select((d, i) => d.Steps.Length - fixedStops.Count(f => f.Dish == i)).ToArray();
        var order = new List<int>();
        // The longest dish picks first.
        foreach (var d in Enumerable.Range(0, menu.Dishes.Length).OrderByDescending(d => menu.Dishes[d].Minutes)) for (var i = 0; i < left[d]; i++) order.Add(d);
        var dinner = menu.Dinner;
        var best = Build(menu, dinner, order, fixedStops, now, warm);
        var rnd = new Random(12);
        for (var late = 0; best is null && late < 600; late++) best = Build(menu, ++dinner, order, fixedStops, now, warm);
        if (best is null) return new(menu, dinner, fixedStops, double.PositiveInfinity);
        if (order.Count < 2) return best;
        for (var n = 0; n < tries; n++)
        {
            var next = new List<int>(order);
            int a = rnd.Next(next.Count), b = rnd.Next(next.Count);
            if (rnd.Next(3) == 0) { var x = next[a]; next.RemoveAt(a); next.Insert(b, x); }
            else (next[a], next[b]) = (next[b], next[a]);
            // A late dinner is only worth keeping if nothing sooner works.
            var t = dinner > menu.Dinner ? Build(menu, dinner - 1, next, fixedStops, now, warm) : null;
            if (t is not null) { (dinner, best, order) = (dinner - 1, t, next); continue; }
            t = Build(menu, dinner, next, fixedStops, now, warm);
            if (t is null || t.Cost > best.Cost) continue;
            (best, order) = (t, next);
        }

        return best;
    }

    private static Timetable? Build(Menu m, int dinner, List<int> order, IReadOnlyList<Stop> fixedStops, int? now, bool warm)
    {
        var floor = now ?? dinner - Back;
        var from = Math.Min(floor, fixedStops.Count == 0 ? floor : fixedStops.Min(f => f.Start)) - Warm - 1;
        int size = dinner - from + 1;
        if (size < 1) return null;
        var heated = now is { } n && !warm && fixedStops.All(f => f.Step.Place != Place.Oven) ? n + Preheat : floor;
        var hands = new byte[size];
        var fire = new byte[size];
        var ovens = new List<Stop>();
        var stops = new List<Stop>(fixedStops);
        foreach (var f in fixedStops) Take(f);
        var next = m.Dishes.Select(d => d.Steps.Length - 1).ToArray();
        var due = new int[m.Dishes.Length];
        Array.Fill(due, dinner);
        double cost = 0;
        var first = dinner;
        foreach (var d in order)
        {
            var i = next[d]--;
            var step = m.Dishes[d].Steps[i];
            var end = due[d];
            while (true)
            {
                var clash = Clash(step, end - step.Minutes, end);
                if (clash is null) break;
                end = clash.Value;
                if (end - step.Minutes < (step.Place == Place.Oven ? heated : floor)) return null;
            }

            var start = end - step.Minutes;
            if (start < (step.Place == Place.Oven ? heated : floor)) return null;
            var wait = due[d] - end;
            var keeps = m.Dishes[d].Keeps;
            var last = i == m.Dishes[d].Steps.Length - 1;
            // Raw ingredients stand well enough; cooked food does not.
            var cooked = m.Dishes[d].Steps.Take(i + 1).Any(s => s.Place is Place.Oven or Place.Hob);
            cost += cooked ? wait * (last ? 1.0 : .8) + Math.Max(0, wait - keeps) * 12 : wait * .05;
            var stop = new Stop(d, i, step, start, end);
            Take(stop);
            stops.Add(stop);
            due[d] = start;
            first = Math.Min(first, start);
        }

        foreach (var f in fixedStops) if (f.Index == m.Dishes[f.Dish].Steps.Length - 1 && f.End > dinner) return null;
        // A dish under way has to be free before its next step begins.
        foreach (var f in fixedStops) if (f.End > due[f.Dish]) return null;
        // Resting begins the moment the food is off the heat, whatever comes after it.
        for (var k = fixedStops.Count; k < stops.Count; k++)
        {
            var s = stops[k];
            if (s.Step.Place != Place.Rest || s.Step.Hands || s.Index == 0) continue;
            var start = Math.Max(floor, stops.First(o => o.Dish == s.Dish && o.Index == s.Index - 1).End);
            stops[k] = s with { Start = start, End = start + s.Step.Minutes };
        }

        return new(m, dinner, stops, cost + (dinner - first) * .15);

        void Take(Stop s)
        {
            for (var t = Math.Max(0, s.Start - from); t < Math.Min(size, s.End - from); t++)
            {
                if (s.Step.Hands) hands[t]++;
                if (s.Step.Place == Place.Hob) fire[t]++;
            }

            if (s.Step.Place == Place.Oven) ovens.Add(s);
        }

        // Null when the step fits here; otherwise the latest end worth trying next.
        int? Clash(Step s, int start, int end)
        {
            if (start < floor || (s.Place == Place.Oven && start < heated)) return start;
            if (s.Hands || s.Place == Place.Hob)
                for (var t = end - 1; t >= start; t--)
                    if ((s.Hands && hands[t - from] >= m.Cooks) || (s.Place == Place.Hob && fire[t - from] >= m.Burners)) return t;
            if (s.Place != Place.Oven) return null;
            foreach (var o in ovens)
            {
                var gap = Math.Abs(o.Step.Heat - s.Heat) > Alike ? Warm : 0;
                if (gap > 0 && start < o.End + gap && end > o.Start - gap) return o.Start - gap;
            }

            for (var t = end - 1; t >= start; t--) if (ovens.Count(o => o.Start <= t && t < o.End) >= m.Shelves) return t;
            return null;
        }
    }

    /// <summary>
    /// Running late: keeps the plan and moves only what has to move. Begun are the steps under way or done, with their new ends.
    /// Slack in the plan soaks up the delay; dinner moves only when there is none left.
    /// </summary>
    public static Timetable Nudge(Timetable plan, IReadOnlyList<Stop> begun, int now)
    {
        var m = plan.Menu;
        var ahead = plan.Stops.Where(s => !begun.Any(b => b.Dish == s.Dish && b.Index == s.Index)).OrderBy(s => s.Start).ThenBy(s => s.Index).ToArray();
        for (var late = 0; ; late++)
        {
            var dinner = plan.Dinner + late;
            var stops = new List<Stop>(begun);
            foreach (var s in ahead)
            {
                var ready = stops.Where(o => o.Dish == s.Dish && o.Index < s.Index).Select(o => o.End).DefaultIfEmpty(now).Max();
                var rests = s.Step.Place == Place.Rest && !s.Step.Hands && s.Index > 0;
                var start = Math.Max(now, rests ? ready : Math.Max(ready, s.Start + late));
                while (start + s.Step.Minutes <= dinner && !Fits(s.Step, start)) start++;
                stops.Add(s with { Start = start, End = start + s.Step.Minutes });
            }

            if (late >= 600 || stops.All(s => s.End <= dinner)) return plan with { Dinner = dinner, Stops = stops };

            bool Fits(Step step, int start)
            {
                var end = start + step.Minutes;
                if (step.Place == Place.Oven && stops.Any(o => o.Step.Place == Place.Oven && Math.Abs(o.Step.Heat - step.Heat) > Alike && start < o.End + Warm && end > o.Start - Warm)) return false;
                for (var t = start; t < end; t++)
                {
                    var on = stops.Where(o => o.Start <= t && t < o.End).ToArray();
                    if (step.Hands && on.Count(o => o.Step.Hands) >= m.Cooks) return false;
                    if (step.Place == Place.Hob && on.Count(o => o.Step.Place == Place.Hob) >= m.Burners) return false;
                    if (step.Place == Place.Oven && on.Count(o => o.Step.Place == Place.Oven) >= m.Shelves) return false;
                }

                return true;
            }
        }
    }

    /// <summary>Checks a timetable against the kitchen from scratch. Empty means it can be cooked.</summary>
    public static List<string> Faults(Timetable t, int? now = null)
    {
        var bad = new List<string>();
        var m = t.Menu;
        for (var d = 0; d < m.Dishes.Length; d++)
        {
            var mine = t.Stops.Where(s => s.Dish == d).OrderBy(s => s.Index).ToArray();
            if (mine.Length != m.Dishes[d].Steps.Length) bad.Add($"{m.Dishes[d].Name} is missing steps");
            for (var i = 1; i < mine.Length; i++) if (mine[i].Start < mine[i - 1].End) bad.Add($"{m.Dishes[d].Name}: {mine[i].Step.Name} starts too soon");
            if (mine.Length > 0 && mine[^1].End > t.Dinner) bad.Add($"{m.Dishes[d].Name} misses dinner");
        }

        if (t.Stops.Count == 0) return bad;
        for (var at = t.Stops.Min(s => s.Start); at < t.Dinner; at++)
        {
            var on = t.Stops.Where(s => s.Start <= at && at < s.End).ToArray();
            if (on.Count(s => s.Step.Hands) > m.Cooks) bad.Add($"{at}: too few hands");
            if (on.Count(s => s.Step.Place == Place.Hob) > m.Burners) bad.Add($"{at}: too few burners");
            var oven = on.Where(s => s.Step.Place == Place.Oven).ToArray();
            if (oven.Length > m.Shelves) bad.Add($"{at}: oven full");
            var near = t.Stops.Where(s => s.Step.Place == Place.Oven && s.Start < at + Warm && at < s.End).ToArray();
            if (oven.Length > 0 && near.Any(a => oven.Any(b => Math.Abs(a.Step.Heat - b.Step.Heat) > Alike))) bad.Add($"{at}: oven at two heats");
        }

        return bad;
    }

    public const int Preheat = 15;

    /// <summary>The oven's own timetable: when to turn it on and when to change it.</summary>
    public static List<(int Time, int Heat, bool On)> Oven(Timetable t)
    {
        var list = new List<(int, int, bool)>();
        var heat = 0;
        foreach (var s in t.Stops.Where(s => s.Step.Place == Place.Oven).OrderBy(s => s.Start))
        {
            if (heat == 0) list.Add((s.Start - Preheat, s.Step.Heat, true));
            else if (Math.Abs(s.Step.Heat - heat) > Alike) list.Add((s.Start - Warm, s.Step.Heat, false));
            else continue;
            heat = s.Step.Heat;
        }

        return list;
    }

    /// <summary>What one more cook, shelf or burner would change.</summary>
    public static (string What, int Later, double Cost)? Help(Timetable t)
    {
        if (t.Stops.Count == 0) return null;
        var m = t.Menu;
        var ideas = new (string, Menu)[] { ("a second pair of hands", m with { Cooks = m.Cooks + 1 }), ("another oven shelf", m with { Shelves = m.Shelves + 1 }), ("another burner", m with { Burners = m.Burners + 1 }) };
        return ideas.Select(i => { var p = Plan(i.Item2, 200); return (i.Item1, p.First - t.First, p.Cost); })
            .Where(i => i.Item2 >= 10 && i.Item3 <= t.Cost + .5).OrderByDescending(i => i.Item2).Cast<(string, int, double)?>().FirstOrDefault();
    }
}
