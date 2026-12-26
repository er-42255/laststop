namespace LastStop.Drawing;

/// <summary>Typefaces for the drawn map. They ship with the app because a browser has none to lend.</summary>
public static class Fonts
{
    public static readonly SKTypeface Text = Open("Overpass-Regular.ttf");
    public static readonly SKTypeface Bold = Open("Overpass-Bold.ttf");
    public static readonly SKTypeface Black = Open("Overpass-Black.ttf");

    private static SKTypeface Open(string file)
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream(file);
        return s is null ? SKTypeface.Default : SKTypeface.FromStream(s);
    }
}

public static class Lines
{
    private static readonly uint[] Colours = [0xFFE1251B, 0xFF0B4DA2, 0xFF00843D, 0xFFF2A900, 0xFFC6168D, 0xFF00A3B4, 0xFF8A4B1F, 0xFF6E3FA3, 0xFF7A8790, 0xFFEE7623, 0xFF4B8B2B, 0xFF243B53];
    public static readonly SKColor Sign = new(0x14, 0x16, 0x18), Grey = new(0x5B, 0x65, 0x6E), Rule = new(0xDD, 0xE2, 0xE6), Band = new(0xF1, 0xF4, 0xF6);

    public static SKColor Of(int dish) => new(Colours[dish % Colours.Length]);
    private static readonly SolidColorBrush[] Brushes = [.. Colours.Select(c => new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(c >> 16), (byte)(c >> 8), (byte)c)))];
    public static SolidColorBrush Brush(int dish) => Brushes[dish % Brushes.Length];
}
