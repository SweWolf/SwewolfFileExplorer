using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SwewolfFileExplorer;

/// <summary>
/// The width of the address bar (2026-11-03, asked by the user): 40 % wider than the old 456 px, and when the window gets narrower it is
/// the address bar that shrinks first, down to a minimum; only below that do the toolbar buttons go to the overflow arrow. A toolbar
/// cannot give one item "the rest of the room", so the width is worked out here from the room the other items need.
/// </summary>
public partial class MainWindow
{
    private const double AddressBarWidth    = 638;   // 456 x 1.4
    private const double AddressBarMinWidth = 150;

    private void MainToolBarTray_SizeChanged(object sender, SizeChangedEventArgs e) => FitAddressBar();

    /// <summary>Gives the address bar the room that is left in the toolbar after the other items, at most <see cref="AddressBarWidth"/>.</summary>
    internal void FitAddressBar()
    {
        if (MainToolBar == null || AddressFrame == null || !IsLoaded) return;

        // What the other items need at their natural size (measured, so an item that is in the overflow panel counts too).
        // The "show the folder tree" button counts as there even while it is hidden: its room is given to the address bar then, so the items to
        // the right of the address bar stay where they are when F8 hides and shows the tree (2026-12-15, asked by the user).
        double others = 0;
        foreach (var item in MainToolBar.Items)
        {
            if (item is not FrameworkElement fe || ReferenceEquals(fe, AddressFrame)) continue;
            if (ReferenceEquals(fe, ShowTreeButton) && fe.Visibility != Visibility.Visible) continue;
            fe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            others += fe.DesiredSize.Width;
        }
        double treeButton = ShowTreeButtonWidth();
        bool buttonHidden = ShowTreeButton.Visibility != Visibility.Visible;
        if (buttonHidden) others += treeButton;

        double frame = AddressFrame.Margin.Left + AddressFrame.Margin.Right
                       + AddressFrame.BorderThickness.Left + AddressFrame.BorderThickness.Right
                       + AddressFrame.Padding.Left + AddressFrame.Padding.Right;
        double chrome = ToolBarChrome();

        double width = MainToolBarTray.ActualWidth - others - frame - chrome;
        bool roomForExtra = width >= AddressBarMinWidth;
        width = Math.Clamp(Math.Floor(width), AddressBarMinWidth, AddressBarWidth);
        if (buttonHidden && roomForExtra) width += treeButton;   // the button's place, taken from the address bar when the button shows
        if (Math.Abs(AddressBar.Width - width) >= 1) AddressBar.Width = width;
    }

    private double _treeButtonWidth;

    /// <summary>The width of the button that shows the tree (measured once, also while it is collapsed).</summary>
    private double ShowTreeButtonWidth()
    {
        if (_treeButtonWidth > 0) return _treeButtonWidth;
        var was = ShowTreeButton.Visibility;
        ShowTreeButton.Visibility = Visibility.Visible;
        ShowTreeButton.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _treeButtonWidth = ShowTreeButton.DesiredSize.Width;
        ShowTreeButton.Visibility = was;
        return _treeButtonWidth;
    }

    /// <summary>The room the toolbar itself takes besides its items: the overflow button, the padding and the border.</summary>
    private double ToolBarChrome()
    {
        double overflow = MainToolBar.Template?.FindName("OverflowButton", MainToolBar) is FrameworkElement b ? b.ActualWidth : 16;
        return overflow + MainToolBar.Padding.Left + MainToolBar.Padding.Right
               + MainToolBar.BorderThickness.Left + MainToolBar.BorderThickness.Right + 4;
    }

    /// <summary>
    /// The arrow next to the address bar (2026-12-19, asked by the user): a list of Windows' special folders as %NAME% (every environment
    /// variable that holds the path of an existing folder, %APPDATA%, %LOCALAPPDATA%, %TEMP% ...), the real path grey to the right.
    /// A click goes there, like typing the name and pressing Enter (so the box then shows the real path).
    /// </summary>
    private void AddressVarsButton_Click(object sender, RoutedEventArgs e)
    {
        var entries = new List<(string Name, string Path)>();
        foreach (System.Collections.DictionaryEntry kv in Environment.GetEnvironmentVariables())
        {
            var name = kv.Key as string;
            var value = (kv.Value as string)?.Trim().Trim('"');
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(value) || value.Contains(';') || !System.IO.Path.IsPathRooted(value)) continue;
            try { if (!System.IO.Directory.Exists(value)) continue; } catch { continue; }
            entries.Add((name, value));
        }
        entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

        var menu = new ContextMenu { PlacementTarget = AddressVarsButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        if (entries.Count == 0) menu.Items.Add(new MenuItem { Header = "(No special folders found)", IsEnabled = false });
        foreach (var (name, path) in entries)
        {
            var item = new MenuItem { Header = "%" + name.Replace("_", "__") + "%", InputGestureText = path };
            var typed = "%" + name + "%";
            item.Click += (_, _) =>
            {
                VM.AddressText = typed;
                VM.NavigateCommand.Execute(null);   // the address is spelled out as the real path
                KeepAddressCaretAtEnd();
            };
            menu.Items.Add(item);
        }

        // Windows' known folders that no variable names: written as the address bar takes them (shell:start menu ...).
        var shells = new List<(string Name, string Path)>();
        foreach (var name in new[] { "start menu", "common start menu", "programs", "common programs", "startup", "common startup",
                                     "sendto", "desktop", "common desktop", "personal", "downloads", "fonts", "templates", "recent" })
        {
            try
            {
                if (Helpers.KnownFolders.TryResolveShellPath("shell:" + name, out var path, out _) && System.IO.Directory.Exists(path))
                    shells.Add(("shell:" + name, path));
            }
            catch { }
        }
        if (shells.Count > 0 && entries.Count > 0) menu.Items.Add(new Separator());
        foreach (var (typed, path) in shells)
        {
            var item = new MenuItem { Header = typed.Replace("_", "__"), InputGestureText = path };
            item.Click += (_, _) =>
            {
                VM.AddressText = typed;
                VM.NavigateCommand.Execute(null);
                KeepAddressCaretAtEnd();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
