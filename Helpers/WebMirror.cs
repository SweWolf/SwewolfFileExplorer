using System.IO;
using System.Media;

namespace SwewolfFileExplorer.Helpers;

// ─────────────────────────────────────────────────────────────────────────────
// WebMirror: "Mirror to Folder..." copies a web folder (an "Index of /" page, see WebFolder) into a folder on a disk or a network share.
// Self-contained apart from WebFolder, FileReplace, TransferProgress and LogFiles.
//
// History
//   2026-11-29  First version: plan (list the tree, date filter, up to date / new / differs), download under a temporary name,
//               Overwrite / Keep Old as "(old N)" / Skip, server date given to the local file, choices kept per web address.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>What to do with a file that is in the target folder already and differs from the server's.</summary>
public enum MirrorExisting { Overwrite = 0, KeepOld = 1, Skip = 2 }

/// <summary>What the user chose for a web address, kept in settings.json. The date is not kept: only when the last mirror finished (an offer for "since last time").</summary>
public sealed class MirrorChoice
{
    public string Target { get; set; } = "";
    public bool Subfolders { get; set; } = true;
    public int Existing { get; set; } = (int)MirrorExisting.Overwrite;
    public bool Sound { get; set; } = true;
    public DateTime? LastMirror { get; set; }
    public DateTime LastUsed { get; set; } = DateTime.Now;
}

public sealed class MirrorOptions
{
    public string Source { get; init; } = "";
    public string Target { get; init; } = "";
    public bool Subfolders { get; init; } = true;
    public MirrorExisting Existing { get; init; } = MirrorExisting.Overwrite;
    /// <summary>Only files the server says were modified at or after this time (a file with no date on the page always counts).</summary>
    public DateTime? Since { get; init; }
}

public sealed class MirrorResult
{
    public List<string> Downloaded { get; } = new();            // local paths of files written (new or replaced)
    public List<(string Name, string Reason)> Failed { get; } = new();
    public int New, Replaced, KeptOld, UpToDate, SkippedByChoice, TooOld;
    public long Bytes;
    public bool Canceled;
    public int Planned;                                          // files found on the server (after the date filter)
}

public static class WebMirror
{
    // ── Choices ──────────────────────────────────────────────────────────────

    public static string KeyFor(string source) => WebFolder.Normalize(source).ToLowerInvariant();

    /// <summary>What was chosen for this address before; else the last mirror's choices without a target folder; else the defaults.</summary>
    public static MirrorChoice ChoiceFor(string source)
    {
        var s = AppSettingsStore.Current;
        if (s.MirrorChoices.TryGetValue(KeyFor(source), out var own)) return own;
        var last = s.MirrorLast;
        return last == null
            ? new MirrorChoice()
            : new MirrorChoice { Subfolders = last.Subfolders, Existing = last.Existing, Sound = last.Sound };
    }

    public static void Remember(string source, MirrorChoice choice)
    {
        var s = AppSettingsStore.Current;
        choice.LastUsed = DateTime.Now;
        s.MirrorChoices[KeyFor(source)] = choice;
        s.MirrorLast = new MirrorChoice { Subfolders = choice.Subfolders, Existing = choice.Existing, Sound = choice.Sound };
        if (s.MirrorChoices.Count > 100)
            foreach (var k in s.MirrorChoices.OrderBy(p => p.Value.LastUsed).Take(s.MirrorChoices.Count - 100).Select(p => p.Key).ToList())
                s.MirrorChoices.Remove(k);
        AppSettingsStore.Save(s);
    }

    /// <summary>A mirror of this address finished (not canceled): the time is offered as "Since Last Mirror" next time.</summary>
    public static void MarkFinished(string source)
    {
        var s = AppSettingsStore.Current;
        if (!s.MirrorChoices.TryGetValue(KeyFor(source), out var c)) return;
        c.LastMirror = DateTime.Now;
        AppSettingsStore.Save(s);
    }

    // ── The sound ────────────────────────────────────────────────────────────

    [System.Runtime.InteropServices.DllImport("winmm.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool PlaySoundW(string sound, IntPtr module, uint flags);

    /// <summary>Windows' own notification sound (it follows the user's sound scheme); the system asterisk if the event is not set.</summary>
    public static void PlayDoneSound()
    {
        try { if (!PlaySoundW("Notification.Default", IntPtr.Zero, 0x10000 | 0x1 | 0x2)) SystemSounds.Asterisk.Play(); }
        catch { /* no sound is no problem */ }
    }

    // ── The work ─────────────────────────────────────────────────────────────

    private sealed record Item(string WebPath, string[] Relative, long Size, DateTime Modified);

    private const int MaxDepth = 40;
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(3);   // FAT keeps two seconds only

    public static Task<MirrorResult> RunAsync(MirrorOptions o, TransferProgress progress, CancellationToken cancel) =>
        Task.Run(() => RunCoreAsync(o, progress, cancel));

    private static async Task<MirrorResult> RunCoreAsync(MirrorOptions o, TransferProgress progress, CancellationToken cancel)
    {
        var result = new MirrorResult();
        progress.ItemWord = "File";
        progress.Preparing = true;

        // 1. What is on the server (the listings are read fresh).
        WebFolder.Invalidate(o.Source);
        var items = new List<Item>();
        var folders = new List<string[]>();
        try { await CollectAsync(o, o.Source, Array.Empty<string>(), 0, items, folders, result, progress, cancel); }
        catch (OperationCanceledException) { result.Canceled = true; return result; }
        catch (Exception ex) { result.Failed.Add((WebFolder.NameOf(o.Source), ex.Message)); return result; }
        result.Planned = items.Count;

        // 2. What is there already: up to date, to skip by choice, or to download.
        var todo = new List<Item>();
        try
        {
            foreach (var item in items)
            {
                cancel.ThrowIfCancellationRequested();
                string local = LocalPath(o.Target, item.Relative);
                if (Directory.Exists(local)) { result.Failed.Add((string.Join("/", item.Relative), "a folder with this name is in the target folder")); continue; }
                if (File.Exists(local))
                {
                    // The listing page only shows rounded sizes ("1.0M"), so the server is asked for the real size and date of the file.
                    progress.CurrentName = string.Join("/", item.Relative);
                    var head = await WebFolder.HeadAsync(item.WebPath, cancel).ConfigureAwait(false);
                    if (IsUpToDate(local, item, head)) { result.UpToDate++; continue; }
                    if (o.Existing == MirrorExisting.Skip) { result.SkippedByChoice++; continue; }
                }
                todo.Add(item);
            }
        }
        catch (OperationCanceledException) { result.Canceled = true; return result; }
        progress.FileTotal = todo.Count;
        progress.BytesTotal = todo.Sum(i => Math.Max(0, i.Size));
        progress.Preparing = false;

        // Empty folders of the server are made too.
        try { Directory.CreateDirectory(o.Target); foreach (var f in folders) Directory.CreateDirectory(LocalPath(o.Target, f)); }
        catch (Exception ex) { result.Failed.Add((o.Target, ex.Message)); return result; }

        // 3. Download.
        foreach (var item in todo)
        {
            if (cancel.IsCancellationRequested) { result.Canceled = true; break; }
            string name = string.Join("/", item.Relative);
            string local = LocalPath(o.Target, item.Relative);
            string? temp = null;
            try
            {
                bool exists = File.Exists(local);
                if (exists)   // refuse before a download that would be wasted
                {
                    if (o.Existing == MirrorExisting.Overwrite) FileReplace.CheckCanReplace(local);
                    else FileReplace.CheckCanRename(local);
                }

                temp = FileReplace.TempNameFor(local);
                progress.CurrentName = name;
                progress.FileIndex++;
                long written = 0;
                WebFolder.ServerFileInfo got;
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    got = await WebFolder.DownloadToStreamAsync(item.WebPath, file, cancel, n => { written += n; progress.BytesDone += n; });
                // The size is checked against what the server itself said in this download, never against the rounded size of the listing page.
                if (got.Length is { } promised && written != promised)
                    throw new IOException($"only {written} of {promised} bytes arrived");
                // The server's exact date when it gives one, else the page's.
                if (got.Modified is { } serverDate) File.SetLastWriteTime(temp, serverDate.LocalDateTime);
                else if (item.Modified != DateTime.MinValue) File.SetLastWriteTime(temp, item.Modified);

                if (!exists)
                {
                    FileReplace.MoveIntoPlace(temp, local, replaced: false);
                    result.New++;
                }
                else if (o.Existing == MirrorExisting.Overwrite)
                {
                    FileReplace.Remove(local);
                    FileReplace.MoveIntoPlace(temp, local, replaced: true);
                    result.Replaced++;
                }
                else
                {
                    FileReplace.PutInPlaceRenamingOld(temp, local, newIsTemp: true);
                    result.KeptOld++;
                }
                temp = null;
                result.Downloaded.Add(local);
                result.Bytes += written;
            }
            catch (OperationCanceledException) { result.Canceled = true; break; }
            catch (FileReplace.KeepTempException ex) { temp = null; result.Failed.Add((name, ex.Message)); }   // the finished file stays under its temporary name
            catch (Exception ex) { result.Failed.Add((name, ex.Message)); }
            finally { if (temp != null) try { File.Delete(temp); } catch { /* a half file may be left: it has a .swewolf-part name */ } }
        }

        foreach (var (name, reason) in result.Failed) LogFiles.AppendError($"Mirror of {o.Source}: {name}: {reason}");
        return result;
    }

    private static async Task CollectAsync(MirrorOptions o, string folder, string[] relative, int depth, List<Item> items, List<string[]> folders,
                                           MirrorResult result, TransferProgress progress, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        progress.CurrentName = relative.Length == 0 ? WebFolder.NameOf(folder) : string.Join("/", relative);
        foreach (var entry in await WebFolder.ListForMirrorAsync(folder).ConfigureAwait(false))
        {
            cancel.ThrowIfCancellationRequested();
            var rel = relative.Append(WebFolder.SafeFileName(entry.Name)).ToArray();
            if (entry.IsDirectory)
            {
                if (!o.Subfolders || depth >= MaxDepth) continue;
                folders.Add(rel);
                await CollectAsync(o, entry.FullPath, rel, depth + 1, items, folders, result, progress, cancel).ConfigureAwait(false);
            }
            else if (o.Since != null && entry.Modified != DateTime.MinValue && entry.Modified < o.Since) result.TooOld++;
            else items.Add(new Item(entry.FullPath, rel, entry.Size, entry.Modified));
        }
    }

    private static string LocalPath(string target, string[] relative) => Path.Combine(new[] { target }.Concat(relative).ToArray());

    /// <summary>The local file is the server's: the size is the same (when the page gives one) and the server's date is not newer (when it gives one).</summary>
    private static bool IsUpToDate(string local, Item item, WebFolder.ServerFileInfo? head)
    {
        var info = new FileInfo(local);
        // The server's own answer is exact. The listing page is the fallback and its size is rounded, so it is never compared as a size.
        long? size = head?.Length;
        DateTime? date = head?.Modified?.LocalDateTime ?? (item.Modified != DateTime.MinValue ? item.Modified : null);
        if (size == null && date == null) return false;   // nothing to compare: it is taken as changed
        if (size != null && info.Length != size) return false;
        if (date != null && date > info.LastWriteTime + Tolerance) return false;
        return true;
    }

    /// <summary>One message about how it went.</summary>
    public static string ReportText(MirrorResult r, string target, bool askToOpen)
    {
        var sb = new System.Text.StringBuilder();
        int done = r.Downloaded.Count;
        sb.Append(r.Canceled ? "The mirror was canceled. " : "").Append(done == 1 ? "1 file" : $"{done} files")
          .Append($" ({FormatBytes(r.Bytes)}) copied to \"{target}\".");
        var parts = new List<string>();
        if (r.New > 0) parts.Add($"{r.New} new");
        if (r.Replaced > 0) parts.Add($"{r.Replaced} replaced");
        if (r.KeptOld > 0) parts.Add($"{r.KeptOld} with the old file kept as \"(old N)\"");
        if (parts.Count > 0) sb.Append(" (").Append(string.Join(", ", parts)).Append(')');
        var left = new List<string>();
        if (r.UpToDate > 0) left.Add($"{r.UpToDate} already up to date");
        if (r.SkippedByChoice > 0) left.Add($"{r.SkippedByChoice} skipped because they exist");
        if (r.TooOld > 0) left.Add($"{r.TooOld} older than the date");
        if (left.Count > 0) sb.Append(Environment.NewLine).Append("Left alone: ").Append(string.Join(", ", left)).Append('.');
        if (r.Failed.Count > 0)
        {
            sb.Append(Environment.NewLine).Append(Environment.NewLine).Append(r.Failed.Count == 1 ? "1 file could not be copied:" : $"{r.Failed.Count} files could not be copied:");
            foreach (var (name, reason) in r.Failed.Take(10)) sb.Append(Environment.NewLine).Append("  ").Append(name).Append(": ").Append(reason);
            if (r.Failed.Count > 10) sb.Append(Environment.NewLine).Append($"  ... and {r.Failed.Count - 10} more (see Help > Open Log File).");
        }
        if (askToOpen) sb.Append(Environment.NewLine).Append(Environment.NewLine).Append("Do you want to open the folder in a new tab?");
        return sb.ToString();
    }

    private static string FormatBytes(long n) =>
        n >= 1L << 30 ? $"{n / (double)(1L << 30):0.##} GB" : n >= 1L << 20 ? $"{n / (double)(1L << 20):0.##} MB" : n >= 1024 ? $"{n / 1024.0:0.#} KB" : $"{n} bytes";
}
