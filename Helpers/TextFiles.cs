using System.IO;
using System.Text;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Reads small text files whose encoding is not known (an .nfo from Kodi, Jellyfin or an old tool): UTF-16 and UTF-8 with a byte
/// order mark are recognized by it; without one the file is UTF-8 if it is valid UTF-8, otherwise ANSI (Latin-1: å ä ö).
/// <c>File.ReadAllText</c> alone would show an ANSI file's å ä ö as replacement characters.
/// </summary>
public static class TextFiles
{
    public static string ReadAllText(string path) => Decode(File.ReadAllBytes(path));

    /// <summary>Extensions whose files are shown as text in the preview pane (the first lines).</summary>
    private static readonly HashSet<string> PreviewExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "txt", "md", "markdown", "log", "xml", "html", "htm", "xhtml", "json", "jsonc", "csv", "tsv", "ini", "cfg", "conf", "yaml", "yml",
        "toml", "css", "scss", "js", "ts", "jsx", "tsx", "cs", "vb", "py", "sql", "bat", "cmd", "ps1", "sh", "xaml", "csproj", "sln",
        "props", "targets", "config", "manifest", "srt", "vtt", "ass", "ssa", "sub", "reg", "inf", "nfo", "diz", "tex", "rst", "diff",
        "patch", "properties", "gitignore", "gitattributes", "editorconfig", "c", "h", "cpp", "hpp", "java", "kt", "go", "rs", "php",
        "rb", "pl", "lua", "r", "swift", "vbs", "wsf", "url", "lnk.txt", "readme", "xmp"
    };

    /// <summary>Is this a file whose first lines the preview pane shows as text (by extension; a file with no extension is looked into)?</summary>
    public static bool IsTextPreviewable(string path)
    {
        var ext = Path.GetExtension(path).TrimStart('.');
        if (ext.Length == 0) return ProgramTypes.LooksLikeText(path);
        return PreviewExtensions.Contains(ext);
    }

    /// <summary>
    /// The first lines of a text file for the preview pane: at most <paramref name="maxBytes"/> read, decoded like <see cref="Decode"/>
    /// (a multi-byte character cut by the limit is dropped, not shown as garbage), at most <paramref name="maxLines"/> lines of
    /// <paramref name="maxChars"/> characters, tabs as four spaces. Null when the file is empty, unreadable or not text (a zero byte).
    /// </summary>
    public static string? ReadPreview(string path, int maxBytes = 16384, int maxLines = 60, int maxChars = 200)
    {
        try
        {
            byte[] b;
            bool cut;
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                b = new byte[(int)Math.Min(maxBytes, s.Length)];
                int n = 0, r;
                while (n < b.Length && (r = s.Read(b, n, b.Length - n)) > 0) n += r;
                if (n < b.Length) Array.Resize(ref b, n);
                cut = s.Length > maxBytes;
            }
            if (b.Length == 0) return null;
            bool utf16 = b.Length >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF));
            if (!utf16 && Array.IndexOf(b, (byte)0) >= 0) return null;   // binary

            string text;
            if (utf16 && cut && (b.Length & 1) == 1) text = Decode(b[..^1]);
            else if (!utf16 && cut)
            {
                // A UTF-8 character may be cut at the end: try dropping up to 3 bytes before falling back to ANSI.
                text = null!;
                for (int drop = 0; drop <= 3 && drop < b.Length && text == null; drop++)
                {
                    try { text = new UTF8Encoding(false, true).GetString(b, 0, b.Length - drop); } catch (DecoderFallbackException) { }
                }
                text ??= Decode(b);
            }
            else text = Decode(b);

            var sb = new StringBuilder();
            int lines = 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r').Replace("\t", "    ");
                if (line.Length > maxChars) line = line[..maxChars];
                sb.Append(line).Append('\n');
                if (++lines >= maxLines) break;
            }
            var result = sb.ToString().TrimEnd('\n');
            return result.Length == 0 ? null : result;
        }
        catch { return null; }
    }

    /// <summary>UTF-16 little endian text with no byte order mark (some .ini files): in the first bytes, nearly every odd byte is zero and no even byte is.</summary>
    private static bool LooksUtf16NoBom(byte[] b)
    {
        int n = Math.Min(b.Length, 512) & ~1;
        if (n < 4) return false;
        int oddZero = 0, evenZero = 0;
        for (int i = 0; i < n; i += 2) { if (b[i] == 0) evenZero++; if (b[i + 1] == 0) oddZero++; }
        return evenZero == 0 && oddZero >= n / 2 * 0.9;
    }

    public static string Decode(byte[] b)
    {
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);

        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(b); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(b); }
    }
}
