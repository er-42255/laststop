# Last Stop: code snippets

A dinner planner that draws the evening as a transit map. The project was started on December 27, 2026.

## 1. A line that bends like a real map

`src/LastStop/Views/MapCanvas.cs`

```csharp
var next = legs[i + 1].Y;
if (Math.Abs(next - y) < 1) { path.LineTo(x, y); continue; }
// The diagonal of a transit map, as long as the leg has room for one.
var lean = Math.Min(Math.Abs(next - y), Math.Min((x - X(legs[i].Stop.Start)) * .6f, 40));
var r = Math.Min(10, lean * .4f);
var down = Math.Sign(next - y);
path.LineTo(x - lean - r * .5f, y);
```

## 2. The map in the page

`src/LastStop/MainPage.xaml`

```xml
<Grid x:Name="MapHands" Grid.Row="1" Background="Transparent">
  <v:MapCanvas x:Name="Map" AutomationProperties.AutomationId="Map" AutomationProperties.Name="The evening as a transit map: one line for each dish, moving between counter, hob, oven and rest until dinner. Left and right arrows look at another minute." />
</Grid>
```

## 3. Cold food costs more than cold carrots

`src/LastStop.Core/Timetable.cs`

```csharp
// Raw ingredients stand well enough; cooked food does not.
var cooked = m.Dishes[d].Steps.Take(i + 1).Any(s => s.Place is Place.Oven or Place.Hob);
cost += cooked ? wait * (last ? 1.0 : .8) + Math.Max(0, wait - keeps) * 12 : wait * .05;
```

## 4. Falling behind without a new plan

`src/LastStop.Core/Timetable.cs`

```csharp
/// Running late: keeps the plan and moves only what has to move.
public static Timetable Nudge(Timetable plan, IReadOnlyList<Stop> begun, int now)
```

## 5. The project file

`src/LastStop/LastStop.csproj`, with `"Uno.Sdk": "7.0.22"` in `global.json`

```xml
<Project Sdk="Uno.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net10.0-browserwasm;net10.0-desktop</TargetFrameworks>
    <UnoSingleProject>true</UnoSingleProject>
```

AI tools at this step: Claude Code with Claude Opus 5.6, and the Uno Platform docs MCP.
