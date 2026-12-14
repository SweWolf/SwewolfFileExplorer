using System.ComponentModel;
using System.IO;
using System.Windows;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// The font an unread file gets in the list (Settings > Unread files: bold and/or italic). The list binds to the one
/// <see cref="Instance"/>, so a change in Settings shows at once.
/// </summary>
public sealed class UnreadStyle : INotifyPropertyChanged
{
    public static UnreadStyle Instance { get; } = new();

    public FontWeight Weight => AppSettingsStore.Current.UnreadBold ? FontWeights.Bold : FontWeights.Normal;
    public FontStyle Style => AppSettingsStore.Current.UnreadItalic ? FontStyles.Italic : FontStyles.Normal;

    /// <summary>The settings that say which folders get the font: 0 all, 1 listed folders + drives with local data, 2 only drives with local data.</summary>
    public const int ModeAll = 0, ModeConfigured = 1, ModeLocalOnly = 2;

    /// <summary>
    /// Do unread files in this folder get the unread font? (Only the look: the read marks are kept in every folder.) Mode 1 and 2: a folder on a
    /// drive that keeps its tracking data locally always does (that choice cannot be turned off here); mode 1 also the folders of the list and
    /// everything below them. Call it once per folder read, not per file: it asks Windows about the drive.
    /// </summary>
    public static bool AppliesTo(string? folder)
    {
        var settings = AppSettingsStore.Current;
        int mode = settings.UnreadStyleMode;
        if (mode == ModeAll || string.IsNullOrEmpty(folder)) return true;
        if (OnLocalDataDrive(folder)) return true;
        return mode == ModeConfigured && IsInList(folder, settings.UnreadStyleFolders);
    }

    private static bool OnLocalDataDrive(string folder)
    {
        try
        {
            var root = Path.GetPathRoot(folder);
            if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal)) return false;   // a network share keeps its data on this computer
            return LibraryStore.GetDriveDataKind(root) is LibraryStore.DriveDataKind.OnDriveByChoice or LibraryStore.DriveDataKind.OnDriveAlways;
        }
        catch { return false; }
    }

    /// <summary>The full paths of the list (one per line; quotes and a closing backslash forgiven), no doubles; lines that are not a full path are dropped.</summary>
    public static List<string> ParseFolders(string? text)
    {
        var result = new List<string>();
        foreach (var raw in (text ?? "").Split('\n', '\r'))
        {
            var line = raw.Replace("\"", "").Trim();
            if (line.Length == 0 || !Path.IsPathFullyQualified(line)) continue;
            try { line = Path.GetFullPath(line); } catch { continue; }
            if (line.Length > 3) line = line.TrimEnd('\\');   // C:\ keeps its backslash
            if (!result.Contains(line, StringComparer.OrdinalIgnoreCase)) result.Add(line);
        }
        return result;
    }

    /// <summary>Is the folder one of the listed ones, or below one of them?</summary>
    public static bool IsInList(string folder, string? listText) => ListedEntry(folder, listText) != null;

    /// <summary>The entry of the list that covers the folder (the folder itself, or the nearest folder above it that is listed), else null.</summary>
    public static string? ListedEntry(string folder, string? listText)
    {
        string full;
        try { full = Path.GetFullPath(folder); } catch { return null; }
        string? best = null;
        foreach (var entry in ParseFolders(listText))
        {
            var prefix = entry.EndsWith('\\') ? entry : entry + "\\";
            if ((full.Equals(entry, StringComparison.OrdinalIgnoreCase) || full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                && (best == null || entry.Length > best.Length)) best = entry;
        }
        return best;
    }

    /// <summary>Does the drive of this folder keep its tracking data locally (on the drive itself)? Then the font style is always on there.</summary>
    public static bool IsOnLocalDataDrive(string folder) => OnLocalDataDrive(folder);

    /// <summary>Puts the folder on the list (and saves the setting). Nothing happens when it is on the list already.</summary>
    public static void AddFolder(string folder)
    {
        var s = AppSettingsStore.Current;
        var list = ParseFolders(s.UnreadStyleFolders);
        var full = ParseFolders(folder).FirstOrDefault();
        if (full == null || list.Contains(full, StringComparer.OrdinalIgnoreCase)) return;
        list.Add(full);
        s.UnreadStyleFolders = string.Join("\n", list);
        AppSettingsStore.Save(s);
    }


    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Weight)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Style)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
