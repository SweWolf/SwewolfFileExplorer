using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Album covers from the internet for ordinary music files (mp3, flac ...) that have no picture inside them and no Folder.jpg beside them
/// (plan: D:\Dev\dev-notes\FileExplorer-online-album-covers-plan.md; the pattern is <see cref="CdDiscInfo"/>'s).
///
/// Sources, in the order of Settings > Scrapers > Album Covers (default: Cover Art Archive, iTunes, Discogs):
///   caa      MusicBrainz finds the release (an exact one when the file has a MUSICBRAINZ_ALBUMID tag, else a search by artist and album),
///            the Cover Art Archive has the picture. No key.
///   itunes   Apple's iTunes Search API (artworkUrl100 with the size changed to 1000x1000). No key.
///   discogs  Discogs' database search, only with the user's own personal token (DPAPI, like the VirusTotal key). Without a token it is skipped.
/// Only a close match of artist and album is accepted: no cover is better than a wrong cover.
///
/// How it runs: a caller asks <see cref="CoverFor"/>; a cover kept on this computer is returned at once; otherwise (setting on, not looked for
/// lately) the album is queued and one background worker looks for it, one request at a time and slowly enough for each site (MusicBrainz about
/// one a second, Apple one every 3 s). When a cover is stored <see cref="Updated"/> says which folders asked for it. Names of artist and album
/// leave the computer: that is why there is a setting (on by default, the user's choice). A folder that has a folder picture is never looked up.
/// Where it is kept (AppSettings.CoverInMusicFolder, default true): also as a hidden Folder.jpg in the music folder, but only for a folder that
/// IS one album (<c>albumFolder</c>), never over an existing picture, silently skipped when the folder cannot be written to; always in the cache.
/// Cache: %LocalAppData%\SweWolfSoftware\SwewolfFileExplorer\OnlineCovers (can be recreated, so Local): <c>&lt;hash&gt;.jpg</c> (or .png ...: the picture's real extension; the first version used .img, which is still read and renamed) is the picture,
/// <c>&lt;hash&gt;.miss</c> says "nothing found" and holds the list of sources that were tried (a miss counts for 7 days, and only while
/// the list is the same, so adding a Discogs token tries again). A failed request (offline) is tried again after 10 minutes, in memory only.
///
/// History:
///   2026-11-28  First version: Cover Art Archive, iTunes, Discogs; cache; setting and source order.
///   2026-11-28  Covers are kept with their real extension (.jpg, .png ...), not .img; old .img files are renamed when met.
///   2026-11-28  Setting "Keep the Covers": hidden Folder.jpg in the music folder (default) or only in the user account; no lookup when the folder has a picture.
/// </summary>
public static partial class OnlineCovers
{
    /// <summary>What to look for. <see cref="Various"/>: a compilation, matched by the album name only.</summary>
    /// <param name="Song">A song with no album tag: <c>Album</c> holds the song's title and the sources are asked for the song, whose cover is the album (or single) it is on.</param>
    /// <param name="Single">The song's own single: <c>Album</c> holds the song's title and only a release of the type Single (a "- Single" on iTunes, format Single on Discogs) with that title counts.</param>
    /// <param name="File">A single: the music file it was asked for; the cover is saved beside it (not part of the key).</param>
    public sealed record AlbumQuery(string Artist, string Album, string? MusicBrainzReleaseId, bool Various, bool Song = false, bool Single = false, string? File = null)
    {
        public string Key => (Single ? "single|" : Song ? "song|" : "") + FileSearch.Simplify(Various ? "" : Artist) + "|" + FileSearch.Simplify(Album);
    }

    public static readonly string[] AllSources = { "caa", "itunes", "discogs" };
    public const string DefaultOrder = "caa;itunes;discogs";
    public const string DiscogsTokenPage = "https://www.discogs.com/settings/developers";

    /// <summary>Raised on a background thread for each folder that asked for an album whose cover has just been stored.</summary>
    public static event Action<string>? Updated;

    private static readonly TimeSpan MissLasts = TimeSpan.FromDays(7);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(10);
    private const int MaxPending = 300;
    private const long MaxPictureBytes = 15 * 1024 * 1024;

    private static readonly HttpClient Http = CreateClient();
    private static readonly object Gate = new();
    // The folders that asked for an album; true = the folder IS the album (every music file in it is that album), which may get a Folder.jpg.
    private static readonly Dictionary<string, (AlbumQuery Query, Dictionary<string, bool> Folders)> Pending = new();
    private static readonly Queue<string> Order = new();
    private static readonly Dictionary<string, DateTime> NextTry = new();
    private static bool _running;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SweWolfFileExplorer/1.0 (+https://github.com/SweWolf/SweWolfFileExplorer)");
        return client;
    }

    // ── Settings ─────────────────────────────────────────────────────────────────────────────────────────────────

    public static bool Enabled => AppSettingsStore.Current.LookUpOnlineCovers;

    public static string? GetDiscogsToken()
    {
        var stored = AppSettingsStore.Current.DiscogsTokenProtected;
        if (string.IsNullOrEmpty(stored)) return null;
        try
        {
            var token = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser)).Trim();
            return token.Length == 0 ? null : token;
        }
        catch { return null; }
    }

    /// <summary>Saves the token (encrypted), or removes it when empty. The caller saves the settings.</summary>
    public static void SetDiscogsToken(string? token)
    {
        token = token?.Trim();
        AppSettingsStore.Current.DiscogsTokenProtected = string.IsNullOrEmpty(token)
            ? ""
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    }

    public static bool IsValidTokenFormat(string token) => token.Length >= 20 && token.All(char.IsAsciiLetterOrDigit);

    /// <summary>The ids in the order of <paramref name="setting"/> (unknown ones dropped, doubles dropped, missing ones added at the end).</summary>
    public static List<string> ParseOrder(string? setting)
    {
        var list = new List<string>();
        foreach (var part in (setting ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (AllSources.Contains(part, StringComparer.OrdinalIgnoreCase) && !list.Contains(part.ToLowerInvariant())) list.Add(part.ToLowerInvariant());
        foreach (var id in AllSources) if (!list.Contains(id)) list.Add(id);
        return list;
    }

    /// <summary>The sources that will really be asked, in order: Discogs only with a token.</summary>
    public static List<string> EffectiveSources()
    {
        var list = ParseOrder(AppSettingsStore.Current.CoverSourceOrder);
        if (GetDiscogsToken() == null) list.Remove("discogs");
        return list;
    }

    // ── What to look for ─────────────────────────────────────────────────────────────────────────────────────────

    private sealed record Tags(string Artist, string Album, string Title, string? ReleaseId, bool Various);

    private static Tags? ReadTags(string file)
    {
        try
        {
            using var f = TagLib.File.Create(new AudioTagReader.SharedReadFile(file), TagLib.ReadStyle.None);
            var tag = f.Tag;
            var albumArtist = (tag.AlbumArtists is { Length: > 0 } aa ? string.Join(", ", aa) : "").Trim();
            var performers  = (tag.Performers is { Length: > 0 } pf ? string.Join(", ", pf) : "").Trim();
            var artist = albumArtist.Length > 0 ? albumArtist : performers;
            bool various = artist.Equals("Various Artists", StringComparison.OrdinalIgnoreCase) || artist.Equals("Various", StringComparison.OrdinalIgnoreCase)
                           || artist.Equals("VA", StringComparison.OrdinalIgnoreCase);
            var mb = string.IsNullOrWhiteSpace(tag.MusicBrainzReleaseId) ? null : tag.MusicBrainzReleaseId.Trim();
            return new Tags(artist, (tag.Album ?? "").Trim(), (tag.Title ?? "").Trim(), mb, various);
        }
        catch { return null; }
    }

    /// <summary>
    /// What an album folder is: the artist and album most of its first music files agree on. A folder with a single music file and no album tag
    /// is searched as a single (its title as the album name). Null when nothing usable is tagged (no artist, or no album and not a single).
    /// </summary>
    public static AlbumQuery? QueryForFolder(IReadOnlyList<string> musicFiles)
    {
        if (musicFiles.Count == 0) return null;

        // One song: looked up as a song (a single).
        if (musicFiles.Count == 1)
        {
            var only = ReadTags(musicFiles[0]);
            return only == null ? null : Decide(new List<Tags> { only }, songAllowed: true);
        }

        // Several songs: the folder is an album only when EVERY file has the same album tag (the user's rule, 2026-11-28: a folder of mixed
        // songs gets no cover). A file with no album tag, or another album, ends it at once, so a mixed folder is cheap to turn down.
        // Different artists on the same album (a compilation) is fine: then the album name alone is looked for.
        if (musicFiles.Count > MaxAlbumFiles) return null;   // no album has that many songs: a music library kept in one folder
        string? album = null, artist = null;
        Tags? first = null;
        bool artistsDiffer = false;
        string? releaseId = null;
        foreach (var file in musicFiles)
        {
            var t = ReadTags(file);
            if (t == null || t.Album.Length == 0) return null;
            var a = FileSearch.Simplify(t.Album);
            if (a.Length == 0) return null;
            if (first == null) { first = t; album = a; artist = FileSearch.Simplify(t.Artist); }
            else
            {
                if (a != album) return null;
                if (FileSearch.Simplify(t.Artist) != artist) artistsDiffer = true;
            }
            releaseId ??= t.ReleaseId;
        }
        if (first == null) return null;
        bool various = first.Various || artistsDiffer;
        if (!various && first.Artist.Length == 0) return null;   // no artist to search with
        return new AlbumQuery(first.Artist, first.Album, releaseId, various);
    }

    /// <summary>A folder with more music files than this is never taken for one album.</summary>
    private const int MaxAlbumFiles = 200;

    /// <summary>The same for one music file (the preview under the list). A song with no album tag is looked up by artist and title, in any folder.</summary>
    public static AlbumQuery? QueryForFile(string file, bool alone = false)
    {
        var tags = ReadTags(file);
        return tags == null ? null : Decide(new List<Tags> { tags }, songAllowed: true);
    }

    /// <summary>
    /// The lookup of the song's own single (Settings > Scrapers > Album Covers > Covers of Singles), or null when it does not apply:
    /// 0 never; 1 for every song with an artist and a title; 2 only when the song's folder is not one album (<see cref="QueryForFolder"/> gives null).
    /// Compilations (Various Artists) are skipped: the track artist is not known here.
    /// </summary>
    public static AlbumQuery? SingleQueryFor(string file)
    {
        int mode = AppSettingsStore.Current.CoverForSingles;
        if (mode is < 1 or > 2) return null;
        var t = ReadTags(file);
        if (t == null || t.Various || t.Artist.Length == 0 || t.Title.Length == 0) return null;
        if (mode == 2)
        {
            try
            {
                var folder = Path.GetDirectoryName(file);
                if (string.IsNullOrEmpty(folder)) return null;
                var music = Directory.EnumerateFiles(folder).Where(AudioTagReader.HasTags).Take(MaxAlbumFiles + 1).ToList();
                if (music.Count > 1 && QueryForFolder(music) != null) return null;   // the folder is one album: no single for its songs
            }
            catch { return null; }
        }
        return new AlbumQuery(t.Artist, t.Title, null, false, Single: true, File: file);
    }

    /// <summary>True while the album is queued or being looked up (the caller waits for <see cref="Updated"/> instead of showing something else).</summary>
    public static bool IsPending(AlbumQuery q)
    {
        lock (Gate) return Pending.ContainsKey(q.Key);
    }

    private static AlbumQuery? Decide(List<Tags> tags, bool songAllowed)
    {
        var withAlbum = tags.Where(t => t.Album.Length > 0 && (t.Artist.Length > 0 || t.Various)).ToList();
        if (withAlbum.Count > 0)
        {
            var best = withAlbum.GroupBy(t => FileSearch.Simplify(t.Artist) + "|" + FileSearch.Simplify(t.Album)).OrderByDescending(g => g.Count()).First();
            var t0 = best.First();
            return new AlbumQuery(t0.Artist, t0.Album, best.Select(t => t.ReleaseId).FirstOrDefault(r => r != null), t0.Various);
        }
        // No album tag: a song with an artist and a title is looked up as a song (its cover is the album or single it is on). A folder picture
        // only asks this for a folder with one song; the preview of a selected song asks it in any folder. A song with no artist (Suno) is skipped.
        if (songAllowed && tags[0].Artist.Length > 0 && tags[0].Title.Length > 0 && !tags[0].Various)
            return new AlbumQuery(tags[0].Artist, tags[0].Title, tags[0].ReleaseId, false, Song: true);
        return null;
    }

    // ── The cache ────────────────────────────────────────────────────────────────────────────────────────────────

    private static string CacheFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                      "SweWolfSoftware", AppInfo.FolderName, "OnlineCovers");

    private static string Hash(string key) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key)));

    private static string MissFile(AlbumQuery q) => Path.Combine(CacheFolder, Hash(q.Key) + ".miss");

    // A kept cover is an ordinary picture file with its real extension (the user's wish, 2026-11-28: so he can look into the folder).
    // ".img" is what the first version used for every cover; such a file is still read, and renamed to its real extension when met.
    private static readonly string[] PictureExtensions = { ".jpg", ".png", ".webp", ".gif", ".bmp", ".img" };

    /// <summary>The extension a picture's bytes call for, from its first bytes (JPEG when nothing is recognized).</summary>
    private static string ExtensionFor(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length >= 4 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b.Length >= 4 && b[0] == (byte)'G' && b[1] == (byte)'I' && b[2] == (byte)'F' && b[3] == (byte)'8') return ".gif";
        if (b.Length >= 12 && b[0] == (byte)'R' && b[1] == (byte)'I' && b[2] == (byte)'F' && b[3] == (byte)'F'
            && b[8] == (byte)'W' && b[9] == (byte)'E' && b[10] == (byte)'B' && b[11] == (byte)'P') return ".webp";
        if (b.Length >= 2 && b[0] == (byte)'B' && b[1] == (byte)'M') return ".bmp";
        return ".jpg";
    }

    /// <summary>The cover kept on this computer for the album, or null. Never asks the internet.</summary>
    public static byte[]? GetCached(AlbumQuery q)
    {
        try
        {
            var hash = Hash(q.Key);
            foreach (var ext in PictureExtensions)
            {
                var file = Path.Combine(CacheFolder, hash + ext);
                if (!File.Exists(file)) continue;
                var bytes = File.ReadAllBytes(file);
                if (ext == ".img")   // a cover kept by the first version: give it its real extension now
                {
                    try
                    {
                        var proper = Path.Combine(CacheFolder, hash + ExtensionFor(bytes));
                        if (!File.Exists(proper)) File.Move(file, proper);
                    }
                    catch { /* it stays as it is and is read next time too */ }
                }
                return bytes;
            }
            return null;
        }
        catch { return null; }
    }

    private static bool RecentMiss(AlbumQuery q)
    {
        try
        {
            var file = MissFile(q);
            if (!File.Exists(file)) return false;
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > MissLasts) return false;
            return File.ReadAllText(file).Trim() == string.Join(";", EffectiveSources());   // other sources now: try again
        }
        catch { return false; }
    }

    private static void StoreMiss(AlbumQuery q)
    {
        try
        {
            Directory.CreateDirectory(CacheFolder);
            File.WriteAllText(MissFile(q), string.Join(";", EffectiveSources()));
        }
        catch { }
    }

    private static void StorePicture(AlbumQuery q, byte[] bytes)
    {
        Directory.CreateDirectory(CacheFolder);
        var hash = Hash(q.Key);
        var keep = ExtensionFor(bytes);
        var file = Path.Combine(CacheFolder, hash + keep);
        var temp = file + ".part" + Environment.ProcessId;
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, file, overwrite: true);
        foreach (var ext in PictureExtensions)   // an older copy of the same album under another extension would only confuse
            if (ext != keep) try { File.Delete(Path.Combine(CacheFolder, hash + ext)); } catch { }
        try { File.Delete(MissFile(q)); } catch { }
    }

    // ── Asking ───────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The cover for an album: from the cache at once; otherwise, when the setting is on and the album has not been looked for lately, it is
    /// queued for the background worker (<see cref="Updated"/> names <paramref name="folder"/> when it arrives) and null is returned now.
    /// </summary>
    public static byte[]? CoverFor(AlbumQuery? query, string folder, bool albumFolder = false)
    {
        if (query == null) return null;
        var cached = GetCached(query);
        if (cached != null)
        {
            if (albumFolder) SaveToFolder(folder, cached);   // kept for another folder earlier: this folder gets its own Folder.jpg too
            if (query.Single && query.File != null) SaveBesideFile(query.File, cached);   // same for a single: a hidden <song name>.jpg
            return cached;
        }
        if (!Enabled) return null;

        // A folder that has a folder picture already (or where the user chose none) is left alone: no lookup unless the user deletes it.
        // (An album folder asking here has been checked by the folder picture finder just before.)
        // (A single is not the folder's picture: the folder picture being there does not stop that lookup.)
        if (!albumFolder && !query.Single && FolderCoverFinder.HasFolderPicture(folder)) return null;

        var key = query.Key;
        lock (Gate)
        {
            if (NextTry.TryGetValue(key, out var when) && when > DateTime.UtcNow) return null;
            if (Pending.TryGetValue(key, out var existing))
            {
                existing.Folders[folder] = albumFolder || (existing.Folders.TryGetValue(folder, out var was) && was);
                return null;
            }
        }
        if (RecentMiss(query)) return null;

        lock (Gate)
        {
            if (Pending.ContainsKey(key) || Pending.Count >= MaxPending) return null;
            Pending[key] = (query, new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { [folder] = albumFolder });
            Order.Enqueue(key);
            if (_running) return null;
            _running = true;
        }
        _ = Task.Run(Work);
        return null;
    }

    private static async Task Work()
    {
        while (true)
        {
            AlbumQuery query; Dictionary<string, bool> folders; string key;
            lock (Gate)
            {
                if (Order.Count == 0) { _running = false; return; }
                key = Order.Dequeue();
                (query, folders) = Pending[key];
            }

            bool failed = false; byte[]? found = null;
            try
            {
                if (Enabled) found = await LookUpAsync(query);
            }
            catch (Exception ex)
            {
                failed = true;
                LogFiles.AppendWarning($"Online cover lookup failed for \"{query.Artist} - {query.Album}\": {ex.Message}");
            }

            try
            {
                if (found != null) StorePicture(query, found);
                else if (!failed && Enabled) StoreMiss(query);
            }
            catch (Exception ex) { LogFiles.AppendError($"Could not keep the online cover of \"{query.Artist} - {query.Album}\": {ex.Message}"); found = null; }

            string[] toTell;
            lock (Gate)
            {
                toTell = folders.Keys.ToArray();
                Pending.Remove(key);
                if (failed) NextTry[key] = DateTime.UtcNow + RetryAfterFailure;
            }
            // A single that was not found is told too: the preview waited for it and now shows the album cover instead.
            if (found != null || (query.Single && !failed))
                foreach (var folder in toTell)
                {
                    if (found != null && folders[folder]) SaveToFolder(folder, found);
                    if (found != null && query.Single && query.File != null) SaveBesideFile(query.File, found);
                    try { Updated?.Invoke(folder); } catch { }
                }
        }
    }

    /// <summary>
    /// Saves the cover as a hidden Folder.jpg (or .png ...: the real type) in the album's folder, when the setting says so (the user's wish,
    /// 2026-11-28: "in the music folder" is the default, as in TeraTool). Never replaces anything: a folder that has a folder picture is left
    /// alone. A folder that cannot be written to (no permission, read-only disc) is skipped silently: the cover stays in the user account's cache.
    /// </summary>
    /// <summary>
    /// A single's cover is saved as a hidden picture with the music file's own name and the picture's extension (<c>Song.mp3</c> gets
    /// <c>Song.jpg</c>), when the setting says "in the music folder" (the user's wish, 2026-11-28). Never when a picture for that file
    /// is there already (<see cref="PreviewPictureFinder.SideFiles"/>: <c>Song.jpg</c>, <c>Song-poster.png</c> ...), never over anything;
    /// silently skipped when the folder cannot be written to.
    /// </summary>
    private static void SaveBesideFile(string musicFile, byte[] bytes)
    {
        if (!AppSettingsStore.Current.CoverInMusicFolder) return;
        try
        {
            var folder = Path.GetDirectoryName(musicFile);
            if (string.IsNullOrEmpty(folder) || ArchiveSupport.IsInside(musicFile) || !File.Exists(musicFile)) return;
            if (PreviewPictureFinder.SideFiles(musicFile).Any(File.Exists)) return;

            var target = Path.Combine(folder, Path.GetFileNameWithoutExtension(musicFile) + ExtensionFor(bytes));
            var temp   = Path.Combine(folder, "." + Guid.NewGuid().ToString("N")[..8] + ".swewolf-part");
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, target);   // no overwrite
                File.SetAttributes(target, File.GetAttributes(target) | FileAttributes.Hidden);
            }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            LogFiles.AppendWarning($"Could not save the single's cover beside \"{musicFile}\": {ex.Message}");
        }
        catch { }
    }

    private static void SaveToFolder(string folder, byte[] bytes)
    {
        if (!AppSettingsStore.Current.CoverInMusicFolder) return;
        try
        {
            if (ArchiveSupport.IsInside(folder) || !Directory.Exists(folder)) return;
            if (FolderCoverFinder.HasFolderPicture(folder)) return;

            var target = Path.Combine(folder, "Folder" + ExtensionFor(bytes));
            var temp   = Path.Combine(folder, ".Folder." + Guid.NewGuid().ToString("N")[..8] + ".swewolf-part");
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, target);   // no overwrite: fails if the name appeared meanwhile
                File.SetAttributes(target, File.GetAttributes(target) | FileAttributes.Hidden);
            }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            LogFiles.AppendWarning($"Could not save the album cover in \"{folder}\": {ex.Message}");
        }
        catch { }
    }

    /// <summary>Asks the sources in order; the first picture wins. A network problem throws (the album is tried again later).</summary>
    private static async Task<byte[]?> LookUpAsync(AlbumQuery q)
    {
        Exception? failure = null;
        foreach (var source in EffectiveSources())
        {
            try
            {
                var bytes = source switch
                {
                    "caa"     => await FromCoverArtArchiveAsync(q),
                    "itunes"  => await FromITunesAsync(q),
                    "discogs" => await FromDiscogsAsync(q),
                    _         => null,
                };
                if (bytes != null && ThumbnailLoader.LoadBytes(bytes, 64) != null) return bytes;
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or JsonException)
            {
                failure = ex;   // this source is down or busy (MusicBrainz answers 503 when asked too often): the next one is still asked
                LogFiles.AppendWarning($"Cover source \"{source}\" failed for \"{q.Artist} - {q.Album}\": {ex.Message}");
            }
        }
        if (failure != null) throw failure;   // nothing found and a source could not answer: not a "nothing found", try again later
        return null;
    }

    // ── Matching ─────────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly System.Text.RegularExpressions.Regex Brackets = new(@"\s*[\(\[][^\)\]]*[\)\]]", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex Edition = new(@"\s+-\s+(single|ep)\s*$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static readonly System.Text.RegularExpressions.Regex SingleSuffix = new(@"\s+-\s+single\s*$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>An album name without "(Deluxe Edition)", "[Remastered]" and a trailing " - Single" / " - EP".</summary>
    private static string Core(string album)
    {
        var s = Edition.Replace(album, "");
        var noBrackets = Brackets.Replace(s, "").Trim();
        return noBrackets.Length > 0 ? noBrackets : s;
    }

    private static bool SameAlbum(string wanted, string found)
    {
        var a = FileSearch.Simplify(Core(wanted));
        var b = FileSearch.Simplify(Core(found));
        if (a.Length == 0 || b.Length == 0) return false;
        if (a == b) return true;
        var (s, l) = a.Length <= b.Length ? (a, b) : (b, a);
        return s.Length >= 5 && l.StartsWith(s, StringComparison.Ordinal) && s.Length * 10 >= l.Length * 6;
    }

    private static bool SameArtist(AlbumQuery q, string found)
    {
        if (q.Various) return true;   // a compilation: the album name has to do
        var a = FileSearch.Simplify(q.Artist);
        var b = FileSearch.Simplify(found);
        if (a.Length == 0 || b.Length == 0) return false;
        if (a == b) return true;
        var (s, l) = a.Length <= b.Length ? (a, b) : (b, a);
        return s.Length >= 3 && l.Contains(s, StringComparison.Ordinal);   // "Artist feat. Someone", "The Artist"
    }

    // ── Cover Art Archive (found through MusicBrainz) ────────────────────────────────────────────────────────────

    private static async Task<byte[]?> FromCoverArtArchiveAsync(AlbumQuery q)
    {
        if (!q.Single && q.MusicBrainzReleaseId is { Length: > 0 } mbid && Guid.TryParse(mbid, out _))
        {
            var exact = await CaaFrontAsync("release/" + mbid);
            if (exact != null) return exact;
        }

        if (q.Song || q.Single) return await FromCaaSongAsync(q);   // a single is found through the recording too: a double A-side is called "Song A / Song B"

        string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var query = $"release:\"{Esc(Core(q.Album))}\"" + (q.Various ? "" : $" AND artist:\"{Esc(q.Artist)}\"") + (q.Single ? " AND primarytype:single" : "");
        var url = "https://musicbrainz.org/ws/2/release/?fmt=json&limit=15&query=" + Uri.EscapeDataString(query);
        var json = await GetAsync(url, "musicbrainz.org", "release search", slowMs: 1100);
        if (json == null) return null;

        var candidates = new List<(string Id, string GroupId, string Date)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("releases", out var releases)) return null;
            foreach (var r in releases.EnumerateArray())
            {
                if (r.TryGetProperty("score", out var sc) && sc.TryGetInt32(out var score) && score < 85) continue;
                var title = r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                if (!SameAlbum(q.Album, title)) continue;
                if (q.Single && !(r.TryGetProperty("release-group", out var rgt) && rgt.TryGetProperty("primary-type", out var pt)
                                  && string.Equals(pt.GetString(), "Single", StringComparison.OrdinalIgnoreCase))) continue;   // an album with the song's name is no single

                var artists = new StringBuilder();
                if (r.TryGetProperty("artist-credit", out var credit))
                    foreach (var c in credit.EnumerateArray())
                    {
                        if (c.TryGetProperty("name", out var n)) artists.Append(n.GetString()).Append(' ');
                        if (c.TryGetProperty("artist", out var a) && a.TryGetProperty("name", out var an)) artists.Append(an.GetString()).Append(' ');
                    }
                if (!SameArtist(q, artists.ToString())) continue;

                var id = r.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                var group = r.TryGetProperty("release-group", out var rg) && rg.TryGetProperty("id", out var gi) ? gi.GetString() ?? "" : "";
                var date = r.TryGetProperty("date", out var d) ? d.GetString() ?? "" : "";
                if (id.Length > 0) candidates.Add((id, group, date));
            }
        }

        // The oldest pressing first (dates without a value last). A few tries only: every miss is a request.
        int requests = 0;
        foreach (var c in candidates.OrderBy(c => c.Date.Length == 0 ? "9999" : c.Date, StringComparer.Ordinal))
        {
            if (c.GroupId.Length > 0 && requests++ < 6 && await CaaFrontAsync("release-group/" + c.GroupId) is { } byGroup) return byGroup;
            if (requests++ < 6 && await CaaFrontAsync("release/" + c.Id) is { } byRelease) return byRelease;
            if (requests >= 6) break;
        }
        return null;
    }

    /// <summary>A song: MusicBrainz lists the recordings of that title by that artist and the releases each is on; the first release that has a front cover wins.</summary>
    private static async Task<byte[]?> FromCaaSongAsync(AlbumQuery q)
    {
        string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var query = $"recording:\"{Esc(Core(q.Album))}\" AND artist:\"{Esc(q.Artist)}\"" + (q.Single ? " AND primarytype:single" : "");
        var json = await GetAsync("https://musicbrainz.org/ws/2/recording/?fmt=json&limit=10&query=" + Uri.EscapeDataString(query), "musicbrainz.org", "recording search", slowMs: 1100);
        if (json == null) return null;

        var candidates = new List<(string Id, string GroupId, string Date)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("recordings", out var recordings)) return null;
            foreach (var r in recordings.EnumerateArray())
            {
                if (r.TryGetProperty("score", out var sc) && sc.TryGetInt32(out var score) && score < 90) continue;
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

                if (!r.TryGetProperty("releases", out var releases)) continue;
                foreach (var rel in releases.EnumerateArray())
                {
                    if (q.Single)
                    {
                        // Only a release of the type Single whose title holds the song's title ("Before Your Love / A Moment Like This").
                        bool isSingle = rel.TryGetProperty("release-group", out var rgs) && rgs.TryGetProperty("primary-type", out var pts)
                                        && string.Equals(pts.GetString(), "Single", StringComparison.OrdinalIgnoreCase);
                        var relTitle = rel.TryGetProperty("title", out var rt) ? rt.GetString() ?? "" : "";
                        if (!isSingle || !FileSearch.Simplify(relTitle).Contains(FileSearch.Simplify(Core(q.Album)), StringComparison.Ordinal)) continue;
                    }
                    var id = rel.TryGetProperty("id", out var i) ? i.GetString() ?? "" : "";
                    var group = rel.TryGetProperty("release-group", out var rg) && rg.TryGetProperty("id", out var gi) ? gi.GetString() ?? "" : "";
                    var date = rel.TryGetProperty("date", out var d) ? d.GetString() ?? "" : "";
                    if (id.Length > 0) candidates.Add((id, group, date));
                }
            }
        }

        int requests = 0;
        var seenGroups = new HashSet<string>();
        foreach (var c in candidates.OrderBy(c => c.Date.Length == 0 ? "9999" : c.Date, StringComparer.Ordinal))
        {
            if (requests >= 6) break;
            if (c.GroupId.Length > 0 && seenGroups.Add(c.GroupId))
            {
                requests++;
                if (await CaaFrontAsync("release-group/" + c.GroupId) is { } byGroup) return byGroup;
            }
        }
        return null;
    }

    private static Task<byte[]?> CaaFrontAsync(string what) =>
        GetBytesAsync("https://coverartarchive.org/" + what + "/front-500", "coverartarchive.org", "cover");

    // ── iTunes ───────────────────────────────────────────────────────────────────────────────────────────────────

    private static async Task<byte[]?> FromITunesAsync(AlbumQuery q)
    {
        var term = (q.Various ? "" : q.Artist + " ") + Core(q.Album);
        bool songs = q.Song || q.Single;   // a single is found as a song whose collection is called "<title> - Single"
        var url = "https://itunes.apple.com/search?media=music&entity=" + (songs ? "song" : "album") + "&limit=" + (q.Single ? 50 : 15) + "&term=" + Uri.EscapeDataString(term);
        var json = await GetAsync(url, "itunes.apple.com", "album search", slowMs: 3000);
        if (json == null) return null;

        var hits = new List<(string Art, string Date)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("results", out var results)) return null;
            foreach (var r in results.EnumerateArray())
            {
                var name   = r.TryGetProperty(songs ? "trackName" : "collectionName", out var n) ? n.GetString() ?? "" : "";   // a song: its own title, the picture is its album's
                if (q.Single && !(r.TryGetProperty("collectionName", out var cn) && SingleSuffix.IsMatch(cn.GetString() ?? ""))) continue;   // only its "- Single"
                var artist = r.TryGetProperty("artistName", out var a) ? a.GetString() ?? "" : "";
                var art    = r.TryGetProperty("artworkUrl100", out var u) ? u.GetString() ?? "" : "";
                var date   = r.TryGetProperty("releaseDate", out var d) ? d.GetString() ?? "" : "";
                if (art.Length == 0 || !SameAlbum(q.Album, name) || !SameArtist(q, artist)) continue;
                hits.Add((art, date));
            }
        }

        foreach (var hit in hits.OrderBy(h => h.Date.Length == 0 ? "9999" : h.Date, StringComparer.Ordinal).Take(2))
        {
            var big = hit.Art.Replace("/100x100bb.", "/1000x1000bb.");
            if (await GetBytesAsync(big, "mzstatic.com", "cover", slowMs: 500) is { } bytes) return bytes;
            if (big != hit.Art && await GetBytesAsync(hit.Art, "mzstatic.com", "cover", slowMs: 500) is { } small) return small;
        }
        return null;
    }

    // ── Discogs (the user's own token) ───────────────────────────────────────────────────────────────────────────

    private static async Task<byte[]?> FromDiscogsAsync(AlbumQuery q)
    {
        var token = GetDiscogsToken();
        if (token == null) return null;

        var url = "https://api.discogs.com/database/search?type=release&per_page=15&" + (q.Song ? "track=" : "release_title=") + Uri.EscapeDataString(Core(q.Album))
                  + (q.Various ? "" : "&artist=" + Uri.EscapeDataString(q.Artist)) + (q.Single ? "&format=Single" : "");
        var json = await GetAsync(url, "api.discogs.com", "release search", slowMs: 1100, authorization: "Discogs token=" + token);
        if (json == null) return null;

        var hits = new List<(string Image, string Year)>();
        using (var doc = JsonDocument.Parse(json))
        {
            if (!doc.RootElement.TryGetProperty("results", out var results)) return null;
            foreach (var r in results.EnumerateArray())
            {
                var title = r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";   // "Artist - Album"
                var image = r.TryGetProperty("cover_image", out var ci) ? ci.GetString() ?? "" : "";
                var year  = r.TryGetProperty("year", out var y) ? y.GetString() ?? "" : "";
                if (image.Length == 0 || image.Contains("spacer.gif", StringComparison.OrdinalIgnoreCase)) continue;
                var split = title.IndexOf(" - ", StringComparison.Ordinal);
                if (split <= 0) continue;
                if (!SameArtist(q, title[..split]) || (!q.Song && !SameAlbum(q.Album, title[(split + 3)..]))) continue;   // a song search: Discogs matched the track, any album of it will do
                hits.Add((image, year));
            }
        }

        foreach (var hit in hits.OrderBy(h => h.Year.Length == 0 ? "9999" : h.Year, StringComparer.Ordinal).Take(2))
            if (await GetBytesAsync(hit.Image, "i.discogs.com", "cover", slowMs: 1100, authorization: "Discogs token=" + token) is { } bytes) return bytes;
        return null;
    }

    // ── The requests ─────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, DateTime> LastCall = new();
    private static readonly SemaphoreSlim ThrottleLock = new(1, 1);

    /// <summary>Waits until at least <paramref name="gapMs"/> have passed since the last request to that site.</summary>
    private static async Task WaitTurnAsync(string host, int gapMs)
    {
        await ThrottleLock.WaitAsync();
        try
        {
            if (LastCall.TryGetValue(host, out var last))
            {
                var wait = last.AddMilliseconds(gapMs) - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait);
            }
            LastCall[host] = DateTime.UtcNow;
        }
        finally { ThrottleLock.Release(); }
    }

    private static async Task<string?> GetAsync(string url, string host, string what, int slowMs, string? authorization = null)
    {
        var bytes = await RequestAsync(url, host, what, slowMs, authorization, maxBytes: 4 * 1024 * 1024);
        return bytes == null ? null : Encoding.UTF8.GetString(bytes);
    }

    private static Task<byte[]?> GetBytesAsync(string url, string host, string what, int slowMs = 300, string? authorization = null) =>
        RequestAsync(url, host, what, slowMs, authorization, MaxPictureBytes);

    /// <summary>The bytes; null for "not found" (404 and the like). Other failures (offline, a server error, too many requests) throw.</summary>
    private static async Task<byte[]?> RequestAsync(string url, string host, string what, int gapMs, string? authorization, long maxBytes)
    {
        await WaitTurnAsync(host, gapMs);
        var started = DateTime.UtcNow;
        string answer = "failed";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (authorization != null) request.Headers.TryAddWithoutValidation("Authorization", authorization);
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            answer = ((int)response.StatusCode).ToString();
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Gone) return null;
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maxBytes) return null;

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var buffer = new MemoryStream();
            var chunk = new byte[64 * 1024];
            int read;
            while ((read = await stream.ReadAsync(chunk)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > maxBytes) return null;
            }
            return buffer.ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
        finally
        {
            LogFiles.AppendInternet($"GET\t{host}\t{what}\t{answer}\t{(DateTime.UtcNow - started).TotalMilliseconds:0} ms");
        }
    }
}
