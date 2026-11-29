using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// "Scrape for Pictures" (2026-11-28, asked by the user): instead of the one close match that <see cref="OnlineCovers"/> keeps, every source
/// is asked for all the pictures it has that fit the artist and album (or the song's single), and each one is handed over as soon as it is
/// downloaded (<see cref="ScrapeAsync"/>), so a window can show them while more are coming. The user chooses one; it is saved as a hidden
/// picture beside the song (<see cref="SaveChosenForFile"/>) or as the folder's Folder picture (<see cref="SaveChosenForFolder"/>).
/// Uses the same sources, the same order, the same Discogs token and the same politeness delays as the quiet lookup. Nothing is cached.
/// </summary>
public static partial class OnlineCovers
{
    /// <summary>A picture a source offered. Kind is "Single", "Album" or "Song".</summary>
    public sealed record CoverCandidate(string Source, string Title, string Kind, byte[] Bytes, int Width, int Height);

    private const int MaxPerSourceAndQuery = 10;

    /// <summary>What to ask for a song: its own single (when artist and title are known) and its album (or the song itself when it has no album).</summary>
    public static List<AlbumQuery> ScrapeQueriesForFile(string file)
    {
        var list = new List<AlbumQuery>();
        var t = ReadTags(file);
        if (t == null) return list;

        // The tags win. What they lack (the user's wish, 2026-11-28: a file named "Artist - Title.mp3" with no tags) is taken from the file name.
        // This is only for the user's own Scrape for Pictures, where every picture is seen before one is chosen: the quiet lookup never guesses.
        var (nameArtist, nameTitle) = ArtistAndTitleFromFileName(file);
        var artist = t.Artist.Length > 0 && !t.Various ? t.Artist : nameArtist ?? t.Artist;   // a compilation's album artist is no help for one song
        var title  = t.Title.Length > 0 ? t.Title : nameTitle ?? "";
        bool various = t.Various && nameArtist == null;

        if (!various && artist.Length > 0 && title.Length > 0) list.Add(new AlbumQuery(artist, title, null, false, Single: true, File: file));

        var album = QueryForFile(file);
        if (album == null && !various && artist.Length > 0 && title.Length > 0)
            album = new AlbumQuery(artist, title, null, false, Song: true);   // no album tag and no usable tags: the song itself, by what the name says
        if (album != null && album.Key != list.FirstOrDefault()?.Key) list.Add(album);
        return list;
    }

    // A track number in front of the name ("01", "1.", "Track 05"): that is not an artist.
    private static readonly System.Text.RegularExpressions.Regex TrackNumber =
        new(@"^(track\s*)?\d{1,3}[\.\)]?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// The artist and the title a file name says, for "Artist - Title.mp3": the name is split at the first " - " (a dash with a space on each
    /// side). "01 - Artist - Title" is read as Artist and Title; "01 - Title" has no artist. A dash with no spaces (a hyphenated name such as
    /// "e-type"), underscores and names with no " - " give nothing. Both are null when nothing usable is found.
    /// </summary>
    public static (string? Artist, string? Title) ArtistAndTitleFromFileName(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file).Trim();
        for (int round = 0; round < 2; round++)
        {
            int i = name.IndexOf(" - ", StringComparison.Ordinal);
            if (i <= 0) return (null, null);

            var left = name[..i].Trim();
            var right = name[(i + 3)..].Trim();
            if (left.Length == 0 || right.Length == 0) return (null, null);

            if (TrackNumber.IsMatch(left)) { name = right; continue; }   // "01 - Artist - Title": look at what comes after the number
            return (left, right);
        }
        return (null, null);
    }

    /// <summary>What to ask for a folder: its album (empty when the folder is not one album).</summary>
    public static List<AlbumQuery> ScrapeQueriesForFolder(IReadOnlyList<string> musicFiles)
    {
        var q = QueryForFolder(musicFiles);
        return q == null ? new List<AlbumQuery>() : new List<AlbumQuery> { q };
    }

    /// <summary>Asks every source for pictures; found is called (on a background thread) for each new picture, status says what is being asked.</summary>
    public static async Task<List<string>> ScrapeAsync(IReadOnlyList<AlbumQuery> queries, Action<CoverCandidate> found, Action<string> status, CancellationToken ct)
    {
        var failures = new List<string>();
        var seen = new HashSet<string>();
        foreach (var q in queries)
        {
            string kind = q.Single ? "Single" : q.Song ? "Song" : "Album";
            foreach (var source in EffectiveSources())
            {
                if (ct.IsCancellationRequested) return failures;
                string name = source switch { "caa" => "Cover Art Archive", "itunes" => "iTunes", "discogs" => "Discogs", _ => source };
                status($"Looking for the {kind.ToLowerInvariant()} at {name}...");

                void Emit(string title, byte[] bytes)
                {
                    if (ct.IsCancellationRequested || bytes.Length == 0) return;
                    var hash = Convert.ToHexString(SHA1.HashData(bytes));
                    if (!seen.Add(hash)) return;
                    int w = 0, h = 0;
                    try
                    {
                        var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(new MemoryStream(bytes),
                            System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
                        w = frame.PixelWidth; h = frame.PixelHeight;
                    }
                    catch { }
                    found(new CoverCandidate(name, title, kind, bytes, w, h));
                }

                // A busy server (MusicBrainz answers 503 when asked too often) is asked again after a pause, up to three times.
                for (int attempt = 1; attempt <= 3 && !ct.IsCancellationRequested; attempt++)
                {
                    try
                    {
                        switch (source)
                        {
                            case "caa":     await ScrapeCaaAsync(q, Emit, ct); break;
                            case "itunes":  await ScrapeITunesAsync(q, Emit, ct); break;
                            case "discogs": await ScrapeDiscogsAsync(q, Emit, ct); break;
                        }
                        break;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or JsonException)
                    {
                        LogFiles.AppendWarning($"Cover scrape: {name} failed for \"{q.Artist} - {q.Album}\" (try {attempt}): {ex.Message}");
                        if (attempt == 3)
                        {
                            failures.Add($"{name} did not answer for the {kind.ToLowerInvariant()}");
                            break;
                        }
                        status($"{name} is busy, trying again in a few seconds...");
                        try { await Task.Delay(5000, ct); } catch (OperationCanceledException) { return failures; }
                    }
                }
            }
        }
        return failures;
    }

    private static async Task ScrapeCaaAsync(AlbumQuery q, Action<string, byte[]> emit, CancellationToken ct)
    {
        if (!q.Single && q.MusicBrainzReleaseId is { Length: > 0 } mbid && Guid.TryParse(mbid, out _)
            && await CaaFrontAsync("release/" + mbid) is { } exact)
            emit(q.Album, exact);

        string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        bool recordings = q.Song || q.Single;
        var query = recordings
            ? $"recording:\"{Esc(Core(q.Album))}\" AND artist:\"{Esc(q.Artist)}\"" + (q.Single ? " AND primarytype:single" : "")
            : $"release:\"{Esc(Core(q.Album))}\"" + (q.Various ? "" : $" AND artist:\"{Esc(q.Artist)}\"");
        var url = "https://musicbrainz.org/ws/2/" + (recordings ? "recording" : "release") + "/?fmt=json&limit=" + (recordings ? 15 : 20) + "&query=" + Uri.EscapeDataString(query);
        var json = await GetAsync(url, "musicbrainz.org", "scrape search", slowMs: 1100);
        if (json == null) return;

        var found = new List<(string Title, string Group, string Id, string Date)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty(recordings ? "recordings" : "releases", out var items)) return;
            foreach (var r in items.EnumerateArray())
            {
                if (r.TryGetProperty("score", out var sc) && sc.TryGetInt32(out var score) && score < 80) continue;
                var title = r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                if (!SameAlbum(q.Album, title)) continue;

                var artists = new StringBuilder();
                if (r.TryGetProperty("artist-credit", out var credit))
                    foreach (var c in credit.EnumerateArray())
                    {
                        if (c.TryGetProperty("name", out var n)) artists.Append(n.GetString()).Append(' ');
                        if (c.TryGetProperty("artist", out var a) && a.TryGetProperty("name", out var an)) artists.Append(an.GetString()).Append(' ');
                    }
                if (!SameArtist(q, artists.ToString())) continue;

                var releases = recordings
                    ? (r.TryGetProperty("releases", out var rels) ? rels.EnumerateArray().ToList() : new List<JsonElement>())
                    : new List<JsonElement> { r };
                foreach (var rel in releases)
                {
                    var relTitle = rel.TryGetProperty("title", out var rt) ? rt.GetString() ?? "" : "";
                    if (q.Single)
                    {
                        bool isSingle = rel.TryGetProperty("release-group", out var rgs) && rgs.TryGetProperty("primary-type", out var pts)
                                        && string.Equals(pts.GetString(), "Single", StringComparison.OrdinalIgnoreCase);
                        if (!isSingle || !FileSearch.Simplify(relTitle).Contains(FileSearch.Simplify(Core(q.Album)), StringComparison.Ordinal)) continue;
                    }
                    var id    = rel.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                    var group = rel.TryGetProperty("release-group", out var rg) && rg.TryGetProperty("id", out var gi) ? gi.GetString() ?? "" : "";
                    var date  = rel.TryGetProperty("date", out var d) ? d.GetString() ?? "" : "";
                    if (id.Length > 0) found.Add((relTitle.Length > 0 ? relTitle : title, group, id, date));
                }
            }
        }

        var seenGroups = new HashSet<string>();
        int count = 0;
        foreach (var c in found.OrderBy(c => c.Date.Length == 0 ? "9999" : c.Date, StringComparer.Ordinal))
        {
            if (ct.IsCancellationRequested || count >= MaxPerSourceAndQuery) break;
            if (!seenGroups.Add(c.Group.Length > 0 ? c.Group : c.Id)) continue;
            count++;
            byte[]? bytes = c.Group.Length > 0 ? await CaaFrontAsync("release-group/" + c.Group) : null;
            bytes ??= await CaaFrontAsync("release/" + c.Id);
            if (bytes != null) emit((c.Date.Length >= 4 ? c.Date[..4] + "  " : "") + c.Title, bytes);
        }
    }

    private static async Task ScrapeITunesAsync(AlbumQuery q, Action<string, byte[]> emit, CancellationToken ct)
    {
        bool songs = q.Song || q.Single;
        var term = (q.Various ? "" : q.Artist + " ") + Core(q.Album);
        var url = "https://itunes.apple.com/search?media=music&entity=" + (songs ? "song" : "album") + "&limit=50&term=" + Uri.EscapeDataString(term);
        var json = await GetAsync(url, "itunes.apple.com", "scrape search", slowMs: 3000);
        if (json == null) return;

        var hits = new List<(string Art, string Title, string Date)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("results", out var results)) return;
            foreach (var r in results.EnumerateArray())
            {
                var name       = r.TryGetProperty(songs ? "trackName" : "collectionName", out var n) ? n.GetString() ?? "" : "";
                var collection = r.TryGetProperty("collectionName", out var cn) ? cn.GetString() ?? "" : "";
                var artist     = r.TryGetProperty("artistName", out var a) ? a.GetString() ?? "" : "";
                var art        = r.TryGetProperty("artworkUrl100", out var u) ? u.GetString() ?? "" : "";
                var date       = r.TryGetProperty("releaseDate", out var d) ? d.GetString() ?? "" : "";
                if (art.Length == 0 || !SameAlbum(q.Album, name) || !SameArtist(q, artist)) continue;
                if (q.Single && !SingleSuffix.IsMatch(collection)) continue;
                hits.Add((art, collection.Length > 0 ? collection : name, date));
            }
        }

        var seenArt = new HashSet<string>();
        int count = 0;
        foreach (var hit in hits.OrderBy(h => h.Date.Length == 0 ? "9999" : h.Date, StringComparer.Ordinal))
        {
            if (ct.IsCancellationRequested || count >= MaxPerSourceAndQuery) break;
            var big = hit.Art.Replace("/100x100bb.", "/1000x1000bb.");
            if (!seenArt.Add(big)) continue;
            count++;
            var bytes = await GetBytesAsync(big, "mzstatic.com", "cover", slowMs: 500);
            if (bytes == null && big != hit.Art) bytes = await GetBytesAsync(hit.Art, "mzstatic.com", "cover", slowMs: 500);
            if (bytes != null) emit((hit.Date.Length >= 4 ? hit.Date[..4] + "  " : "") + hit.Title, bytes);
        }
    }

    private static async Task ScrapeDiscogsAsync(AlbumQuery q, Action<string, byte[]> emit, CancellationToken ct)
    {
        var token = GetDiscogsToken();
        if (token == null) return;

        var url = "https://api.discogs.com/database/search?type=release&per_page=20&" + (q.Song ? "track=" : "release_title=") + Uri.EscapeDataString(Core(q.Album))
                  + (q.Various ? "" : "&artist=" + Uri.EscapeDataString(q.Artist)) + (q.Single ? "&format=Single" : "");
        var json = await GetAsync(url, "api.discogs.com", "scrape search", slowMs: 1100, authorization: "Discogs token=" + token);
        if (json == null) return;

        var hits = new List<(string Image, string Title, string Year)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("results", out var results)) return;
            foreach (var r in results.EnumerateArray())
            {
                var title = r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                var image = r.TryGetProperty("cover_image", out var ci) ? ci.GetString() ?? "" : "";
                var year  = r.TryGetProperty("year", out var y) ? y.GetString() ?? "" : "";
                if (image.Length == 0 || image.Contains("spacer.gif", StringComparison.OrdinalIgnoreCase)) continue;
                var split = title.IndexOf(" - ", StringComparison.Ordinal);
                if (split <= 0) continue;
                if (!SameArtist(q, title[..split]) || (!q.Song && !SameAlbum(q.Album, title[(split + 3)..]))) continue;
                hits.Add((image, title, year));
            }
        }

        int count = 0;
        foreach (var hit in hits.OrderBy(h => h.Year.Length == 0 ? "9999" : h.Year, StringComparer.Ordinal))
        {
            if (ct.IsCancellationRequested || count >= MaxPerSourceAndQuery) break;
            count++;
            if (await GetBytesAsync(hit.Image, "i.discogs.com", "cover", slowMs: 1100, authorization: "Discogs token=" + token) is { } bytes)
                emit((hit.Year.Length > 0 ? hit.Year + "  " : "") + hit.Title, bytes);
        }
    }

    // ── Saving the chosen picture ────────────────────────────────────────────────────────────────────────────────

    /// <summary>Tells the program that the pictures of a folder changed (the preview and the folder picture are looked for again).</summary>
    public static void NotifyChanged(string folder)
    {
        try { Updated?.Invoke(folder); } catch { }
    }

    private static void SendToBin(string file) =>
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

    private static void WriteHidden(string target, byte[] bytes)
    {
        var temp = Path.Combine(Path.GetDirectoryName(target)!, "." + Guid.NewGuid().ToString("N")[..8] + ".swewolf-part");
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, target);
            File.SetAttributes(target, File.GetAttributes(target) | FileAttributes.Hidden);
        }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }

    /// <summary>
    /// Saves the chosen picture as the hidden "song name.jpg" (or the real extension) beside the music file; a picture that is there
    /// already is replaced (to the Recycle Bin) after confirm says yes. With "Keep the Covers" set to the user account the question is
    /// asked whether to write into the music folder anyway. Returns null when done, "" when the user said no, else an error text.
    /// </summary>
    public static string? SaveChosenForFile(string musicFile, byte[] bytes, Func<string, bool> confirm)
    {
        try
        {
            var folder = Path.GetDirectoryName(musicFile);
            if (string.IsNullOrEmpty(folder) || !File.Exists(musicFile)) return "The file is not there any more.";
            if (!AppSettingsStore.Current.CoverInMusicFolder
                && !confirm("Keep the Covers is set to In My User Account, so nothing is written into the folders of audio files. Do you want to save this picture next to the audio file anyway?"))
                return "";

            var existing = PreviewPictureFinder.SideFiles(musicFile).Where(File.Exists).ToList();
            if (existing.Count > 0 && !confirm("A picture for this file exists already. Do you want to replace it? The old one goes to the Recycle Bin."))
                return "";
            foreach (var f in existing) SendToBin(f);

            WriteHidden(Path.Combine(folder, Path.GetFileNameWithoutExtension(musicFile) + ExtensionFor(bytes)), bytes);
            NotifyChanged(folder);
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    /// <summary>The same for a folder: a hidden "Folder.jpg" (or the real extension); other Folder pictures there are replaced.</summary>
    public static string? SaveChosenForFolder(string folder, byte[] bytes, Func<string, bool> confirm)
    {
        try
        {
            if (!Directory.Exists(folder)) return "The folder is not there any more.";
            if (!AppSettingsStore.Current.CoverInMusicFolder
                && !confirm("Keep the Covers is set to In My User Account, so nothing is written into the folders of audio files. Do you want to save this picture in the folder anyway?"))
                return "";

            var existing = Directory.EnumerateFiles(folder).Where(f => ThumbnailLoader.IsImage(f)
                && Path.GetFileNameWithoutExtension(f).Equals("Folder", StringComparison.OrdinalIgnoreCase)).ToList();
            if (existing.Count > 0 && !confirm("A Folder picture exists already. Do you want to replace it? The old one goes to the Recycle Bin."))
                return "";
            foreach (var f in existing) SendToBin(f);

            WriteHidden(Path.Combine(folder, "Folder" + ExtensionFor(bytes)), bytes);
            NotifyChanged(folder);
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }
}
