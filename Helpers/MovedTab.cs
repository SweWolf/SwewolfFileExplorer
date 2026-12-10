using System.IO;
using System.Text.Json;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// "Move tab to new window": the old window writes the tab's state (<see cref="TabState"/>) to a small file in %TEMP% and starts a new
/// process with <c>--move-tab &lt;file&gt;</c>; the new window reads the file (and deletes it) and shows the tab instead of its start tab.
/// Not a workspace or session file on purpose: it never counts as one (no questions, no session, nothing remembered).
/// </summary>
public static class MovedTab
{
    public const string Switch = "--move-tab";

    private static string Folder => Path.Combine(Path.GetTempPath(), "SwewolfFileExplorer", "MovedTabs");

    /// <summary>Writes the state; the path of the file, or null if it could not be written.</summary>
    public static string? Write(TabState state)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(file, JsonSerializer.Serialize(state), new System.Text.UTF8Encoding(false));
            return file;
        }
        catch (Exception ex) { LogFiles.AppendError("Could not save the tab to move: " + ex.Message); return null; }
    }

    /// <summary>The arguments without <c>--move-tab file</c>; <paramref name="state"/> is the tab it named (null if none or unreadable). The file is deleted.</summary>
    public static string[] Extract(string[] args, out TabState? state)
    {
        state = null;
        int i = Array.FindIndex(args, a => a.Equals(Switch, StringComparison.OrdinalIgnoreCase));
        if (i < 0) return args;

        if (i + 1 < args.Length)
        {
            var file = args[i + 1];
            try
            {
                // Only a file in our own temp folder is read (the switch is for our own windows, not a way to read any file).
                if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), Folder, StringComparison.OrdinalIgnoreCase) && File.Exists(file))
                {
                    state = JsonSerializer.Deserialize<TabState>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    File.Delete(file);
                }
            }
            catch (Exception ex) { LogFiles.AppendError("Could not read the moved tab: " + ex.Message); }
        }
        return args.Where((_, k) => k != i && k != i + 1).ToArray();
    }
}
