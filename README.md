# Last Stop

Dinner as a transit map. Each dish is a line, each step is a station, and every line reaches the table at the same minute.

Started on December 27, 2026 as a new project for UNO TANK, with [Uno Platform](https://platform.uno).

## Try it

1. Set the time you want to eat.
2. Read the time you have to start.
3. Drag along the map to see who is in the oven, on the hob and on the counter at any minute.
4. Press Cook and follow one step at a time. If you fall behind, press "5 min late".

You can write a dish in plain lines, such as `Roast, 50 min, oven 200`.

Last Stop plans times, not food safety. Check that meat is cooked through with a thermometer.

## Run it from source

You need the .NET 10 SDK. For the browser build, add the `wasm-tools` workload.

```
dotnet test tests/LastStop.Core.Tests
cd src/LastStop
dotnet run -f net10.0-desktop
dotnet publish -f net10.0-browserwasm -c Release -o publish -p:WasmShellWebAppBasePath=./
```

The published site is in `publish/wwwroot` and can be put on any static host.

## Where things are

- `src/LastStop.Core/Timetable.cs`: the planner. It works backwards from dinner, tries swaps to keep cooked food from waiting, and moves a running plan when you're late.
- `src/LastStop.Core/Menu.cs`: dishes, steps, and the reader for steps typed by hand.
- `src/LastStop/Views/MapCanvas.cs`: the map, drawn with Skia.
- `src/LastStop/MainPage.xaml`: everything around it.

The tests check the menus, random menus, resting, being late, reading typed steps and links.

## Made with

Claude Code (Claude Opus 5.6) and the Uno Platform docs MCP. The app has no AI, no account and no server.

MIT licence, see `LICENSE`. The Overpass typeface is under the SIL Open Font License, see `licenses`.
