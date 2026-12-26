using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;
using Windows.System;

namespace LastStop.Views;

/// <summary>
/// The evening as a transit map. Across is time, the zones are the places in a kitchen, and each dish is a line
/// that changes zone when the food moves. Tap a line to follow it; drag to look at any minute.
/// </summary>
public sealed partial class MapCanvas : SKCanvasElement
{
    private sealed record Leg(Stop Stop, int Until, float Y);

    private EveningViewModel? _vm;
    private Timetable? _laid;
    private Size _for;
    private List<Leg[]> _legs = [];
    private readonly float[] _zoneTop = new float[5];
    private float _left, _right, _top, _bottom, _gap;
    private int _first, _last;
    private Point _down;
    private bool _held, _dragging;
    private Panel? _hands;

    public MapCanvas()
    {
        IsTabStop = true;
        SizeChanged += (_, _) => Invalidate();
        KeyDown += (_, e) =>
        {
            if (_vm is null || e.Key is not (VirtualKey.Left or VirtualKey.Right)) return;
            _vm.Look(_vm.Now + (e.Key == VirtualKey.Left ? -1 : 1), true);
            _vm.LetGo();
            e.Handled = true;
        };
    }

    public void Attach(EveningViewModel vm)
    {
        _vm = vm;
        vm.Drawn += Invalidate;
    }

    public void ListenOn(Panel hands)
    {
        _hands = hands;
        hands.ManipulationMode = ManipulationModes.None;
        hands.PointerPressed += (_, e) => { _held = true; _dragging = false; _down = e.GetCurrentPoint(this).Position; hands.CapturePointer(e.Pointer); Focus(FocusState.Pointer); e.Handled = true; };
        hands.PointerMoved += (_, e) =>
        {
            if (!_held || _vm is null) return;
            var p = e.GetCurrentPoint(this).Position;
            if (!_dragging && Math.Abs(p.X - _down.X) < 5) return;
            _dragging = true;
            _vm.Look(_first + (p.X - _left) / (_right - _left) * (_last - _first), true);
        };
        hands.PointerReleased += (_, e) => Up(true);
        hands.PointerCanceled += (_, _) => Up(false);
        hands.PointerCaptureLost += (_, _) => Up(false);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private void Up(bool tap)
    {
        if (!_held || _vm is null) return;
        _held = false;
        if (_dragging) { _vm.LetGo(); return; }
        if (!tap) return;
        // Which line is under the finger?
        var best = (D: 20.0, Dish: -1);
        for (var d = 0; d < _legs.Count; d++)
            foreach (var l in _legs[d])
            {
                double x = Math.Clamp(_down.X, X(l.Stop.Start), X(l.Until)), away = Math.Sqrt(Math.Pow(x - _down.X, 2) + Math.Pow(l.Y - _down.Y, 2));
                if (away < best.D) best = (away, d);
            }

        _vm.Pick(best.Dish == _vm.Picked ? -1 : best.Dish);
    }

    private float X(double minute) => _left + (float)((minute - _first) / Math.Max(1, _last - _first)) * (_right - _left);

    private static readonly string[] Zones = ["Counter", "Hob", "Oven", "Rest"];
    private static int Zone(Place p) => p switch { Place.Counter => 0, Place.Hob => 1, Place.Oven => 2, _ => 3 };

    /// <summary>Gives every leg a track of its own in its zone, so no two lines run on top of each other.</summary>
    private void Lay(Timetable t, Size area)
    {
        (_laid, _for) = (t, area);
        var small = area.Width < 600;
        (_left, _right, _top, _bottom) = (small ? 12 : 26, (float)area.Width - (small ? 34 : 64), small ? 10 : 14, (float)area.Height - 28);
        (_first, _last) = (t.First, t.Dinner);
        var ends = new List<int>[4];
        for (var z = 0; z < 4; z++) ends[z] = [];
        var tracks = new Dictionary<Stop, int>();
        var until = new Dictionary<Stop, int>();
        foreach (var s in t.Stops)
        {
            var next = t.Stops.Where(o => o.Dish == s.Dish && o.Index == s.Index + 1).Select(o => (int?)o.Start).FirstOrDefault();
            until[s] = Math.Max(s.End, next ?? t.Dinner);
        }

        var pad = Math.Max(1, (int)((_last - _first) * .02));
        foreach (var s in t.Stops.OrderBy(s => s.Start).ThenBy(s => s.Dish))
        {
            var z = ends[Zone(s.Step.Place)];
            var i = z.FindIndex(e => e + pad <= s.Start);
            if (i < 0) { i = z.Count; z.Add(0); }
            z[i] = until[s];
            tracks[s] = i;
        }

        // Each zone is as deep as the tracks it needs, plus air for its name.
        float need = ends.Sum(z => Math.Max(1, z.Count) + .75f);
        _gap = Math.Min(54, (_bottom - _top) / need);
        var y = _top + ((_bottom - _top) - _gap * need) / 2;
        for (var z = 0; z < 4; z++) { _zoneTop[z] = y; y += _gap * (Math.Max(1, ends[z].Count) + .75f); }
        _zoneTop[4] = y;
        _legs = [.. Enumerable.Range(0, t.Menu.Dishes.Length).Select(d => t.Stops.Where(s => s.Dish == d).OrderBy(s => s.Index).Select(s => new Leg(s, until[s], _zoneTop[Zone(s.Step.Place)] + _gap * (tracks[s] + 1.05f))).ToArray())];
    }

    protected override void RenderOverride(SKCanvas c, Size area)
    {
        if (_vm is not { } vm) return;
        if (_laid != vm.Plan || _for != area) Lay(vm.Plan, area);
        using var p = new SKPaint { IsAntialias = true };
        using var words = new SKFont(Fonts.Text, area.Width < 600 ? 11 : 13.5f) { Subpixel = true };
        using var bold = new SKFont(Fonts.Bold, area.Width < 600 ? 11 : 13.5f) { Subpixel = true };
        using var zone = new SKFont(Fonts.Black, area.Width < 600 ? 13 : 17) { Subpixel = true };
        for (var z = 0; z < 4; z++)
        {
            p.Color = z % 2 == 0 ? Lines.Band : SKColors.White;
            c.DrawRect(0, _zoneTop[z], (float)area.Width, _zoneTop[z + 1] - _zoneTop[z], p);
        }

        // Time runs along the bottom.
        int span = _last - _first, every = new[] { 15, 30, 60, 120 }.First(e => (_right - _left) / Math.Max(1, span) * e > (area.Width < 600 ? 42 : 58) || e == 120);
        p.StrokeWidth = 1;
        for (var t = (int)Math.Ceiling(_first / (double)every) * every; t <= _last; t += every)
        {
            p.Color = Lines.Rule;
            c.DrawLine(X(t), _zoneTop[0], X(t), _zoneTop[4], p);
            if ((X(_last) - X(t) < 34 && t != _last) || (vm.ShowsNow && Math.Abs(X(t) - X(vm.Now)) < 44)) continue;
            var time = EveningViewModel.Clock(t);
            p.Color = Lines.Grey;
            if (t != _last) c.DrawText(time, X(t) - words.MeasureText(time) / 2, _zoneTop[4] + 19, words, p);
        }

        if (vm.Plan.Stops.Count == 0) return;
        var thick = Math.Clamp(_gap * .23f, 4, 10);
        var order = Enumerable.Range(0, _legs.Count).OrderBy(d => d == vm.Picked).ToArray();
        foreach (var d in order) Track(c, d, thick, vm.Picked >= 0 && vm.Picked != d ? 50 : 255);

        // Everyone gets off here.
        p.Style = SKPaintStyle.Fill;
        float dx = X(_last), y1 = _legs.Where(l => l.Length > 0).Min(l => l[^1].Y), y2 = _legs.Where(l => l.Length > 0).Max(l => l[^1].Y);
        p.Color = Lines.Sign;
        c.DrawRoundRect(new(dx - thick * 1.15f, y1 - thick * 1.6f, dx + thick * 1.15f, y2 + thick * 1.6f), thick * 1.15f, thick * 1.15f, p);
        p.Color = SKColors.White;
        c.DrawRoundRect(new(dx - thick * .55f, y1 - thick, dx + thick * .55f, y2 + thick), thick * .55f, thick * .55f, p);
        p.Color = Lines.Sign;
        var end = EveningViewModel.Clock(_last);
        c.DrawText(end, Math.Min(dx - bold.MeasureText(end) / 2, (float)area.Width - bold.MeasureText(end) - 4), _zoneTop[4] + 19, bold, p);

        Stations(c, order, thick, vm, words, bold, zone);
        if (vm.ShowsNow) Trains(c, vm, thick, bold, area);
    }

    private void Track(SKCanvas c, int dish, float thick, int alpha)
    {
        var legs = _legs[dish];
        if (legs.Length == 0) return;
        using var path = new SKPath();
        path.MoveTo(X(legs[0].Stop.Start), legs[0].Y);
        for (var i = 0; i < legs.Length; i++)
        {
            float x = X(legs[i].Until), y = legs[i].Y;
            if (i == legs.Length - 1) { path.LineTo(x, y); break; }
            var next = legs[i + 1].Y;
            if (Math.Abs(next - y) < 1) { path.LineTo(x, y); continue; }
            // The diagonal of a transit map, as long as the leg has room for one.
            var lean = Math.Min(Math.Abs(next - y), Math.Min((x - X(legs[i].Stop.Start)) * .6f, 40));
            var r = Math.Min(10, lean * .4f);
            var down = Math.Sign(next - y);
            path.LineTo(x - lean - r * .5f, y);
            path.QuadTo(x - lean, y, x - lean + r * lean / (lean + Math.Abs(next - y)), y + down * r * Math.Abs(next - y) / (lean + Math.Abs(next - y)));
            path.LineTo(x - r * lean / (lean + Math.Abs(next - y)), next - down * r * Math.Abs(next - y) / (lean + Math.Abs(next - y)));
            path.QuadTo(x, next, x + r * .5f, next);
        }

        using var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
        p.StrokeWidth = thick + 4;
        p.Color = SKColors.White.WithAlpha((byte)alpha);
        c.DrawPath(path, p);
        p.StrokeWidth = thick;
        p.Color = Lines.Of(dish).WithAlpha((byte)alpha);
        c.DrawPath(path, p);
        // Waiting is drawn hollow.
        p.StrokeWidth = thick * .36f;
        p.StrokeCap = SKStrokeCap.Butt;
        p.Color = SKColors.White;
        foreach (var l in legs)
            if (l.Until - l.Stop.End > 1) c.DrawLine(X(l.Stop.End), l.Y, l == legs[^1] ? X(l.Until) : Math.Max(X(l.Stop.End), X(l.Until) - 44), l.Y, p);
    }

    private void Stations(SKCanvas c, int[] order, float thick, EveningViewModel vm, SKFont words, SKFont bold, SKFont zone)
    {
        using var p = new SKPaint { IsAntialias = true };
        var taken = new List<SKRect>();
        for (var z = 0; z < 4; z++)
        {
            p.Color = Lines.Sign;
            c.DrawText(Zones[z], 8, _zoneTop[z] + zone.Size * 1.05f, zone, p);
            taken.Add(new(4, _zoneTop[z], 12 + zone.MeasureText(Zones[z]), _zoneTop[z] + zone.Size * 1.2f));
        }

        // Oven heats, where they change.
        foreach (var (time, heat, on) in Planner.Oven(vm.Plan))
        {
            var t = $"{heat}°";
            var x = Math.Max(12 + zone.MeasureText("Oven") + 12, X(on ? time + Planner.Preheat : time + Planner.Warm));
            p.Color = new SKColor(0xB8, 0x33, 0x12);
            c.DrawText(t, x, _zoneTop[2] + zone.Size * 1.05f, bold, p);
            taken.Add(new(x, _zoneTop[2], x + bold.MeasureText(t), _zoneTop[2] + zone.Size * 1.2f));
        }

        foreach (var d in order.Reverse())
        {
            var faded = vm.Picked >= 0 && vm.Picked != d;
            foreach (var l in _legs[d])
            {
                p.Color = SKColors.White;
                c.DrawCircle(X(l.Stop.Start), l.Y, thick * .72f, p);
                p.Style = SKPaintStyle.Stroke;
                p.StrokeWidth = Math.Max(2, thick * .3f);
                p.Color = faded ? Lines.Rule : Lines.Sign;
                c.DrawCircle(X(l.Stop.Start), l.Y, thick * .72f, p);
                p.Style = SKPaintStyle.Fill;
            }
        }

        // Longest legs get their names first; a name that would cover another is left to the timetable.
        foreach (var (l, d) in order.Reverse().SelectMany(d => _legs[d].Select(l => (l, d))).OrderByDescending(x => x.d == vm.Picked).ThenByDescending(x => x.l.Until - x.l.Stop.Start))
        {
            if (vm.Picked >= 0 && vm.Picked != d) continue;
            var font = d == vm.Picked ? bold : words;
            foreach (var t in new[] { l.Stop.Step.Name + (l.Stop.Index == 0 && _right - _left > 560 ? ", " + vm.Menu.Dishes[d].Name.ToLowerInvariant() : ""), l.Stop.Step.Name })
            {
                var x = X(l.Stop.Start) + thick * .2f;
                var box = SKRect.Create(x, l.Y - thick * .95f - font.Size, font.MeasureText(t), font.Size * 1.1f);
                if (box.Right > X(_last) - thick * 1.4f || taken.Any(b => b.IntersectsWith(box))) continue;
                box.Inflate(3, 0);
                taken.Add(box);
                // A rim in the colour of the zone keeps a name readable where another line passes behind it.
                (p.Style, p.StrokeWidth, p.StrokeJoin, p.Color) = (SKPaintStyle.Stroke, 4, SKStrokeJoin.Round, Zone(l.Stop.Step.Place) % 2 == 0 ? Lines.Band : SKColors.White);
                c.DrawText(t, x, l.Y - thick * 1.15f, font, p);
                (p.Style, p.Color) = (SKPaintStyle.Fill, Lines.Sign);
                c.DrawText(t, x, l.Y - thick * 1.15f, font, p);
                break;
            }
        }
    }

    private void Trains(SKCanvas c, EveningViewModel vm, float thick, SKFont font, Size area)
    {
        using var p = new SKPaint { IsAntialias = true, Color = new SKColor(0xE1, 0x25, 0x1B), StrokeWidth = 2 };
        var x = X(Math.Clamp(vm.Now, _first, _last));
        c.DrawLine(x, _zoneTop[0], x, _zoneTop[4] + 4, p);
        var time = EveningViewModel.Clock(vm.Now);
        var w = font.MeasureText(time);
        var at = Math.Clamp(x - w / 2, 6, (float)area.Width - w - 8);
        c.DrawRoundRect(new(at - 6, _zoneTop[4] + 4, at + w + 6, _zoneTop[4] + 25), 4, 4, p);
        p.Color = SKColors.White;
        c.DrawText(time, at, _zoneTop[4] + 19, font, p);
        for (var d = 0; d < _legs.Count; d++)
        {
            var leg = _legs[d].LastOrDefault(l => l.Stop.Start <= vm.Now);
            if (leg is null) continue;
            float y = leg.Y, half = thick * 1.9f, tall = thick * .95f;
            p.Color = Lines.Sign;
            c.DrawRoundRect(new(x - half, y - tall, x + half, y + tall), tall * .6f, tall * .6f, p);
            p.Color = vm.Now < leg.Stop.End ? Lines.Of(d) : SKColors.White;
            c.DrawRoundRect(new(x - half + 2, y - tall + 2, x + half - 2, y + tall - 2), tall * .4f, tall * .4f, p);
            p.Color = vm.Now < leg.Stop.End ? SKColors.White : Lines.Of(d);
            foreach (var k in new[] { -1, 0, 1 }) c.DrawRect(SKRect.Create(x + k * half * .52f - half * .16f, y - tall * .42f, half * .32f, tall * .62f), p);
        }
    }
}
