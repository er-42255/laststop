using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace LastStop.Core;

/// <summary>A menu as one short piece of text, for links and for remembering it.</summary>
public static class Ticket
{
    public static string Write(Menu m)
    {
        var b = new StringBuilder($"LS1\n{m.Dinner} {m.Cooks} {m.Burners} {m.Shelves}\n");
        foreach (var d in m.Dishes) b.Append(d.Keeps).Append('|').Append(d.Name.Replace('|', ' ').Replace('\n', ' ')).Append('|').Append(string.Join(";", d.Steps.Select(s => Recipe.Write(s).Replace(';', ',')))).Append('\n');
        return "LS1." + Convert.ToBase64String(Encoding.UTF8.GetBytes(b.ToString())).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static Menu? Read(string? text)
    {
        if (text is null) return null;
        var at = text.IndexOf("LS1.", StringComparison.Ordinal);
        if (at < 0) return null;
        try
        {
            var body = new string(text[(at + 4)..].TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray()).Replace('-', '+').Replace('_', '/');
            var lines = Encoding.UTF8.GetString(Convert.FromBase64String(body.PadRight((body.Length + 3) / 4 * 4, '='))).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var n = lines[1].Split(' ').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            var dishes = ImmutableArray.CreateBuilder<Dish>();
            foreach (var l in lines.Skip(2).Take(12))
            {
                var p = l.Split('|');
                var (steps, problem) = Recipe.Lines(p[2].Replace(';', '\n'));
                if (problem is not null) return null;
                dishes.Add(new(p[1], steps, Math.Clamp(int.Parse(p[0], CultureInfo.InvariantCulture), 0, 1440)));
            }

            return new(dishes.ToImmutable(), Math.Clamp(n[0], 0, 1439), Math.Clamp(n[1], 1, 4), Math.Clamp(n[2], 1, 6), Math.Clamp(n[3], 1, 4));
        }
        catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException or ArgumentException) { return null; }
    }
}
