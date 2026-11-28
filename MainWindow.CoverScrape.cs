using System.IO;
using System.Windows;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.Views;

namespace SwewolfFileExplorer;

// "Scrape for Pictures": all the pictures the online sources have for a song or for the folder's album, in a window that fills while
// they arrive. The picture chosen is saved hidden beside the song (name.jpg) or in the folder (Folder.jpg).
public partial class MainWindow
{
    private bool AskYesNo(string text) =>
        MessageBox.Show(this, text, AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void PreviewScrape_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is not { } item || MediaPlayerLauncher.IsVideo(item.FullPath) || !AudioTagReader.HasTags(item.FullPath)) return;

        var queries = OnlineCovers.ScrapeQueriesForFile(item.FullPath);
        if (queries.Count == 0)
        {
            MessageBox.Show(this, "The tags of this file have no artist and title, so there is nothing to look for.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        byte[]? current = null;
        try { current = _previewSource is { File: { } f } ? File.ReadAllBytes(f) : _previewSource?.Bytes; } catch { }

        var bytes = CoverPickerWindow.Pick(this, item.DisplayName, queries, current);
        if (bytes == null) return;

        var error = OnlineCovers.SaveChosenForFile(item.FullPath, bytes, AskYesNo);
        if (error == "") return;   // the user said no
        if (error != null)
        {
            MessageBox.Show(this, "The picture could not be saved: " + error, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // A picture built into the file is the default, but the user has just chosen another one: it must win. So when the file has its
        // own picture, the saved file becomes the user's choice (a choice outranks the picture inside); otherwise a "No Preview Picture" or
        // a picture chosen earlier is cleared, and the saved file shows by itself.
        var saved = PreviewPictureFinder.SideFiles(item.FullPath).FirstOrDefault(File.Exists);
        if (saved != null && AudioTagReader.ReadCover(item.FullPath) != null)
            SetPreviewChoice(item, new LibraryStore.PreviewChoice(false, saved));
        else if (LibraryStore.GetPreviewChoice(item.FullPath) != null)
            SetPreviewChoice(item, null);
    }

    private void FolderPictureScrape_Click(object sender, RoutedEventArgs e)
    {
        var folder = VM.CurrentPath;
        if (!VM.HasFolder || VM.InArchive || !Directory.Exists(folder)) return;

        List<string> music;
        try { music = Directory.EnumerateFiles(folder).Where(AudioTagReader.HasTags).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(201).ToList(); }
        catch { return; }

        var queries = OnlineCovers.ScrapeQueriesForFolder(music);
        if (queries.Count == 0)
        {
            MessageBox.Show(this, "This folder is not one album: its music files do not all have the same artist and album tags, so there is nothing to look for. Select a song and use Scrape for Pictures on its preview instead.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var bytes = CoverPickerWindow.Pick(this, System.IO.Path.GetFileName(folder.TrimEnd('\\', '/')), queries);
        if (bytes == null) return;

        var error = OnlineCovers.SaveChosenForFolder(folder, bytes, AskYesNo);
        if (error == "") return;
        if (error != null)
        {
            MessageBox.Show(this, "The picture could not be saved: " + error, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (LibraryStore.GetFolderPicture(folder) != null) LibraryService.Queue(() => LibraryStore.SetFolderPicture(folder, null));
        RefreshFolderPictureSoon();
    }
}
