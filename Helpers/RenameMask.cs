using System.IO;
using System.Text;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Multiple rename with a name pattern, as the command prompt's <c>ren</c> does it (2026-12-06, asked by the user). The Rename box for several
/// files has two patterns, one for the name and one for the extension (the extension keeps its own box, as in the single Rename box).
/// <para>
/// <b>The pattern language</b> (the original text is the "source": the name without its extension, or the extension without its dot):
/// <c>*</c> = the rest of the source (all of it when nothing was taken before), <c>?</c> = the next one character of the source (nothing when the
/// source is shorter), every other character is written as it is. So <c>*_test</c> adds "_test" at the end, <c>new_*</c> puts "new_" in front,
/// <c>???</c> keeps the first three characters and drops the rest (that is how characters are removed), <c>?_*</c> puts an underscore after the
/// first character; in the extension box <c>md</c> gives every file the extension .md and <c>*</c> keeps the old ones.
/// </para>
/// <para>
/// <b>All or nothing:</b> <see cref="Plan"/> says for every file what its new name is and what is wrong with it (not allowed, taken by a file
/// that is already there, or the same as the new name of another selected file). The window only lets the user go on when nothing is wrong,
/// and the rename checks again right before it starts, so two files can never end up with the same name and nothing is ever overwritten.
/// A name that an existing file has is refused even if that file is itself being renamed (no chains: a to b while b to c).
/// </para>
/// <para>
/// History: 2026-12-06 first version (no counterpart in the sibling apps). 2026-12-06 later: <see cref="Options"/> (find and replace, letter case).
    /// 2026-12-07: <c>folders</c> parameter of <see cref="Plan"/>: a folder has no extension, so the whole name is the name.
/// </para>
/// </summary>
public static class RenameMask
{
    /// <summary>Letter case of the new name (not the extension).</summary>
    public enum CaseMode { Keep, Upper, Lower, Proper, Title }

    /// <summary>Find and replace in the old name (before the pattern) and the letter case (after it). An empty Find replaces nothing.</summary>
    public sealed record Options(string Find = "", string Replace = "", bool MatchCase = false, CaseMode Case = CaseMode.Keep);

    /// <summary>The new name of one file; <see cref="Problem"/> is null when it can be used.</summary>
    public sealed record Entry(string Path, string OldName, string NewName, string? Problem)
    {
        public bool Changed => !string.Equals(OldName, NewName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Splits a file name the way the Rename box does: the extension is what follows the last dot, except in a name that is all extension
    /// (".gitignore"). <paramref name="locked"/> is true for an extension Windows never shows (.lnk, .url ...): that one is left untouched.
    /// </summary>
    public static (string Stem, string Ext, bool Locked) Split(string name)
    {
        var extension = System.IO.Path.GetExtension(name);
        if (extension.Length == 0 || extension.Length == name.Length) return (name, "", false);
        return (name[..^extension.Length], extension[1..], ShellExtensions.IsSpecialShellExtension(extension));
    }

    /// <summary>Applies one pattern to one source text.</summary>
    public static string Apply(string mask, string source)
    {
        var sb = new StringBuilder();
        int p = 0;   // how much of the source has been used
        foreach (var c in mask)
        {
            if (c == '*')
            {
                if (p < source.Length) sb.Append(source, p, source.Length - p);
                p = source.Length;
            }
            else if (c == '?')
            {
                if (p < source.Length) sb.Append(source[p]);
                if (p < source.Length) p++;
            }
            else
                sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// The new name of every file. <paramref name="exists"/> says whether a path is taken (by a file or a folder). A file that
    /// is not changed by the patterns gets no problem, whatever it is called.
    /// </summary>
    public static List<Entry> Plan(IReadOnlyList<string> paths, string nameMask, string extMask, Func<string, bool> exists, Options? options = null, bool folders = false)
    {
        var entries = new List<Entry>(paths.Count);
        foreach (var path in paths)
        {
            var old = System.IO.Path.GetFileName(path);
            var (stem, ext, locked) = folders ? (old, "", false) : Split(old);   // a folder has no extension: a dot in its name is just a dot

            // Order: find and replace in the old name, then the pattern, then the letter case. The extension only meets its pattern.
            if (options != null && options.Find.Length > 0)
                stem = stem.Replace(options.Find, options.Replace, options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            var newStem = Apply(nameMask, stem);
            if (options != null && newStem.Length > 0)
                newStem = options.Case switch
                {
                    CaseMode.Upper  => SmartName.ToUpper(newStem),
                    CaseMode.Lower  => SmartName.ToLower(newStem),
                    CaseMode.Proper => SmartName.ToProper(newStem),
                    CaseMode.Title  => SmartName.ToTitle(newStem),
                    _ => newStem,
                };
            var newExt  = folders ? "" : locked ? ext : Apply(extMask, ext);
            var name    = newExt.Length > 0 ? newStem + "." + newExt : newStem;

            string? problem = string.Equals(name, old, StringComparison.Ordinal) ? null : NotAllowed(newStem, name);
            entries.Add(new Entry(path, old, name, problem));
        }

        // The same new name twice (the same folder, any case), or the name of something that is there already.
        var groups = entries.Where(e => e.Changed && e.Problem == null)
                            .GroupBy(e => TargetOf(e), StringComparer.OrdinalIgnoreCase)
                            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (!e.Changed || e.Problem != null) continue;

            var target = TargetOf(e);
            bool sameItem = string.Equals(target, e.Path, StringComparison.OrdinalIgnoreCase);   // a change of case only
            if (groups[target] > 1)
                entries[i] = e with { Problem = "another file gets the same name" };
            else if (!sameItem && exists(target))
                entries[i] = e with { Problem = "a file with this name is already there" };
        }
        return entries;
    }

    private static string TargetOf(Entry e) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(e.Path)!, e.NewName);

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>What is wrong with a new name as such (not looking at other files), or null.</summary>
    private static string? NotAllowed(string newStem, string name)
    {
        if (newStem.Length == 0) return "the name would be empty";
        if (name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) return "the name has a character that is not allowed";
        if (name.EndsWith(' ') || name.EndsWith('.')) return "a name cannot end with a space or a period";
        if (name.Length > 255) return "the name is too long";
        var first = name.Split('.')[0].TrimEnd(' ');
        if (Reserved.Contains(first)) return "Windows reserves this name";
        return null;
    }
}
