using System.IO;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// "Look Up Covers Online for This Folder": the user can turn the automatic online cover lookup (<see cref="OnlineCovers"/>) off for a folder.
/// Off always includes all the folders below it, so the question for a folder is: is it off itself, or is a folder above it off?
/// Kept in the library database (<see cref="LibraryStore.SetFolderNoOnlineCovers"/>, so it follows a renamed or moved folder and a drive that keeps
/// its data on itself). A folder's own value is read once per run and kept here; a change is written in the background.
/// Only the automatic lookup is stopped: embedded pictures, pictures in the folder, the user's own choices and Scrape for Pictures are not touched.
/// </summary>
public static class CoverLookupSwitch
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, bool> Own = new(StringComparer.OrdinalIgnoreCase);   // folder key -> turned off in this folder itself

    /// <summary>Raised (on the thread that made the change) when the value of a folder changed; the argument is that folder.</summary>
    public static event Action<string>? Changed;

    /// <summary>True when the lookup is off for <paramref name="folder"/>: turned off in it, or in a folder above it.</summary>
    public static bool IsOff(string? folder) => OffIn(folder) != null;

    /// <summary>The nearest folder (the folder itself, else its parent, and so on) in which the lookup was turned off; null if it is not off.</summary>
    public static string? OffIn(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        try
        {
            foreach (var candidate in SelfAndParents(folder))
                if (IsOffHere(candidate)) return candidate;
        }
        catch { }   // a path that is no real folder path (a web address, an odd name): nothing is turned off there
        return null;
    }

    /// <summary>True when the lookup was turned off in <paramref name="folder"/> itself (not counting the folders above it).</summary>
    public static bool IsOffHere(string folder)
    {
        var key = Key(folder);
        lock (Gate)
        {
            if (!Own.TryGetValue(key, out var off))
            {
                off = LibraryStore.GetFolderPrefs(folder)?.NoOnlineCovers ?? false;   // one small query, once per folder and run
                Own[key] = off;
            }
            return off;
        }
    }

    /// <summary>Turns the lookup off (or on again) in <paramref name="folder"/>: used at once, and remembered in the library.</summary>
    public static void Set(string folder, bool off)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        lock (Gate) Own[Key(folder)] = off;
        LibraryService.Queue(() => LibraryStore.SetFolderNoOnlineCovers(folder, off));
        Changed?.Invoke(folder);
    }

    private static string Key(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private static IEnumerable<string> SelfAndParents(string path)
    {
        string? p = path;
        while (!string.IsNullOrWhiteSpace(p))
        {
            yield return p;
            var parent = Path.GetDirectoryName(p.TrimEnd('\\', '/'));
            if (string.IsNullOrWhiteSpace(parent) || string.Equals(parent.TrimEnd('\\', '/'), p.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) yield break;
            p = parent;
        }
    }

    /// <summary>For tests: forget what was read, so the next question asks the library again.</summary>
    public static void ForgetCache() { lock (Gate) Own.Clear(); }
}
