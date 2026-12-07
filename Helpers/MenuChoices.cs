using System.Windows;
using System.Windows.Controls;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// Which items of the right-click menus of the file list and of the folder tree the user wants to see (Tools > Settings > Menus).
/// Everything is shown unless the user turned it off; what is stored is the list of items that are hidden (<see cref="AppSettings.HiddenListMenuItems"/>
/// / <see cref="AppSettings.HiddenTreeMenuItems"/>, the <see cref="Choice.Key"/>s joined with ";").
///
/// The items that make a menu usable are not in the lists and are always shown: Open, Cut, Copy, Paste, Delete, Rename, Properties and
/// More Options. The three terminal items have their own group in Settings (Terminal Menu). Items that belong together are one choice
/// (Set as Tree Root and Reset Tree Root; Mark as Read and Mark as Unread; Rating and Expectation). Items that only show for a CD
/// drive (Eject, Look Up This Disc Again) are not offered either.
/// Items are found by their header text, so the lists below must follow the headers of MainWindow.xaml.
/// </summary>
public static class MenuChoices
{
    public sealed record Choice(string Key, params string[] Headers);

    public static readonly Choice[] List =
    {
        new("Edit", "Edit"),
        new("Edit with SweWolf Media Player", "Edit with SweWolf Media Player"),
        new("Open with...", "Open with..."),
        new("Open in new tab", "Open in new tab"),
        new("Open in Windows Explorer", "Open in Windows Explorer"),
        new("Send to", "Send to"),
        new("Mount disc image / eject disc image", "Mount disc image", "Eject disc image"),
        new("Add to Bookmarks", "Add to Bookmarks"),
        new("Convert audio file", "Convert audio file"),
        new("Make a video from audio file", "Make a video from audio file"),
        new("Merge media files", "Merge media files"),
        new("Split media file", "Split media file"),
        new("Send to VirusTotal", "Send to VirusTotal"),
        new("Copy as path", "Copy as path"),
        new("Move/Copy to folder...", "Move/Copy to folder..."),
        new("Create shortcut...", "Create shortcut..."),
        new("Create playlist...", "Create playlist..."),
        new("Mirror to folder...", "Mirror to folder..."),
        new("Rename all selected music files and video files using smart rename", "Rename all selected music files and video files using smart rename"),
        new("Hide / unhide", "Hide", "Unhide"),
        new("Mark as read / mark as unread", "Mark as read", "Mark as unread"),
        new("Jump to last opened file", "Jump to last opened file"),
        new("Rating... / expectation...", "Rating...", "Expectation..."),
        new("New folder", "New folder"),
        new("New text document...", "New text document..."),
        new("New file from clipboard", "New file from clipboard"),
        new("File Info Viewer", "File Info Viewer"),
    };

    public static readonly Choice[] Tree =
    {
        new("Open in new tab", "Open in new tab"),
        new("Search for folders", "Search for folders"),
        new("Open in Windows Explorer", "Open in Windows Explorer"),
        new("Send to", "Send to"),
        new("Add to Bookmarks", "Add to Bookmarks"),
        new("Set as tree root / reset tree root", "Set as tree root", "Reset tree root"),
        new("Send to VirusTotal", "Send to VirusTotal"),
        new("Copy as path", "Copy as path"),
        new("Move/Copy to folder...", "Move/Copy to folder..."),
        new("Create shortcut...", "Create shortcut..."),
        new("Create playlist...", "Create playlist..."),
        new("Mirror to folder...", "Mirror to folder..."),
        new("Mark as read / mark as unread", "Mark as read", "Mark as unread"),
        new("Jump to last opened file", "Jump to last opened file"),
        new("Rating... / expectation...", "Rating...", "Expectation..."),
        new("Set tags...", "Set tags..."),
        new("Look up covers online for this folder", "Look up covers online for this folder"),
        new("New folder", "New folder"),
        new("New text document...", "New text document..."),
        new("New file from clipboard", "New file from clipboard"),
        new("File Info Viewer", "File Info Viewer"),
    };

    public static HashSet<string> Parse(string? stored) =>
        new((stored ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase);

    public static string Join(IEnumerable<string> keys) => string.Join(";", keys);

    /// <summary>Gives back the items that <see cref="Apply"/> hid last time (call when the menu opens, before the code that sets each item's visibility).</summary>
    public static void Restore(HashSet<UIElement> hiddenBefore)
    {
        foreach (var item in hiddenBefore) item.Visibility = Visibility.Visible;
        hiddenBefore.Clear();
    }

    /// <summary>Hides the items the user turned off. Call after the code that decides what fits this time, then tidy the separators.</summary>
    public static void Apply(ContextMenu menu, Choice[] choices, string? hiddenSetting, HashSet<UIElement> hiddenNow)
    {
        var hidden = Parse(hiddenSetting);
        if (hidden.Count == 0) return;

        var headers = new HashSet<string>(choices.Where(c => hidden.Contains(c.Key)).SelectMany(c => c.Headers), StringComparer.OrdinalIgnoreCase);
        foreach (var mi in menu.Items.OfType<MenuItem>())
        {
            if (mi.Header is string h && headers.Contains(h) && mi.Visibility == Visibility.Visible)
            {
                mi.Visibility = Visibility.Collapsed;
                hiddenNow.Add(mi);
            }
        }
    }
}
