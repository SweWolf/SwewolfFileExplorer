using System.Runtime.InteropServices;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// A way out when the appearance is unreadable (a text color, a font ...): <c>--safe-appearance</c> (or Shift held while the program starts)
/// shows this run in the plain System style with the usual font and changes nothing in settings.json; <c>--reset-appearance</c> also writes
/// the default Style, Custom style and Font back, for good.
/// </summary>
public static class AppearanceSafety
{
    public const string SafeSwitch  = "--safe-appearance";
    public const string ResetSwitch = "--reset-appearance";

    /// <summary>This run ignores the saved Style and Font (the settings file is not changed).</summary>
    public static bool Active { get; private set; }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    /// <summary>
    /// Reads the switches (and the Shift key) once at start; returns the arguments without the switches. With the reset switch the default
    /// appearance is saved at once.
    /// </summary>
    public static string[] Extract(string[] args)
    {
        bool safe = args.Any(a => a.Equals(SafeSwitch, StringComparison.OrdinalIgnoreCase));
        bool reset = args.Any(a => a.Equals(ResetSwitch, StringComparison.OrdinalIgnoreCase));
        if (!safe && !reset)
        {
            try { safe = (GetAsyncKeyState(0x10) & 0x8000) != 0; } catch { }   // Shift held while the program starts
        }

        if (reset)
        {
            try
            {
                var s = AppSettingsStore.Current;
                s.Style = "System"; s.CustomBase = "Dark"; s.CustomColor = "#4CC2FF"; s.FontFamily = "";
                AppSettingsStore.Save(s);
            }
            catch (Exception ex) { LogFiles.AppendError("Could not reset the appearance: " + ex.Message); }
        }
        Active = safe && !reset;
        return args.Where(a => !a.Equals(SafeSwitch, StringComparison.OrdinalIgnoreCase) && !a.Equals(ResetSwitch, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
