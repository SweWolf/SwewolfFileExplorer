using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Applies the color scheme ("Light", "Dark" or "System"): the built-in Fluent theme of WPF for the controls,
/// and the few brushes of our own (<c>PaneBrush</c>, <c>LineBrush</c>, ...) that the windows use with DynamicResource.
/// </summary>
public static class ThemeService
{
    // The brushes the windows ask for; see MainWindow.xaml.
    private static readonly Dictionary<string, (string Light, string Dark, string Cyber)> Palette = new()
    {
        ["PaneBrush"]        = ("#F3F3F3", "#2B2B2B", "#0B0B0B"),   // tab strip, tree header, info panel
        ["LineBrush"]        = ("#DDDDDD", "#454545", "#555555"),   // thin separator lines
        ["TabIdleBrush"]     = ("#EAEAEA", "#333333", "#151515"),   // an inactive tab: a little off the strip's color, so each tab is a shape of its own
        ["TabHoverBrush"]    = ("#E0E0E0", "#3F3F3F", "#1F1F1F"),
        ["TabSelectedBrush"] = ("#FFFFFF", "#1F1F1F", "#14313B"),   // Cyber: a dark teal, as black was too close to the strip's own color
        ["SplitterBrush"]    = ("#EEEEEE", "#333333", "#1C1C1C"),
        ["CloseHoverBrush"]   = ("#C42B1C", "#C42B1C", "#C42B1C"),   // a close button under the mouse: red in every style, as in Windows
        ["ClosePressedBrush"] = ("#A52313", "#A52313", "#A52313"),
        ["MenuSeparatorBrush"] = ("#9A9A9A", "#808080", "#4F8FA3"),   // the lines between groups in menus: the theme's own were hard to see (user, 2026-11-22)
        ["NewVersionBrush"]  = ("#107C10", "#6CCB5F", "#4CE07A"),   // "Version x Available" in the menu bar: green, darker on light and lighter on dark so it stays readable
        ["OnAccentBrush"]    =("#FFFFFF", "#000000", "#000000"),   // text on a pressed-in toggle button (the accent is dark in Light, light in Dark)
    };

    // Cyber: the Dark theme with black backgrounds and light blue text (as the colors of the old TeraTool).
    private static readonly Color CyberText = Color.FromRgb(0xAD, 0xD8, 0xE6);

    private static string _style = "System";

    // What the Custom style put into the application resources (accent keys), to be removed when another style is chosen.
    private static readonly List<object> CustomKeys = new();

    // Entries of the theme's own dictionary that the Custom style replaced (dictionary, key, the theme's value), put back by the next Apply.
    private static readonly List<(ResourceDictionary Dictionary, string Key, object? Original)> Replaced = new();

    // The theme brushes that Cyber replaced, to be removed again when another style is chosen.
    private static readonly List<string> CyberKeys = new();

    /// <summary>True while the dark colors are in use (Dark, Cyber, or System with a dark Windows).</summary>
    public static bool IsDark { get; private set; }

    /// <summary>Starts following Windows when the style is "System".</summary>
    public static void Initialize()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _style == "System")
                Application.Current?.Dispatcher.BeginInvoke(() => Apply(_style));
        };
    }

    public static void Apply(string style)
    {
        if (AppearanceSafety.Active) style = "System";   // --safe-appearance: this run only, nothing is saved
        _style = style;
        bool cyber = style == "Cyber Cyan";
        bool custom = style == "Custom";
        var settings = AppSettingsStore.Current;
        IsDark = cyber || style == "Dark" || (style == "System" && WindowsUsesDarkTheme()) || (custom && settings.CustomBase == "Dark");

        var app = Application.Current;
        if (app == null) return;

        // Fluent for all: the classic theme has no dark colors, and switching back to it at runtime leaves wrong colors.
        app.ThemeMode = IsDark ? ThemeMode.Dark : ThemeMode.Light;

        foreach (var key in CyberKeys) app.Resources.Remove(key);
        CyberKeys.Clear();
        if (cyber) ApplyCyberColors(app);

        foreach (var key in CustomKeys) app.Resources.Remove(key);
        CustomKeys.Clear();
        for (int i = Replaced.Count - 1; i >= 0; i--) { var r = Replaced[i]; if (r.Original != null) r.Dictionary[r.Key] = r.Original; }
        Replaced.Clear();
        Color? chosen = custom ? TabColors.Parse(settings.CustomColor) : null;
        if (chosen is { } textColor) ApplyCustomText(app, ReadableOn(textColor, IsDark ? Color.FromRgb(0x20, 0x20, 0x20) : Colors.White));

        foreach (var (key, colors) in Palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(cyber ? colors.Cyber : IsDark ? colors.Dark : colors.Light);
            app.Resources[key] = new SolidColorBrush(color);
        }
    }

    /// <summary>The color <paramref name="amount"/> (0..1) of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static Color Mix(Color from, Color to, double amount)
    {
        byte M(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        return Color.FromRgb(M(from.R, to.R), M(from.G, to.G), M(from.B, to.B));
    }

    /// <summary>The color moved towards white or black (keeping its hue) until it reads on <paramref name="background"/> (contrast 4.5 : 1).</summary>
    private static Color ReadableOn(Color color, Color background)
    {
        var towards = TabColors.Luminance(background) < 0.5 ? Colors.White : Colors.Black;
        for (int i = 0; i < 20 && TabColors.Contrast(color, background) < 4.5; i++) color = Mix(color, towards, 0.1);
        return color;
    }

    /// <summary>
    /// The Custom style: the text of the base style (Light or Dark) gets the user's color. The backgrounds stay as they are. Like Cyber Cyan,
    /// the theme's text brushes are replaced (they are found by the controls in the theme's own dictionary, so the entries there are
    /// replaced and the old values put back by the next Apply); a brush keeps its see-through value, so disabled and secondary text stay dimmer.
    /// </summary>
    private static void ApplyCustomText(Application app, Color text)
    {
        foreach (var dictionary in app.Resources.MergedDictionaries.ToList())
        {
            if (dictionary["ApplicationBackgroundBrush"] is not SolidColorBrush) continue;   // not the theme's dictionary

            foreach (System.Collections.DictionaryEntry entry in dictionary.Cast<System.Collections.DictionaryEntry>().ToList())
            {
                if (entry.Key is not string key || entry.Value is not SolidColorBrush brush) continue;

                bool isText = (key.Contains("Foreground") || key.StartsWith("TextFillColor"))
                              && !key.Contains("Inverse") && !key.Contains("OnAccent") && !key.StartsWith("Accent");
                // Only the theme's plain text: white in Dark, black in Light (any see-through value of them).
                var c = brush.Color;
                bool plain = IsDark ? c.R == 255 && c.G == 255 && c.B == 255 : c.R == 0 && c.G == 0 && c.B == 0;
                if (!isText || !plain) continue;

                Replaced.Add((dictionary, key, brush));
                var replaced = new SolidColorBrush(Color.FromArgb(c.A, text.R, text.G, text.B));
                replaced.Freeze();
                dictionary[key] = replaced;
            }
        }
    }

    /// <summary>
    /// Puts our own brushes over the ones of the Fluent dark theme (the controls look them up by name, dynamically):
    /// the near-white text becomes light blue, and the window backgrounds become black.
    /// </summary>
    private static void ApplyCyberColors(Application app)
    {
        foreach (var dictionary in app.Resources.MergedDictionaries.ToList())
        {
            foreach (System.Collections.DictionaryEntry entry in dictionary)
            {
                if (entry.Key is not string key || entry.Value is not SolidColorBrush brush) continue;

                var color = brush.Color;
                Color? replacement = null;

                bool isText = (key.Contains("Foreground") || key.StartsWith("TextFillColor"))
                              && !key.Contains("Dark") && !key.Contains("Inverse") && !key.StartsWith("Accent");
                bool isWindowBackground = key is "ApplicationBackgroundBrush" or "WindowBackground"
                                          || (key.StartsWith("SolidBackgroundFillColor") && !key.Contains("Alt"));

                if (isText && color.R == 255 && color.G == 255 && color.B == 255)
                    replacement = Color.FromArgb(color.A, CyberText.R, CyberText.G, CyberText.B);   // keeps the transparency
                else if (isWindowBackground)
                    replacement = Colors.Black;

                if (replacement == null) continue;

                var replaced = new SolidColorBrush(replacement.Value);
                replaced.Freeze();
                app.Resources[key] = replaced;
                CyberKeys.Add(key);
            }
        }
    }

    /// <summary>The "Choose your default app mode" setting of Windows.</summary>
    private static bool WindowsUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is 0;
        }
        catch
        {
            return false;
        }
    }
}
