using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// A sibling app that the right-click menu of the file list starts with the selected file(s) as its arguments (Convert Audio Files,
/// Merge Media Files, Split Media Files). Found as in D:\Dev\CLAUDE.md ("Finding a sibling app"): next to this EXE, then
/// ..\&lt;AppName&gt;\&lt;AppName&gt;.exe. These are features only the sibling has: the menu item is always shown for a fitting
/// selection, and when the app is missing the click says where to get it (link to its GitHub releases page).
/// </summary>
public sealed class SiblingApp
{
    private static readonly string[] AudioExt = [".mp3", ".flac", ".m4a", ".aac", ".ogg", ".oga", ".opus", ".wma", ".wav", ".aif", ".aiff"];
    private static readonly string[] VideoExt = [".mp4", ".m4v", ".mov", ".mkv", ".avi", ".webm", ".flv", ".wmv"];
    private static readonly string[] ImageExt = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"];

    public static readonly SiblingApp ConvertAudio = new("ConvertAudioFiles", "Convert Audio Files", 1, 1, AudioExt);
    public static readonly SiblingApp AudioToVideo = new("MP3toMP4", "MP3 to MP4", 1, 1, AudioExt);
    public static readonly SiblingApp MergeMedia = new("MergeMediaFiles", "Merge Media Files", 2, int.MaxValue, [.. VideoExt, .. ImageExt, .. AudioExt]);
    public static readonly SiblingApp SplitMedia = new("SplitMediaFiles", "Split Media Files", 1, 1, [.. VideoExt, .. AudioExt]);

    private readonly string _appName;
    private readonly string _displayName;
    private readonly int _min, _max;
    private readonly HashSet<string> _extensions;
    private ImageSource? _icon;

    private SiblingApp(string appName, string displayName, int min, int max, string[] extensions)
    {
        _appName = appName; _displayName = displayName; _min = min; _max = max;
        _extensions = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>True when the number of files fits and every one has a type the app takes.</summary>
    public bool Accepts(IReadOnlyCollection<string> names) =>
        names.Count >= _min && names.Count <= _max && names.All(n => _extensions.Contains(Path.GetExtension(n)));

    public string? FindExe()
    {
        var here = AppContext.BaseDirectory;
        return new[]
        {
            Path.Combine(here, _appName + ".exe"),
            Path.GetFullPath(Path.Combine(here, "..", _appName, _appName + ".exe")),
        }.FirstOrDefault(File.Exists);
    }

    public ImageSource? GetIcon(string exe) => _icon ??= IconHelper.GetIcon(exe);

    public void Open(IEnumerable<string> files)
    {
        var exe = FindExe();
        if (exe == null)
        {
            var page = $"https://github.com/SweWolf/{_appName}/releases";
            var answer = MessageBox.Show(
                $"{_displayName} was not found.\n\n" +
                $"It is a separate program by SweWolf Software. You can download it from the releases page:\n{page}\n\n" +
                $"After downloading, put it either in the same folder as {AppInfo.Name}, or in its own folder named {_appName} next to the {AppInfo.Name} folder.\n\n" +
                "Do you want to open the download page now?",
                AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.No);
            if (answer == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo { FileName = page, UseShellExecute = true }); }
                catch { }
            }
            return;
        }

        try
        {
            var info = new ProcessStartInfo { FileName = exe, UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
            foreach (var f in files) info.ArgumentList.Add(f);
            Process.Start(info);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{_displayName} could not be started.\n\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
