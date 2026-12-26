using System.Collections.Immutable;
using LastStop.Core;
using Xunit;
using Xunit.Abstractions;

public class PlannerTests(ITestOutputHelper log)
{
    private static string T(int m) => $"{(m + 1440) % 1440 / 60:00}:{(m + 1440) % 60:00}";

    [Fact]
    public void The_menus_can_be_cooked()
    {
        foreach (var (name, m) in Cookbook.Menus)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var t = Planner.Plan(m);
            log.WriteLine($"{name}: start {T(t.First)}, dinner {T(t.Dinner)}, cost {t.Cost:0.0}, {clock.ElapsedMilliseconds} ms, waits {string.Join(" ", m.Dishes.Select((d, i) => d.Name + " " + t.Wait(i)))}");
            foreach (var s in t.Stops.OrderBy(s => s.Start)) log.WriteLine($"   {T(s.Start)}-{T(s.End)} {m.Dishes[s.Dish].Name}: {s.Step.Name} [{s.Step.Place}{(s.Step.Heat > 0 ? " " + s.Step.Heat : "")}{(s.Step.Hands ? " hands" : "")}]");
            foreach (var o in Planner.Oven(t)) log.WriteLine($"   oven {T(o.Time)} -> {o.Heat}");
            log.WriteLine($"   help: {Planner.Help(t)}");
            Assert.Empty(Planner.Faults(t));
            Assert.Equal(m.Dinner, t.Dinner);
            for (var d = 0; d < m.Dishes.Length; d++) Assert.True(t.Wait(d) <= Math.Max(m.Dishes[d].Keeps, 1), $"{m.Dishes[d].Name} stands {t.Wait(d)}");
        }
    }

    [Fact]
    public void Random_menus_never_break_the_kitchen()
    {
        var rnd = new Random(3);
        for (var n = 0; n < 150; n++)
        {
            var dishes = Enumerable.Range(0, rnd.Next(1, 8)).Select(i => new Dish("D" + i, [.. Enumerable.Range(0, rnd.Next(1, 5)).Select(k =>
            {
                var place = (Place)rnd.Next(4);
                return new Step("s" + k, rnd.Next(1, 70), place, place == Place.Counter || rnd.Next(4) == 0, place == Place.Oven ? 150 + 10 * rnd.Next(8) : 0);
            })], rnd.Next(40))).ToImmutableArray();
            var m = new Menu(dishes, 1140, rnd.Next(1, 3), rnd.Next(1, 5), rnd.Next(1, 3));
            var t = Planner.Plan(m, 60);
            Assert.Empty(Planner.Faults(t));
        }
    }

    [Fact]
    public void Food_rests_as_soon_as_it_leaves_the_heat_and_the_oven_is_warm_in_time()
    {
        foreach (var (name, m) in Cookbook.Menus)
        {
            var t = Planner.Plan(m);
            foreach (var s in t.Stops.Where(s => s.Step.Place == Place.Rest && s.Index > 0)) Assert.Equal(t.At(s.Dish, s.Index - 1).End, s.Start);
            if (Planner.Oven(t) is not [var on, ..]) continue;
            Assert.True(t.First <= on.Time, name);
            // Begin with a cold oven and no time to spare: nothing goes in before it is hot.
            var rushed = Planner.Plan(m, 100, [], m.Dinner - 60);
            Assert.All(rushed.Stops.Where(s => s.Step.Place == Place.Oven), s => Assert.True(s.Start >= m.Dinner - 60 + Planner.Preheat));
            Assert.Empty(Planner.Faults(rushed));
        }
    }

    /// <summary>On small menus a much longer search should find nothing better.</summary>
    [Fact]
    public void A_longer_search_finds_nothing_better_on_small_menus()
    {
        var rnd = new Random(8);
        int same = 0, all = 0;
        for (var n = 0; n < 10; n++)
        {
            var dishes = Cookbook.Dishes.OrderBy(_ => rnd.Next()).Where(d => d.Steps.Length <= 3).Take(3).ToImmutableArray();
            var m = new Menu(dishes, 1140);
            var t = Planner.Plan(m);
            var many = Planner.Plan(m, 3000);
            all++;
            if (t.Cost <= many.Cost + .5) same++;
        }
        log.WriteLine($"{same} of {all} no worse than a search seven times as long");
        Assert.True(same >= all * .9);
    }

    [Fact]
    public void Running_late_moves_dinner_no_more_than_it_must()
    {
        foreach (var (name, m) in Cookbook.Menus)
        {
            var plan = Planner.Plan(m);
            foreach (var late in new[] { 0, 10, 25 })
            {
                // Halfway through, everything under way or done is fixed and the cook has lost some time.
                var now = (plan.First + plan.Dinner) / 2;
                var started = plan.Stops.Where(s => s.Start < now).ToArray();
                var again = Planner.Plan(m, 200, started, now + late, Planner.Oven(plan).Any(o => o.Time < now));
                log.WriteLine($"{name}: {late} late at {T(now)} -> dinner {T(again.Dinner)} (planned {T(m.Dinner)})");
                Assert.Empty(Planner.Faults(again));
                Assert.All(again.Stops.Except(started), s => Assert.True(s.Start >= now + late));
                Assert.InRange(again.Dinner - m.Dinner, 0, late + 12);
                if (late == 0) Assert.Equal(m.Dinner, again.Dinner);
            }
        }
    }

    /// <summary>Whatever is in hand takes five minutes longer, at any moment of any menu: dinner slips by five minutes at most.</summary>
    [Fact]
    public void Five_minutes_late_costs_dinner_five_minutes_at_most()
    {
        foreach (var (name, m) in Cookbook.Menus)
        {
            var plan = Planner.Plan(m);
            var slips = new List<string>();
            foreach (var on in plan.Stops.Where(s => s.Step.Hands).OrderBy(s => s.Start))
            {
                var now = on.Start + 1;
                var begun = plan.Stops.Where(s => s.Start <= now).Select(s => s == on ? s with { End = s.End + 5 } : s).ToList();
                var again = Planner.Nudge(plan, begun, now);
                Assert.Empty(Planner.Faults(again));
                slips.Add($"{T(now)} {on.Step.Name} +{again.Dinner - m.Dinner}");
                Assert.InRange(again.Dinner - m.Dinner, 0, 5);
                // Nobody who is running late wants to be told to hurry.
                foreach (var s in plan.Stops.Where(s => s.Step.Hands && s.Start > now)) Assert.True(again.At(s.Dish, s.Index).Start >= s.Start);
            }

            log.WriteLine($"{name}: slips " + string.Join(", ", slips));
        }
    }

    [Theory]
    [InlineData("Roast, 50 min, oven 200", "Roast", 50, Place.Oven, false, 200)]
    [InlineData("Bake, 40 min, oven 375F", "Bake", 40, Place.Oven, false, 190)]
    [InlineData("Roast, 1 h 15 min, oven 400", "Roast", 75, Place.Oven, false, 205)]
    [InlineData("Peel and cut, 15", "Peel and cut", 15, Place.Counter, true, 0)]
    [InlineData("Boil, 10 min", "Boil", 10, Place.Hob, false, 0)]
    [InlineData("Brown the butter, 5 min, hob, stay", "Brown the butter", 5, Place.Hob, true, 0)]
    [InlineData("Rest, 15 min", "Rest", 15, Place.Rest, false, 0)]
    [InlineData("Whip the cream, 0.5 h", "Whip the cream", 30, Place.Counter, true, 0)]
    public void Reads_a_step(string line, string name, int minutes, Place place, bool hands, int heat)
    {
        var (s, problem) = Recipe.Line(line);
        Assert.Null(problem);
        Assert.Equal(new Step(name, minutes, place, hands, heat), s);
        Assert.Equal(s, Recipe.Line(Recipe.Write(s!)).Step);
    }

    [Fact]
    public void Says_what_is_missing()
    {
        Assert.Contains("How many minutes", Recipe.Lines("Peel\nBoil, 10").Problem);
        Assert.Contains("What happens", Recipe.Lines("20 min").Problem);
        Assert.Contains("at least one", Recipe.Lines("  \n").Problem);
    }

    [Fact]
    public void Tickets_come_back_whole()
    {
        foreach (var (_, m) in Cookbook.Menus) Assert.Equal(m, Ticket.Read("https://x.test/?menu=" + Ticket.Write(m)));
        var odd = new Menu([new("Crème brûlée & jam", [new("Torch it", 3, Place.Counter, true)], 5)], 1200, 2, 3, 1);
        Assert.Equal(odd, Ticket.Read(Ticket.Write(odd)));
        Assert.Null(Ticket.Read("LS1.%%"));
        Assert.Null(Ticket.Read("LS1.AAAA"));
    }
}
