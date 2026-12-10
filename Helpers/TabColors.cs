using System.Globalization;
using System.Windows.Media;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// The color a user can give a tab ("#RRGGBB"): reading and writing it, the brushes of the tab, and the text color that contrasts with it
/// (black or white, whichever gives the higher contrast ratio by the WCAG formula), so the title stays readable on any color.
/// </summary>
public static class TabColors
{
    /// <summary>The colors the color window offers (the user can also type any #RRGGBB).</summary>
    public static readonly string[] Palette =
    {
        "#C62828", "#EF6C00", "#F9A825", "#2E7D32",
        "#00897B", "#00ACC1", "#1565C0", "#3949AB",
        "#7B1FA2", "#D81B60", "#6D4C41", "#607D8B",
    };

    /// <summary>"#RRGGBB" (the # is optional, case ignored) as a color; null for anything else.</summary>
    public static Color? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().TrimStart('#');
        if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)) return null;
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Brush Brush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static double Channel(byte v)
    {
        double s = v / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    /// <summary>Relative luminance (0 black .. 1 white), WCAG 2.</summary>
    public static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);

    public static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Black or white, whichever reads better on <paramref name="background"/>.</summary>
    public static Color TextFor(Color background) =>
        Contrast(background, Colors.White) >= Contrast(background, Colors.Black) ? Colors.White : Colors.Black;

    /// <summary>The color under the mouse: a little away from the text color, so the contrast only gets better (lighter behind black text, darker behind white).</summary>
    public static Color Hover(Color c)
    {
        var target = TextFor(c) == Colors.White ? Colors.Black : Colors.White;
        const double amount = 0.18;
        byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * amount);
        return Color.FromRgb(Mix(c.R, target.R), Mix(c.G, target.G), Mix(c.B, target.B));
    }
}
