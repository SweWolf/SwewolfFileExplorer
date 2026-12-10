using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.ViewModels;

namespace SwewolfFileExplorer;

public partial class MainWindow
{
    /// <summary>
    /// Files that another program made in the folder shown (the folder watcher found them): the list scrolls to show them, but never so far
    /// that a selected file leaves the screen. With the newest file at the bottom and the last file selected, the list scrolls one step for
    /// each new file until the selected file would be the top line; with the newest on top, the other way round. Nothing happens when nothing
    /// is selected, when the selected files are already out of sight (the user has scrolled away), or in the Icons view.
    /// </summary>
    private void ScrollToNewFiles(IReadOnlyList<FileItemViewModel> added)
    {
        if (added.Count == 0 || !AppSettingsStore.Current.ScrollToNewFiles || AppSettingsStore.Current.IconView) return;
        var newItems = added.ToList();

        // After the sort has placed the new items and the layout is done.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (FileListView.SelectedItems.Count == 0 || FileListView.Visibility != Visibility.Visible) return;
            if (FindScrollViewer(FileListView) is not { } scroll || !scroll.CanContentScroll || scroll.ViewportHeight < 1) return;
            scroll.UpdateLayout();

            var selected = new HashSet<object>(FileListView.SelectedItems.Cast<object>());
            var fresh = new HashSet<object>(newItems);
            int selMin = int.MaxValue, selMax = -1, newMin = int.MaxValue, newMax = -1, index = 0;
            foreach (var item in FileListView.Items)
            {
                if (selected.Contains(item)) { selMin = Math.Min(selMin, index); selMax = index; }
                if (fresh.Contains(item)) { newMin = Math.Min(newMin, index); newMax = index; }
                index++;
            }
            if (selMax < 0 || newMax < 0) return;

            int viewport = (int)Math.Floor(scroll.ViewportHeight);
            int top = (int)Math.Round(scroll.VerticalOffset);
            int bottom = top + viewport - 1;
            if (selMin < top || selMax > bottom) return;                    // the selection is not on screen: the user is looking elsewhere
            if (newMin >= top && newMax <= bottom) return;                  // the new files are on screen already

            int target = top;
            if (newMax > bottom) target = Math.Min(newMax - viewport + 1, selMin);   // new ones below: down, but the selection's top stays in
            else if (newMin < top) target = Math.Max(newMin, selMax - viewport + 1); // new ones above: up, but the selection's bottom stays in
            target = Math.Max(0, target);
            if (target != top) scroll.ScrollToVerticalOffset(target);
        }));
    }
}
