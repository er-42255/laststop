using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LastStop.Core;

/// <summary>Where a step happens. On the map each place is a zone.</summary>
public enum Place { Oven, Hob, Counter, Rest }

/// <summary>One thing to do to one dish. Heat is in Celsius and only means something in the oven.</summary>
public sealed record Step(string Name, int Minutes, Place Place, bool Hands, int Heat = 0);

/// <summary>A dish is its steps in order. Keeps is how many minutes it can stand between steps, or before serving, and still be good.</summary>
public sealed record Dish(string Name, ImmutableArray<Step> Steps, int Keeps = 10)
{
    public bool Equals(Dish? o) => o is not null && Name == o.Name && Keeps == o.Keeps && Steps.SequenceEqual(o.Steps);
    public override int GetHashCode() => HashCode.Combine(Name, Keeps, Steps.Length);
    public int Minutes => Steps.Sum(s => s.Minutes);
}

/// <summary>Everything the timetable has to respect. Dinner is in minutes after midnight.</summary>
public sealed record Menu(ImmutableArray<Dish> Dishes, int Dinner, int Cooks = 1, int Burners = 4, int Shelves = 2)
{
    public bool Equals(Menu? o) => o is not null && Dinner == o.Dinner && Cooks == o.Cooks && Burners == o.Burners && Shelves == o.Shelves && Dishes.SequenceEqual(o.Dishes);
    public override int GetHashCode() => HashCode.Combine(Dinner, Cooks, Burners, Shelves, Dishes.Length);
}

/// <summary>Reads steps the way people write them down: "Roast, 50 min, oven 200".</summary>
public static partial class Recipe
{
    [GeneratedRegex(@"\b(?:oven|bake)\b[^\d,]*(\d{2,3})\s*°?\s*([CF])?|^\s*(\d{3})\s*°?\s*([CF])\s*$", RegexOptions.IgnoreCase)] private static partial Regex Oven();
    [GeneratedRegex(@"^\s*(?:(\d+(?:\.\d+)?)\s*(?:h|hr|hrs|hour|hours)\b)?\s*(?:(\d+)\s*(?:m|min|mins|minute|minutes)?)?\s*$", RegexOptions.IgnoreCase)] private static partial Regex Time();
    [GeneratedRegex(@"^\s*(?:on the\s+)?(?:hob|stove|burner|pan)\s*$", RegexOptions.IgnoreCase)] private static partial Regex Hob();
    [GeneratedRegex(@"^\s*(?:hands|stay|stay with it|stir|stirring)\s*$", RegexOptions.IgnoreCase)] private static partial Regex Stay();
    [GeneratedRegex(@"\b(rest|cool|chill|prove|proof|rise|soak|marinate|stand|set|thaw)\b", RegexOptions.IgnoreCase)] private static partial Regex Idle();
    [GeneratedRegex(@"\b(boil|simmer|fry|saute|sauté|steam|sear|warm through|melt)\b", RegexOptions.IgnoreCase)] private static partial Regex Pan();

    /// <summary>One step per line. Returns the step, or says what is missing.</summary>
    public static (Step? Step, string? Problem) Line(string line)
    {
        var parts = line.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (parts.Count == 0) return (null, null);
        int minutes = 0, heat = 0;
        bool hob = false, stay = false;
        var name = new List<string>();
        foreach (var p in parts)
        {
            var t = Time().Match(p);
            var o = Oven().Match(p);
            if (t.Success && (t.Groups[1].Success || t.Groups[2].Success))
                minutes += (int)Math.Round((t.Groups[1].Success ? double.Parse(t.Groups[1].Value, CultureInfo.InvariantCulture) * 60 : 0) + (t.Groups[2].Success ? int.Parse(t.Groups[2].Value, CultureInfo.InvariantCulture) : 0));
            else if (o.Success)
            {
                heat = int.Parse(o.Groups[1].Success ? o.Groups[1].Value : o.Groups[3].Value, CultureInfo.InvariantCulture);
                var unit = o.Groups[2].Value + o.Groups[4].Value;
                if (unit.Equals("F", StringComparison.OrdinalIgnoreCase) || (unit.Length == 0 && heat > 260)) heat = (int)Math.Round((heat - 32) / 1.8 / 5) * 5;
                if (name.Count == 0) name.Add(p.StartsWith("oven", StringComparison.OrdinalIgnoreCase) ? "Bake" : p[..p.IndexOfAny("0123456789".ToCharArray())].Trim());
            }
            else if (Hob().IsMatch(p) && name.Count > 0) hob = true;
            else if (Stay().IsMatch(p) && name.Count > 0) stay = true;
            else name.Add(p);
        }

        var words = string.Join(", ", name);
        if (words.Length == 0) return (null, $"What happens in “{line.Trim()}”?");
        if (minutes is < 1 or > 1440) return (null, $"How many minutes does “{words}” take?");
        if (heat > 0) return (new(words, minutes, Place.Oven, stay, heat), null);
        if (hob || Pan().IsMatch(words)) return (new(words, minutes, Place.Hob, stay), null);
        return Idle().IsMatch(words) ? (new(words, minutes, Place.Rest, stay), null) : (new(words, minutes, Place.Counter, true), null);
    }

    public static (ImmutableArray<Step> Steps, string? Problem) Lines(string text)
    {
        var steps = ImmutableArray.CreateBuilder<Step>();
        foreach (var l in text.Replace('\r', '\n').Split('\n'))
        {
            var (s, problem) = Line(l);
            if (problem is not null) return ([], problem);
            if (s is not null) steps.Add(s);
        }

        return steps.Count == 0 ? ([], "Write at least one step.") : (steps.ToImmutable(), null);
    }

    public static string Write(Step s) => s.Place switch
    {
        Place.Oven => $"{s.Name}, {s.Minutes} min, oven {s.Heat}{(s.Hands ? ", stay" : "")}",
        Place.Hob => $"{s.Name}, {s.Minutes} min{(Pan().IsMatch(s.Name) ? "" : ", hob")}{(s.Hands ? ", stay" : "")}",
        _ => $"{s.Name}, {s.Minutes} min{(s.Place == Place.Rest && s.Hands ? ", stay" : "")}",
    };

    public static string Write(Dish d) => string.Join("\n", d.Steps.Select(Write));
}

public static class Cookbook
{
    private static Dish D(string name, int keeps, string steps)
    {
        var (s, problem) = Recipe.Lines(steps);
        return problem is null ? new(name, s, keeps) : throw new InvalidOperationException(name + ": " + problem);
    }

    public static readonly Dish[] Dishes =
    [
        D("Roast chicken", 20, "Season, 10 min\nRoast, 75 min, oven 190\nRest, 15 min\nCarve, 5 min"),
        D("Roast potatoes", 5, "Peel and cut, 15 min\nBoil, 10 min\nRoast, 50 min, oven 200"),
        D("Green beans", 5, "Trim, 8 min\nBoil, 6 min\nToss in butter, 3 min"),
        D("Gravy", 12, "Chop onion, 5 min\nFry slowly, 15 min\nSimmer, 10 min, stir"),
        D("Apple crumble", 45, "Peel apples, 15 min\nRub in butter, 10 min\nBake, 40 min, oven 190\nCool, 15 min"),
        D("Turkey", 30, "Season, 15 min\nRoast, 180 min, oven 165\nRest, 40 min\nCarve, 15 min"),
        D("Stuffing", 10, "Chop, 12 min\nFry, 10 min, stir\nBake, 35 min, oven 180"),
        D("Mashed potatoes", 12, "Peel, 15 min\nBoil, 20 min\nMash, 6 min"),
        D("Cranberry sauce", 600, "Simmer, 12 min, stir\nChill, 60 min"),
        D("Pumpkin pie", 240, "Mix filling, 15 min\nBake, 55 min, oven 180\nCool, 90 min"),
        D("Baked salmon", 4, "Season, 5 min\nBake, 14 min, oven 200"),
        D("Rice", 10, "Rinse, 3 min\nSimmer, 12 min\nStand, 10 min"),
        D("Tomato salad", 40, "Slice and dress, 10 min"),
        D("Chocolate pots", 240, "Melt, 6 min, stir\nPour, 4 min\nChill, 90 min"),
        D("Flatbreads", 6, "Knead, 10 min\nProve, 45 min\nRoll, 8 min\nFry, 12 min, stay"),
        D("Chickpea curry", 30, "Chop, 12 min\nFry spices, 8 min, stir\nSimmer, 30 min"),
    ];

    private static ImmutableArray<Dish> Pick(params string[] names) => [.. names.Select(n => Dishes.First(d => d.Name == n))];

    public static readonly (string Name, Menu Menu)[] Menus =
    [
        ("Sunday roast", new(Pick("Roast chicken", "Roast potatoes", "Green beans", "Gravy", "Apple crumble"), 18 * 60 + 30)),
        ("Salmon for two", new(Pick("Baked salmon", "Rice", "Tomato salad", "Chocolate pots"), 19 * 60 + 30)),
        ("Thanksgiving", new(Pick("Turkey", "Stuffing", "Mashed potatoes", "Gravy", "Green beans", "Cranberry sauce", "Pumpkin pie"), 16 * 60)),
        ("Curry night", new(Pick("Chickpea curry", "Rice", "Flatbreads", "Tomato salad"), 19 * 60)),
    ];
}
