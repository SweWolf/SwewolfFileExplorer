using System.Diagnostics;
using System.IO;
using System.Windows;

namespace SwewolfFileExplorer.Helpers;

/// <summary>What happened when a video or music file was handed to SweWolf Media Player.</summary>
public enum LaunchResult
{
    /// <summary>The player was started: it marks the file read after 60 seconds of playing, so the explorer does not.</summary>
    Started,
    /// <summary>No player: the caller opens the file with the program Windows has for it (and marks it read, as for any file).</summary>
    UseDefaultProgram,
    /// <summary>The user did not want to open it after all.</summary>
    Canceled,
}

/// <summary>Which files go to SweWolf Media Player (video and music), and how it is started and found.</summary>
public static class MediaPlayerLauncher
{
    private const string AppName = "SwewolfMediaPlayer";
    private const string DisplayName = "SweWolf Media Player";

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".mpg", ".mpeg", ".mpe", ".ts", ".m2ts", ".mts",
        ".3gp", ".vob", ".ogv", ".divx", ".asf", ".rm", ".rmvb",
    };

    // music (the ones the player lists, plus SID tunes and the .cda tracks of an audio CD: a 44-byte stub that the player turns into
    // cdda:// and the track number, see MediaPlayerForm.cs there)
    private static readonly HashSet<string> MusicExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".wma", ".wav", ".aif", ".aiff", ".sid", ".cda",
    };

    /// <summary>A video or music file: it is played in SweWolf Media Player.</summary>
    public static bool IsMedia(string name) => IsVideo(name) || MusicExtensions.Contains(Path.GetExtension(name));

    /// <summary>A video file.</summary>
    public static bool IsVideo(string name) => VideoExtensions.Contains(Path.GetExtension(name));

    /// <summary>
    /// The player's EXE, looked for in the order of D:\Dev\CLAUDE.md ("Finding a sibling app"): next to this EXE, then
    /// ..\SwewolfMediaPlayer\SwewolfMediaPlayer.exe. Not found: null, and the caller uses the program Windows has for the file.
    /// </summary>
    public static string? FindPlayer()
    {
        var here = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(here, AppName + ".exe"),
            Path.GetFullPath(Path.Combine(here, "..", AppName, AppName + ".exe")),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static System.Windows.Media.ImageSource? _icon;

    /// <summary>The player's own icon (kept after the first lookup).</summary>
    public static System.Windows.Media.ImageSource? GetIcon(string exe) => _icon ??= IconHelper.GetIcon(exe);

    /// <summary>
    /// "Edit with SweWolf Media Player": starts the player (or hands the file to the one running) with <c>--edit</c> before the file name,
    /// which opens it in the player's edit mode. Only for a real file on the disk; the caller checks that the player is found.
    /// </summary>
    public static void Edit(string path)
    {
        var exe = FindPlayer();
        if (exe == null) return;
        try
        {
            var info = new ProcessStartInfo { FileName = exe, UseShellExecute = false };
            info.ArgumentList.Add("--edit");
            info.ArgumentList.Add(path);
            Process.Start(info);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{DisplayName} could not be started.\n\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static bool _warmedUp;

    /// <summary>
    /// Once per run (Settings > Media Player > preload, on by default): starts the player with <c>--warm-up</c>, which loads its video engine
    /// and ends by itself with no window. The first load of the engine can take 20 to 75 seconds (antivirus scan, cold disk cache); doing it
    /// here, in the background at low priority, makes the first real video open fast. Does nothing when the player is not found.
    /// </summary>
    public static void WarmUpPlayer()
    {
        if (_warmedUp || !AppSettingsStore.Current.PreloadMediaPlayer) return;
        _warmedUp = true;
        var exe = FindPlayer();
        if (exe == null) return;
        try
        {
            var info = new ProcessStartInfo { FileName = exe, UseShellExecute = false, CreateNoWindow = true };
            info.ArgumentList.Add("--warm-up");
            var process = Process.Start(info);
            try { if (process != null) process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
        }
        catch (Exception) { /* a warm-up that cannot start is no loss */ }
    }

    /// <summary>
    /// Starts the player with the file. <paramref name="libraryPath"/> is what the file is called in the library when it differs
    /// from the file played (a file unpacked from an archive to a temporary folder).
    /// </summary>
    public static LaunchResult Open(string playPath, string? libraryPath, long startMs = 0, bool noResume = false)
    {
        var exe = FindPlayer();
        if (exe == null) return LaunchResult.UseDefaultProgram;   // the file's own program (the caller opens it)

        try
        {
            var info = new ProcessStartInfo { FileName = exe, UseShellExecute = false };
            info.ArgumentList.Add(playPath);
            if (libraryPath != null)
            {
                info.ArgumentList.Add("--library-path");
                info.ArgumentList.Add(libraryPath);
            }
            if (startMs > 0)   // Demo Play: the file starts at this time
            {
                info.ArgumentList.Add("--start-at");
                info.ArgumentList.Add(startMs.ToString());
            }
            if (noResume) info.ArgumentList.Add("--no-resume");   // Demo / Intro Play: the saved resume point is not used or asked about
            Process.Start(info);
            return LaunchResult.Started;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{DisplayName} could not be started.\n\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return LaunchResult.UseDefaultProgram;
        }
    }
}
