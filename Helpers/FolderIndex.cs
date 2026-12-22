using System.Collections.Concurrent;
using System.IO;

namespace SwewolfFileExplorer.Helpers;

// FolderIndex: the folders under one or more folders, read once in the background and kept in memory (nothing is saved), for "Find Folder"
// (the little window of the tree that filters the folders as the user types). Real folders only: no packed files, no playlists.
// History:
//   2026-11-27  First version.
//   2026-12-02  Search by tag: the tags of every folder (its desktop.ini) are read in the background only when the user asks for tags
//               (StartReadingTags); TagMatcher = whole-tag match, ";" separates the tags, * and ? allowed, approximate matching optional.
//   2026-12-14  FolderQuery.AlsoByName: "Name and tags" finds a folder by its name or by one of its tags.

/// <summary>
/// One folder of the index. <see cref="Location"/> is the folder it lies in. <see cref="Hidden"/>: it is hidden, or lies inside a hidden folder.
/// <see cref="Tags"/> is filled in by <see cref="FolderIndex.StartReadingTags"/> (null = none, or not read yet).
/// </summary>
public sealed record FolderEntry(string Name, string FullPath, string Location, DateTime Created, DateTime Modified, bool Hidden)
{
    public string[]? Tags { get; set; }
    public string TagsText => Tags == null ? "" : string.Join("; ", Tags);
}

/// <summary>
/// What the user typed in the Find Folder window. Dates are whole days: "to" includes that day. A null date is open on that side.
/// <paramref name="ByTag"/>: the text is a list of tags (separated by ;) and the folder's tags are tested instead of its name.
/// <paramref name="AlsoByName"/>: with ByTag, the name is tested too and a folder is found by either.
/// </summary>
public sealed record FolderQuery(string Text, bool Approximate, SearchHidden Hidden,
                                 DateTime? ModifiedFrom, DateTime? ModifiedTo, DateTime? CreatedFrom, DateTime? CreatedTo,
                                 int SortColumn, bool Ascending, bool ByTag = false, bool AlsoByName = false);

public sealed record FolderQueryResult(List<FolderEntry> Rows, int Total);

public sealed class FolderIndex
{
    /// <summary>The index stops growing here (a very big disk): memory stays small, and the window says so.</summary>
    public const int MaxEntries = 1_000_000;

    private readonly object _gate = new();
    private readonly List<FolderEntry> _entries = new();
    private readonly CancellationTokenSource _cts = new();
    private long _lastChanged;
    private long _skipped;
    private bool _capped;

    /// <summary>New folders were added (about every 150 ms while it reads). Raised on a background thread.</summary>
    public event Action? Changed;

    /// <summary>Everything is read (or it was stopped). Raised on a background thread.</summary>
    public event Action? Finished;

    public bool Running { get; private set; }
    public bool Capped { get { lock (_gate) return _capped; } }

    /// <summary>Folders that could not be read (no access ...).</summary>
    public long Skipped => Interlocked.Read(ref _skipped);

    public int Count { get { lock (_gate) return _entries.Count; } }

    /// <summary>A copy of what has been read so far (a few milliseconds for a few hundred thousand folders).</summary>
    public FolderEntry[] Snapshot() { lock (_gate) return _entries.ToArray(); }

    public void Stop() => _cts.Cancel();

    // ── Tags ───────────────────────────────────────────────────────────────────────────────────────────

    private int _tagsStarted;
    private long _tagsDone;
    private long _tagsLastChanged;

    /// <summary>Tags were filled in for more folders (about every 150 ms while it reads). Raised on a background thread.</summary>
    public event Action? TagsChanged;

    public bool TagsRunning { get; private set; }

    /// <summary>How many folders have been looked at for tags.</summary>
    public long TagsDone => Interlocked.Read(ref _tagsDone);

    /// <summary>
    /// Reads the tags (desktop.ini) of every folder in the index, also those that are still being found. Costs one file lookup per folder,
    /// so it is only started when the user searches by tag, and only once per index.
    /// </summary>
    public void StartReadingTags()
    {
        if (Interlocked.Exchange(ref _tagsStarted, 1) == 1) return;
        TagsRunning = true;
        var ct = _cts.Token;
        Task.Run(() =>
        {
            try
            {
                int next = 0;   // entries are only ever added at the end, so a position is a safe place to continue from
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (!ct.IsCancellationRequested)
                {
                    bool running = Running;   // looked at BEFORE the count: if it was over, every folder is in the list
                    FolderEntry[] batch;
                    lock (_gate)
                    {
                        int n = Math.Min(2000, _entries.Count - next);
                        batch = n > 0 ? _entries.GetRange(next, n).ToArray() : Array.Empty<FolderEntry>();
                    }
                    if (batch.Length == 0)
                    {
                        if (!running) break;
                        Thread.Sleep(100);   // folders are still being found
                        continue;
                    }
                    next += batch.Length;

                    Parallel.ForEach(batch, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, e =>
                    {
                        e.Tags = SplitTags(FolderTagReader.Read(e.FullPath));
                        Interlocked.Increment(ref _tagsDone);
                    });

                    long now = clock.ElapsedMilliseconds;
                    if (now - _tagsLastChanged >= 150) { _tagsLastChanged = now; TagsChanged?.Invoke(); }
                }
            }
            catch { /* canceled, or a failure: what was read stays */ }
            finally { TagsRunning = false; TagsChanged?.Invoke(); }
        });
    }

    /// <summary>"a; b ;;c" becomes a, b, c (the semicolon cannot be part of a tag); null when there is nothing.</summary>
    public static string[]? SplitTags(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var tags = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tags.Length == 0 ? null : tags;
    }

    /// <summary>
    /// The tag test for what the user typed: tags separated by ";". A folder fits when <b>any</b> of the typed tags is <b>equal</b> to any tag of the
    /// folder (the whole tag, capitals ignored: "foot" does not find "football"). A typed tag with * or ? is a pattern for the whole tag
    /// ("foot*" finds football). Approximate matching compares the way <see cref="FileSearch.SimplifyForSearch"/> does (also around wildcards).
    /// An empty text fits every folder.
    /// </summary>
    public static Func<string[]?, bool> TagMatcher(string text, bool approximate)
    {
        var tests = text.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).Select(w => OneTag(w, approximate)).ToList();
        if (tests.Count == 0) return _ => true;
        return tags =>
        {
            if (tags == null) return false;
            foreach (var test in tests)
                foreach (var tag in tags)
                    if (test(tag)) return true;
            return false;
        };
    }

    private static Func<string, bool> OneTag(string wanted, bool approximate)
    {
        bool wild = wanted.IndexOfAny(new[] { '*', '?' }) >= 0;
        if (!wild)
        {
            if (!approximate) return tag => string.Equals(tag, wanted, StringComparison.OrdinalIgnoreCase);
            var simple = FileSearch.SimplifyForSearch(wanted);
            return tag => simple.Length > 0 && FileSearch.SimplifyForSearch(tag) == simple;
        }

        var pattern = new System.Text.StringBuilder("^");
        var literal = new System.Text.StringBuilder();
        void Flush()
        {
            if (literal.Length == 0) return;
            pattern.Append(System.Text.RegularExpressions.Regex.Escape(approximate ? FileSearch.SimplifyForSearch(literal.ToString()) : literal.ToString()));
            literal.Clear();
        }
        foreach (var ch in wanted)
        {
            if (ch == '*') { Flush(); pattern.Append(".*"); }
            else if (ch == '?') { Flush(); pattern.Append('.'); }
            else literal.Append(ch);
        }
        Flush();
        pattern.Append('$');
        var options = System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled;
        if (!approximate) options |= System.Text.RegularExpressions.RegexOptions.IgnoreCase;
        var regex = new System.Text.RegularExpressions.Regex(pattern.ToString(), options);
        return approximate ? tag => regex.IsMatch(FileSearch.SimplifyForSearch(tag)) : tag => regex.IsMatch(tag);
    }

    /// <summary>
    /// Starts reading the folders below <paramref name="roots"/> (the roots themselves are not in the index). <paramref name="excluded"/> is a list as
    /// <see cref="FileSearch.ParseExcluded"/> makes it: a full path (that folder and everything below it) or a plain name (any folder with that name).
    /// </summary>
    public void Start(IEnumerable<string> roots, IEnumerable<string> excluded)
    {
        Running = true;
        var ct = _cts.Token;
        var rootList = roots.ToList();
        var excludedList = excluded.ToList();
        Task.Run(() =>
        {
            try { Walk(rootList, excludedList, ct); }
            catch { /* a failure ends the reading; what was found stays */ }
            finally { Running = false; Changed?.Invoke(); Finished?.Invoke(); }
        });
    }

    private static bool IsPathEntry(string s) => s.IndexOfAny(new[] { '\\', '/', ':' }) >= 0;

    private static bool IsLink(FileSystemInfo e)
    {
        if ((e.Attributes & FileAttributes.ReparsePoint) == 0) return false;
        try { return e.LinkTarget != null; }
        catch { return true; }
    }

    private void Walk(List<string> roots, List<string> excluded, CancellationToken ct)
    {
        var excludedNames = new HashSet<string>(excluded.Where(x => !IsPathEntry(x)), StringComparer.OrdinalIgnoreCase);
        var excludedPaths = new HashSet<string>(excluded.Where(IsPathEntry).Select(x => x.Replace('/', '\\').TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);

        var queue = new ConcurrentQueue<(string Dir, bool Hidden)>();
        foreach (var r in roots) queue.Enqueue((r, false));
        long outstanding = roots.Count;
        bool capped = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = 0,   // the default skips Hidden and System: the hidden choice is the user's
            RecurseSubdirectories = false,
            ReturnSpecialDirectories = false,
        };

        void Worker()
        {
            var found = new List<FolderEntry>();
            while (!ct.IsCancellationRequested && !Volatile.Read(ref capped))
            {
                if (!queue.TryDequeue(out var item))
                {
                    if (Interlocked.Read(ref outstanding) == 0) return;
                    Thread.Sleep(2);   // other workers are still reading folders that may hold more
                    continue;
                }

                found.Clear();
                try
                {
                    foreach (var d in new DirectoryInfo(item.Dir).EnumerateDirectories("*", options))
                    {
                        if (ct.IsCancellationRequested) break;
                        if (excludedNames.Contains(d.Name) || excludedPaths.Contains(d.FullName.TrimEnd('\\'))) continue;

                        bool hidden = item.Hidden || HiddenItems.IsHiddenByAttributes(d.Attributes);
                        found.Add(new FolderEntry(d.Name, d.FullName, item.Dir, d.CreationTime, d.LastWriteTime, hidden));
                        if (!IsLink(d))
                        {
                            Interlocked.Increment(ref outstanding);
                            queue.Enqueue((d.FullName, hidden));
                        }
                    }
                }
                catch { Interlocked.Increment(ref _skipped); }
                finally { Interlocked.Decrement(ref outstanding); }

                if (found.Count > 0)
                {
                    lock (_gate)
                    {
                        _entries.AddRange(found);
                        if (_entries.Count >= MaxEntries) { _capped = true; Volatile.Write(ref capped, true); }
                    }
                }

                long now = clock.ElapsedMilliseconds;
                long last = Interlocked.Read(ref _lastChanged);
                if (now - last >= 150 && Interlocked.CompareExchange(ref _lastChanged, now, last) == last) Changed?.Invoke();
            }
        }

        int threads = Math.Clamp(Environment.ProcessorCount, 2, 4);
        Task.WaitAll(Enumerable.Range(0, threads).Select(_ => Task.Factory.StartNew(Worker, TaskCreationOptions.LongRunning)).ToArray());
    }

    /// <summary>
    /// The folders of <paramref name="all"/> that fit the query, sorted, and how many fit in all; at most <paramref name="cap"/> rows are returned.
    /// The name test is the one of the Search window (<see cref="FileSearch.NameMatcher"/>: words, "phrases", * and ?, OR).
    /// </summary>
    public static FolderQueryResult Query(FolderEntry[] all, FolderQuery q, int cap, CancellationToken ct)
    {
        var matches = FileSearch.NameMatcher(q.Text, q.Approximate, approximateWildcards: true);   // lisato* = starts with, also when approximate
        var tagMatches = q.ByTag ? TagMatcher(q.Text, q.Approximate) : null;
        var found = new List<FolderEntry>();
        foreach (var e in all)
        {
            if (ct.IsCancellationRequested) break;
            if (q.Hidden == SearchHidden.VisibleOnly && e.Hidden) continue;
            if (q.Hidden == SearchHidden.HiddenOnly && !e.Hidden) continue;
            if (!DateFits(e.Modified, q.ModifiedFrom, q.ModifiedTo) || !DateFits(e.Created, q.CreatedFrom, q.CreatedTo)) continue;
            if (tagMatches != null ? !(tagMatches(e.Tags) || (q.AlsoByName && matches(e.Name, true))) : !matches(e.Name, true)) continue;
            found.Add(e);
        }

        Comparison<FolderEntry> compare = q.SortColumn switch
        {
            1 => (a, b) => string.Compare(a.Location, b.Location, StringComparison.CurrentCultureIgnoreCase),
            2 => (a, b) => a.Created.CompareTo(b.Created),
            3 => (a, b) => a.Modified.CompareTo(b.Modified),
            _ => (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase),
        };
        // Equal values keep a steady order: the name, then the place.
        int Then(FolderEntry a, FolderEntry b)
        {
            int r = compare(a, b);
            if (r == 0) r = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            if (r == 0) r = string.Compare(a.Location, b.Location, StringComparison.CurrentCultureIgnoreCase);
            return q.Ascending ? r : -r;
        }
        found.Sort(Then);

        int total = found.Count;
        if (total > cap) found.RemoveRange(cap, total - cap);
        return new FolderQueryResult(found, total);
    }

    private static bool DateFits(DateTime t, DateTime? from, DateTime? to)
    {
        if (from != null && t < from.Value.Date) return false;
        if (to != null && t >= to.Value.Date.AddDays(1)) return false;
        return true;
    }
}
