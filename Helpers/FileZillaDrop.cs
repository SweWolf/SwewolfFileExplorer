using System.IO;
using System.Runtime.InteropServices;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Dragging a file from a FileZilla server list. FileZilla does not offer the files: it offers an empty temporary folder
/// (<c>fz3temp-...</c> in %TEMP%) and learns the target through its shell extension (fzshellext), a copy hook that fires when the
/// receiving program copies that folder with Windows' <c>SHFileOperation</c>, as Explorer does. This program copies with
/// CopyFileEx, so the hook never fired and FileZilla said "Could not determine the target of the Drag&amp;Drop operation".
/// Doing one SHFileOperation copy of the dummy folder into the target folder tells FileZilla where to download to; FileZilla
/// then downloads the real files itself (and the copy hook stops the dummy copy).
///
/// History:
///   2026-12-19  Recognized by FileZilla's data format and the fz3- folder name (the first guess fz3temp was wrong).
///   2026-12-19  First version (found by the user: a drag from FileZilla's server pane failed here but worked in Windows Explorer).
/// </summary>
internal static class FileZillaDrop
{
    /// <summary>
    /// True when the drag comes from FileZilla's server list: it carries FileZilla's own data format, and every dropped item is
    /// its dummy folder (<c>fz3-&lt;digits&gt;</c>, found in the log at 2026-12-19 as C:\Windows\Temp\fz3-17977040409640).
    /// </summary>
    public static bool IsDummy(System.Windows.IDataObject data, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0) return false;
        try { if (!data.GetDataPresent("FileZilla3RemoteDataObject")) return false; } catch { return false; }
        foreach (var p in paths)
        {
            try
            {
                var full = Path.GetFullPath(p.TrimEnd('\\', '/'));
                if (!Directory.Exists(full)) return false;
                if (!Path.GetFileName(full).StartsWith("fz3", StringComparison.OrdinalIgnoreCase)) return false;
            }
            catch { return false; }
        }
        return true;
    }

    private static string _lastLogged = "";

    /// <summary>Writes what a drag carries to errors.log (once per distinct content): the formats and the file paths.</summary>
    public static void Log(string where, System.Windows.IDataObject data, string folder)
    {
        try
        {
            var formats = string.Join(", ", data.GetFormats(false));
            string paths = "";
            try { if (data.GetDataPresent(System.Windows.DataFormats.FileDrop) && data.GetData(System.Windows.DataFormats.FileDrop) is string[] a) paths = string.Join(" | ", a.Select(x => x + (File.Exists(x) ? " [file]" : Directory.Exists(x) ? " [dir]" : " [missing]"))); }
            catch (Exception ex) { paths = "error " + ex.Message; }
            var text = $"Drag at {where} onto \"{folder}\": formats = {formats}; paths = {paths}";
            if (text == _lastLogged) return;
            _lastLogged = text;
            LogFiles.AppendError(text);
        }
        catch { }
    }

    /// <summary>Tells FileZilla (through its copy hook) that the dummy folders were dropped in <paramref name="targetFolder"/>.</summary>
    public static void Copy(IEnumerable<string> dummies, string targetFolder)
    {
        const uint FO_COPY = 2;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMMKDIR = 0x200, FOF_NOERRORUI = 0x400;
        var op = new SHFILEOPSTRUCT
        {
            wFunc = FO_COPY,
            pFrom = string.Join("\0", dummies.Select(d => d.TrimEnd('\\', '/'))) + "\0",
            pTo = targetFolder.TrimEnd('\\', '/') + "\0",
            fFlags = FOF_SILENT | FOF_NOCONFIRMMKDIR | FOF_NOERRORUI,
        };
        SHFileOperationW(ref op);   // the result does not matter: the hook has been told the target
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCT op);
}
