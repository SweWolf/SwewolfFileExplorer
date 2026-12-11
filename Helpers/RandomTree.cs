using System.IO;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Random Order with "Include subfolders": every playable file in a folder and all its subfolders, in a random order. Two ways to be random
/// (Settings > General > Play): every file equally likely (a plain shuffle: a folder with many files comes up more often), or a folder first
/// and then a file in it (a file in a small folder is more likely than one in a big folder). Either way each file is played once: the
/// result is the whole play order of a round. Junctions and symbolic links are not followed, and hidden items follow the usual hidden rules.
/// Reads the disk: call it from a background thread.
/// </summary>
public static class RandomTree
{
    /// <summary>The most files taken (a whole drive would never finish being listed); the result says when it was cut.</summary>
    public const int MaxFiles = 300_000;

    public sealed record Result(List<string> Order, int Folders, bool Capped);

    /// <param name="wanted">Says whether a file name is something the Play bar can play.</param>
    /// <param name="folderFirst">False: every file equally likely. True: a random folder first, then a random file in it.</param>
    /// <param name="first">A file the user chose: it plays first (the rest follows in random order). Null: none.</param>
    /// <param name="notFirst">The file that ended the last round: it is not first again (not applied with two files or fewer).</param>
    public static Result Build(string root, Func<string, bool> wanted, bool folderFirst, string? first, string? notFirst, CancellationToken cancel)
    {
        var byFolder = new List<List<string>>();
        int total = 0;
        bool capped = false;
        var pending = new Stack<string>();
        pending.Push(root);

        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
        while (pending.Count > 0 && !capped)
        {
            cancel.ThrowIfCancellationRequested();
            var folder = pending.Pop();
            List<string>? files = null;
            try
            {
                foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
                {
                    if (entry is DirectoryInfo dir)
                    {
                        bool link = (dir.Attributes & FileAttributes.ReparsePoint) != 0 && dir.LinkTarget != null;
                        bool hidden = (dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
                        if (!link && !hidden) pending.Push(dir.FullName);
                    }
                    else if (entry is FileInfo file && wanted(file.Name) && !HiddenItems.IsHiddenFile(file.Attributes, file.Name))
                    {
                        (files ??= new List<string>()).Add(file.FullName);
                        if (++total >= MaxFiles) { capped = true; break; }
                    }
                }
            }
            catch (Exception) { /* a folder that cannot be read has nothing to play */ }
            if (files != null) byFolder.Add(files);
        }

        // The chosen first file leaves its list, to be put at the head.
        string? head = null;
        if (first != null)
        {
            foreach (var list in byFolder)
            {
                int at = list.FindIndex(p => string.Equals(p, first, StringComparison.OrdinalIgnoreCase));
                if (at < 0) continue;
                head = list[at];
                list.RemoveAt(at);
                break;
            }
            byFolder.RemoveAll(l => l.Count == 0);
        }

        var order = new List<string>(total);
        if (!folderFirst)
        {
            foreach (var list in byFolder) order.AddRange(list);
            Shuffle(order);
        }
        else
        {
            foreach (var list in byFolder) Shuffle(list);
            var left = byFolder.ToList();
            while (left.Count > 0)
            {
                int f = Random.Shared.Next(left.Count);
                var list = left[f];
                order.Add(list[^1]);
                list.RemoveAt(list.Count - 1);
                if (list.Count == 0) { left[f] = left[^1]; left.RemoveAt(left.Count - 1); }
            }
        }

        if (head != null) order.Insert(0, head);
        else if (notFirst != null && order.Count > 2 && string.Equals(order[0], notFirst, StringComparison.OrdinalIgnoreCase))
        {
            int j = Random.Shared.Next(1, order.Count);
            (order[0], order[j]) = (order[j], order[0]);
        }
        return new Result(order, byFolder.Count + (head != null ? 1 : 0), capped);
    }

    private static void Shuffle<T>(List<T> items)
    {
        for (int i = items.Count - 1; i > 0; i--)   // Fisher-Yates
        {
            int j = Random.Shared.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
