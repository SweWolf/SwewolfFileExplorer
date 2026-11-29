using System.IO;
using System.Windows;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.ViewModels;
using SwewolfFileExplorer.Views;

namespace SwewolfFileExplorer;

// "Scrape for Pictures": all the pictures the online sources have for a song or for the folder's album, in a window that fills while
// they arrive. The picture chosen is saved hidden beside the song (name.jpg) or in the folder (Folder.jpg).
public partial class MainWindow
{
    private bool AskYesNo(string text) =>
        MessageBox.Show(this, text, AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    // ── "Look Up Covers Online for This Folder" ───────────────────────────────
    // Off stops the automatic lookup for the folder and everything below it (CoverLookupSwitch, kept in the library). The item is in the
    // folder picture's menu (the folder shown) and in the tree's menu (the folder under the mouse). Checked = the lookup is on there.

    private void FolderPictureCoversOnline_Click(object sender, RoutedEventArgs e)
    {
        if (VM.HasFolder && !VM.InArchive && Directory.Exists(VM.CurrentPath)) ToggleCoverLookup(VM.CurrentPath);
    }

    private void TreeCtxCoversOnline_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode is { } node && Directory.Exists(node.FullPath)) ToggleCoverLookup(node.FullPath);
    }

    // Checked, enabled and the tooltip of the item for a folder (null = no real folder: greyed). Hidden when the master setting is off.
    private static void PrepareCoversItem(System.Windows.Controls.MenuItem item, string? folder)
    {
        const string normal = "Look up missing album covers on the internet for the music in this folder and its subfolders.\nUncheck it to stop that here. Scrape for Pictures still works.";
        if (!OnlineCovers.Enabled)
        {
            item.Visibility = Visibility.Collapsed;   // the master setting is off: nothing to switch per folder
            item.Tag = "hidden-by-master";
            return;
        }
        if (item.Tag as string == "hidden-by-master")   // the setting was turned on again meanwhile; Settings > Menus may still hide it (applied before this)
        {
            item.Tag = null;
            item.Visibility = Visibility.Visible;
        }

        var offIn = folder == null ? null : CoverLookupSwitch.OffIn(folder);
        item.IsEnabled = folder != null;
        item.IsChecked = folder != null && offIn == null;
        item.ToolTip = offIn != null && !SamePath(offIn, folder!)
            ? $"Turned off in the folder \"{offIn}\" and its subfolders.\nClick to go there and turn it on again."
            : normal;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(SharedState.Key(a), SharedState.Key(b), StringComparison.OrdinalIgnoreCase);

    private void ToggleCoverLookup(string folder)
    {
        var offIn = CoverLookupSwitch.OffIn(folder);
        if (offIn != null && !SamePath(offIn, folder))
        {
            // Off because of a folder above: it can only be turned on again there.
            var answer = ChoiceDialog.Ask(this,
                $"Looking up covers online is turned off in the folder \"{offIn}\", and that includes this folder.\n\nTo turn it on again, go to that folder.",
                new[] { "Go to That Folder", "Cancel" }, defaultIndex: 0, cancelIndex: 1);
            if (answer == 0) VM.Navigate(offIn);
            return;
        }

        CoverLookupSwitch.Set(folder, off: offIn == null);   // on: turn it off here and below; off here: turn it on again
        RefreshFolderPictureSoon();
        if (_mediaPreviewItem is { } shown) ShowThumbnail(shown);
    }

    private void PreviewScrape_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is not { } item || MediaPlayerLauncher.IsVideo(item.FullPath) || !AudioTagReader.HasTags(item.FullPath)) return;

        var queries = OnlineCovers.ScrapeQueriesForFile(item.FullPath);
        if (queries.Count == 0)
        {
            MessageBox.Show(this, "Neither the tags nor the file name (Artist - Title) give an artist and title for this file, so there is nothing to look for.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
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
