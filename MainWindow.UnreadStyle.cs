using System.IO;
using System.Windows;
using System.Windows.Controls;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer;

// Right-click the status line under the folder tree ("Status: unread"): "Show unread files with a different font style for this folder" puts
// the folder shown on the list of Tools > Settings > Tracking data. Only there while the setting is "For configured folders and for volumes
// with locally stored tracking data", and only while the folder is not covered yet (not on the list, nothing above it on the list, not on a
// drive that keeps its tracking data locally): once it is, the menu does not open. Taking a folder off the list is done in the Settings window.
public partial class MainWindow
{
    /// <summary>The real folder the item is about, or null (This PC, an archive, a playlist, a web folder, a search, a folder that is gone).</summary>
    private string? UnreadStyleFolder()
    {
        if (!VM.HasFolder || VM.InArchive || VM.InSearch) return null;
        var path = VM.CurrentPath;
        return !string.IsNullOrEmpty(path) && !WebFolder.IsWebPath(path) && Directory.Exists(path) ? path : null;
    }

    private void FolderStatus_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // No menu when no real folder is shown. Mark as read / unread hide when they would change nothing (as in the tree's menu);
        // the font style item only shows with the setting "configured folders" and while nothing covers the folder yet.
        if (UnreadStyleFolder() is not { } folder) { e.Handled = true; return; }

        var status = VM.FolderStatusText;
        var markRead = status != "Status: read";
        var markUnread = status != "Status: unread";
        var style = AppSettingsStore.Current.UnreadStyleMode == UnreadStyle.ModeConfigured
                    && !UnreadStyle.IsOnLocalDataDrive(folder)
                    && !UnreadStyle.IsInList(folder, AppSettingsStore.Current.UnreadStyleFolders);

        FolderStatusMarkReadItem.Visibility = markRead ? Visibility.Visible : Visibility.Collapsed;
        FolderStatusMarkUnreadItem.Visibility = markUnread ? Visibility.Visible : Visibility.Collapsed;
        FolderStatusUnreadStyleItem.Visibility = style ? Visibility.Visible : Visibility.Collapsed;
        FolderStatusSeparator.Visibility = style && (markRead || markUnread) ? Visibility.Visible : Visibility.Collapsed;

        if (!markRead && !markUnread && !style) e.Handled = true;   // nothing to offer
    }

    private void FolderStatusMarkRead_Click(object sender, RoutedEventArgs e)
    {
        if (UnreadStyleFolder() is { } folder) VM.MarkFolderTree(folder, read: true);
    }

    private void FolderStatusMarkUnread_Click(object sender, RoutedEventArgs e)
    {
        if (UnreadStyleFolder() is { } folder) VM.MarkFolderTree(folder, read: false);
    }

    private void FolderStatusUnreadStyle_Click(object sender, RoutedEventArgs e)
    {
        if (UnreadStyleFolder() is not { } folder) return;
        UnreadStyle.AddFolder(folder);
        VM.UnreadStyleRuleChanged();   // every tab works out again which items get the font
    }
}
