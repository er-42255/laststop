# Last Stop

The roast was ready at six. The potatoes were ready at twenty to seven. Everybody ate at different temperatures.

Last Stop turns a dinner into a transit map. Each dish is a line. The stations are chop, boil, roast, rest. The last stop is the table, and all the lines get there together.

## An evening with it

**First, say when you're eating.** Half past six, for the Sunday roast that opens with the app. It answers with the only number you need for now: start at 16:10, by turning the oven on.

**Then look for the crowded part.** At a quarter to six the map shows two dishes in the oven, one resting, and nobody holding a knife. That's when you sit down for five minutes.

**Then change something.** Take away an oven shelf, add a dish, choose another menu, or write your own steps the way you'd say them: "Roast, 50 min, oven 200". The lines move and the start time moves with them.

**Then cook.** One step on the screen at a time, with a chime for the next one. The phone stays awake.

**And when you fall behind,** press "5 min late". It keeps the plan, pushes what is left, and tells you the new time for dinner.

## What went wrong on the way

The first version told you to start at 16:15 and never mentioned that the oven needs fifteen minutes to heat. Now "Oven on" is the first station.

The second let the chicken sit in the oven's way and start resting late. Now food rests the moment it comes out.

The third was the worst. Five minutes late, it worked out a clever new plan for the entire evening, with everything in a new order. Nobody wants that with wet hands. Now it leaves the order alone.

Each of these is a test in the project. There are 16, and one of them throws random menus at the kitchen and checks that no pan, shelf or pair of hands is ever used twice.

It plans times, not food safety. Check that meat is cooked through with a thermometer.

## How Uno Platform is used

Uno.Sdk 7.0.22, .NET 10, a single project for WebAssembly and desktop. The map is an `SKCanvasElement` drawn with Skia inside a XAML page, and you can drag along it, or use the arrow keys. The lists, editors and tabs are XAML with `x:Bind`, and an `AdaptiveTrigger` changes the layout for a phone. The browser version uses `JSImport` for the chime and for keeping the screen awake. The planner is a plain .NET library. The Uno Platform docs MCP was used to look things up.

## Every AI tool used

- Claude Code with Claude Opus 5.6: code, tests, drawing, and the writing, including this page, from a brief
- Uno Platform docs MCP: documentation search
- Kokoro, an open speech model run on a local computer: the voice in the video

The app itself doesn't use AI. The planning is ordinary code, and it runs on your device.

## Credits

Overpass typeface, SIL Open Font License. Music in the video: "Evening" by Kevin MacLeod (incompetech.com), CC BY 4.0.
