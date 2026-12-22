using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// "Find Folder" (the magnifier above the folder tree): a small window of its own, open beside the main window, that finds a folder by its name.
/// It reads the folders below the chosen folder in the background (<see cref="FolderIndex"/>, in memory only) while the user types, and the grid
/// under the boxes shrinks as the typing goes on. Double-click or Enter takes the active tab to the folder (the tree follows); Ctrl+Enter opens
/// it in a new tab. Real folders only: no packed files, no playlists. Built in code. The Search window is a different thing and is not touched.
/// </summary>
/// <summary>Where Find Folder takes the user: the tab shown or a new tab, and with the folder as the root of the tree or not.</summary>
public enum FindFolderTarget { ThisTab, NewTab, TreeRoot, NewTabTreeRoot }

public sealed class FindFolderWindow : Window
{
    /// <summary>At most this many rows are shown (the rest: type more).</summary>
    public const int RowCap = 5000;

    private readonly Action<string, FindFolderTarget> _go;

    private readonly TextBox _lookIn = new() { Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBox _name = new() { Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly CheckBox _approx = new()
    {
        Content = "Approximate matching", Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
        ToolTip = "Capitals, accents (å = a), spaces, dots, underscores and other punctuation are ignored, and a letter written twice counts once (Shuter Island finds Shutter Island). W counts as V, and Z as S. Digits count."
    };
    private readonly ComboBox _searchBy = new() { Width = 130, Margin = new Thickness(0, 10, 14, 0), VerticalAlignment = VerticalAlignment.Center,
                                                  ToolTip = "Search by the name of a folder, by its tags (the tags you set with Set tags), or by either." };
    private readonly ComboBox _hidden = new() { Width = 220 };

    // Folders to leave out of the reading: checked at every start of the window (not remembered); the list starts as the standard list of Tools > Settings > Search.
    // Edits count for this window only, unless "Save as My Standard List" is pressed.
    private readonly CheckBox _skipExcluded = new() { Content = "Exclude folders from the search (list visible when checked)", Margin = new Thickness(0, 10, 0, 0), IsChecked = true,
        ToolTip = "Leave out the folders in the list that appears when this is checked.\nThe list starts as your standard list from Tools > Settings > Search. Changes made here count for this window only, unless you click Save as My Standard List." };
    private readonly TextBox _excluded = new() { AcceptsReturn = true, MinHeight = 66, MaxHeight = 120, Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(6, 4, 6, 4),
                                                 VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.NoWrap };
    private readonly Button _addExcluded = new() { Content = "Add folder...", Padding = new Thickness(14, 4, 14, 4) };
    private readonly Button _saveExcluded = new() { Content = "Save as my standard list", Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(8, 0, 0, 0) };
    private readonly StackPanel _excludedPanel = new();
    private string _excludedUsed = "";   // the list the folders were read with: the folders are read again when the list is changed
    private readonly DatePicker _modFrom = new(), _modTo = new(), _creFrom = new(), _creTo = new();
    private readonly CheckBox _showDates = new()
    {
        Content = "Show date columns", Margin = new Thickness(0, 10, 0, 0),
        ToolTip = "Show the date a folder was created and the date it was last modified.\nA folder's modified date changes only when something directly inside it is added, removed or renamed, so the created date is usually the more useful one.\nThe columns show by themselves when you use a date above."
    };
    private readonly TextBlock _status = new() { Opacity = 0.75, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _keepOpen = new()
    {
        Content = "Keep this window open after opening a folder", FontSize = 12, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center,
        ToolTip = "Unchecked: the window closes when you open a folder.\nChecked: it stays open, so you can try another folder."
    };
    private readonly ListView _list = new() { Margin = new Thickness(0, 10, 0, 0), SelectionMode = SelectionMode.Single };

    private readonly GridView _grid = new();
    private readonly GridViewColumn _colName, _colLocation, _colCreated, _colModified, _colTags;
    private readonly Dictionary<GridViewColumn, int> _columnId = new();
    private static readonly string[] ColumnTitles = { "Name", "Location", "Date created", "Date modified", "Tags" };   // the ids: 0 name, 1 location, 2 created, 3 modified, 4 tags (only when searching by tag, always last, not sortable)

    private const string NameTip = "Every word must be in the folder's name, in any order and in any case. A word with * or ? must fit the whole name. Use quotes for a phrase. OR (capitals) between words finds either.\n" +
                                   "Enter goes to the first folder in the list (or the selected one); Ctrl+Enter opens it in a new tab.";
    private const string TagTip = "Type one or more tags, separated by a semicolon (;). A folder is found when any of them is one of its tags.\n" +
                                  "A tag must match completely: foot does not find football. Use * for any letters and ? for one letter: foot* finds football.\n" +
                                  "Enter goes to the first folder in the list (or the selected one); Ctrl+Enter opens it in a new tab.";
    private const string NameAndTagTip = "A folder is found when its name fits (every word in it, in any order; * and ? must fit the whole name; quotes for a phrase; OR between words finds either) or when one of its tags fits (a tag must match completely: foot does not find football, foot* does; separate several tags with ;).\n" +
                                         "Enter goes to the first folder in the list (or the selected one); Ctrl+Enter opens it in a new tab.";
    private bool ByTag => _searchBy.SelectedIndex >= 1;          // Tags, or Name and tags: the tags are read and shown
private bool AlsoByName => _searchBy.SelectedIndex == 2;      // Name and tags: a folder is found by either
    private int _sortColumn;   // the id of the column the list is sorted by (the same ids as FolderQuery.SortColumn)
    private bool _sortAscending = true;

    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private FolderIndex? _index;
    private CancellationTokenSource? _queryCts;
    private int _version;
    private bool _datesTouched;   // the user clicked the check box: the program stops switching it
    private List<int> _order = new() { 0, 1, 2, 3 };   // the order of the columns (the ids), remembered in the settings
    private bool _rebuilding;                          // the program is changing the columns: not the user dragging one

    public FindFolderWindow(Window? owner, string scope, Action<string, FindFolderTarget> go)
    {
        _go = go;
        Title = "Search for folders";
        Icon = IconHelper.GetStockIcon(IconHelper.SIID_FIND) ?? GlyphIcon.Make("");
        FontSize = 14;
        // 50 % wider than at first (the user), but never wider than a small screen can show.
        Width = Math.Min(1140, SystemParameters.WorkArea.Width - 60);
        Height = Math.Min(840, SystemParameters.WorkArea.Height - 60);   // 50 % taller than at first (560): room for More Options
        MinWidth = 520;
        MinHeight = 360;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        Owner = owner is { IsVisible: true } ? owner : null;
        WindowStartupLocation = Owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;

        foreach (var s in new[] { "Visible folders only", "Visible and hidden folders", "Hidden folders only" }) _hidden.Items.Add(s);
        _hidden.SelectedIndex = 0;
        foreach (var d in new[] { _modFrom, _modTo, _creFrom, _creTo })
        {
            d.Width = 150;
            d.ToolTip = "Leave a date empty for no limit on that side. The last day is included.";
        }

        // The columns: the dates are added and taken away by the check box.
        _colName = new GridViewColumn { Header = ColumnTitles[0], Width = 210, CellTemplate = NameCell() };
        _colLocation = new GridViewColumn { Header = ColumnTitles[1], Width = 240, DisplayMemberBinding = new Binding(nameof(FolderEntry.Location)) };
        _colCreated = new GridViewColumn { Header = ColumnTitles[2], Width = 130, DisplayMemberBinding = new Binding(nameof(FolderEntry.Created)) { StringFormat = "g" } };
        _colModified = new GridViewColumn { Header = ColumnTitles[3], Width = 130, DisplayMemberBinding = new Binding(nameof(FolderEntry.Modified)) { StringFormat = "g" } };
        _colTags = new GridViewColumn { Header = ColumnTitles[4], Width = 240, DisplayMemberBinding = new Binding(nameof(FolderEntry.TagsText)) };
        _columnId[_colName] = 0; _columnId[_colLocation] = 1; _columnId[_colCreated] = 2; _columnId[_colModified] = 3; _columnId[_colTags] = 4;
        foreach (var s in new[] { "Name", "Tags", "Name and tags" }) _searchBy.Items.Add(s);
        _searchBy.SelectedIndex = 0;
        _order = ParseOrder(AppSettingsStore.Current.FindFolderColumns);
        _list.View = _grid;
        RebuildColumns();
        UpdateHeaders();
        // A header dragged to another place is remembered (the same order the next time the window opens).
        ((System.Collections.Specialized.INotifyCollectionChanged)_grid.Columns).CollectionChanged += (_, e) =>
        {
            if (!_rebuilding && e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Move) SaveOrder();
        };

        var root = new Grid { Margin = new Thickness(16, 14, 16, 12) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < 5; i++) root.RowDefinitions.Add(new RowDefinition { Height = i == 3 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        void Put(UIElement e, int row, int col, int span = 1) { Grid.SetRow(e, row); Grid.SetColumn(e, col); if (span > 1) Grid.SetColumnSpan(e, span); root.Children.Add(e); }
        TextBlock Label(string text, double top = 0) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, top, 14, 0) };

        // Look in
        Put(Label("Look in:"), 0, 0);
        var lookRow = new DockPanel();
        var refresh = new Button { Content = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14 },
                                   Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Read the folders again (F5)" };
        var browse = new Button { Content = "...", Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Browse for folder" };
        foreach (var b in new[] { refresh, browse })
        {
            b.VerticalAlignment = VerticalAlignment.Center;
            b.SetBinding(WidthProperty, new Binding(nameof(ActualHeight)) { Source = _lookIn });   // square, as high as the box
            b.SetBinding(HeightProperty, new Binding(nameof(ActualHeight)) { Source = _lookIn });
            DockPanel.SetDock(b, Dock.Right);
        }
        lookRow.Children.Add(refresh);
        lookRow.Children.Add(browse);
        lookRow.Children.Add(_lookIn);
        _lookIn.ToolTip = "The folder to look in. Everything below it is searched. Press Enter after typing a folder, or use the three dots. Separate several folders with a semicolon (;).";
        Put(lookRow, 0, 1);

        // Name
        Put(_searchBy, 1, 0);
        var nameRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(_approx, Dock.Right);
        nameRow.Children.Add(_approx);
        nameRow.Children.Add(_name);
        _name.ToolTip = NameTip;
        Put(nameRow, 1, 1);

        // More options: hidden folders and dates (closed at first)
        var more = new Expander { Header = "More options", Margin = new Thickness(0, 10, 0, 0) };
        var moreBody = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        moreBody.Children.Add(_hidden);
        moreBody.Children.Add(DateLine("Date modified:", _modFrom, _modTo, 10));
        moreBody.Children.Add(DateLine("Date created:", _creFrom, _creTo, 6));
        moreBody.Children.Add(_showDates);
        moreBody.Children.Add(_skipExcluded);
        _excludedPanel.Children.Add(_excluded);
        var exButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        exButtons.Children.Add(_addExcluded);
        exButtons.Children.Add(_saveExcluded);
        _excludedPanel.Children.Add(exButtons);
        _excluded.ToolTip = "One folder per line: a full path (C:\\MyFolder) or just a name (node_modules). The folder looked in is never skipped.\nThe folders are read again when you leave this box.";
        moreBody.Children.Add(_excludedPanel);
        _excluded.Text = AppSettingsStore.Current.SearchExcludedFolders.Replace("\n", Environment.NewLine);
        more.Content = moreBody;
        Put(more, 2, 0, 2);

        // The grid and the status line
        Put(_list, 3, 0, 2);
        // Under the grid: the check box on the left, the status line takes the rest.
        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(_keepOpen, Dock.Left);
        bottom.Children.Add(_keepOpen);
        bottom.Children.Add(_status);
        Put(bottom, 4, 0, 2);
        _keepOpen.IsChecked = AppSettingsStore.Current.FindFolderKeepOpen;
        _keepOpen.Click += (_, _) =>
        {
            AppSettingsStore.Current.FindFolderKeepOpen = _keepOpen.IsChecked == true;
            AppSettingsStore.Save(AppSettingsStore.Current);
        };
        Content = root;

        BuildRowMenu();

        // Events
        _debounce.Tick += (_, _) => { _debounce.Stop(); RunQuery(); };
        _name.TextChanged += (_, _) => Requery();
        _approx.Click += (_, _) => Requery();
        _searchBy.SelectionChanged += (_, _) => SearchByChanged();
        _hidden.SelectionChanged += (_, _) => Requery();
        foreach (var d in new[] { _modFrom, _modTo, _creFrom, _creTo }) d.SelectedDateChanged += (_, _) => DatesChanged();
        _showDates.Click += (_, _) => { _datesTouched = true; ApplyDateColumns(); };
        _skipExcluded.Click += (_, _) => { UpdateExcludedUi(); ExcludedChanged(); };
        _excluded.TextChanged += (_, _) => UpdateExcludedUi();
        _excluded.LostFocus += (_, _) => ExcludedChanged();
        _addExcluded.Click += (_, _) => AddExcludedFolder();
        _saveExcluded.Click += (_, _) => SaveExcludedAsStandard();
        refresh.Click += (_, _) => StartIndex();
        browse.Click += (_, _) => Browse();
        _lookIn.KeyDown += (_, e) => { if (e.Key == Key.Enter) { StartIndex(); e.Handled = true; } };
        _name.PreviewKeyDown += NameKeyDown;
        _list.PreviewKeyDown += ListKeyDown;
        _list.MouseDoubleClick += (_, e) => { if (ItemOf(e.OriginalSource as DependencyObject) != null) Open(FindFolderTarget.ThisTab); };
        _list.PreviewMouseRightButtonDown += (_, e) => { if (ItemOf(e.OriginalSource as DependencyObject) is { } item) item.IsSelected = true; };
        _list.AddHandler(GridViewColumnHeader.ClickEvent, new RoutedEventHandler(HeaderClick));
        PreviewKeyDown += WindowKeyDown;
        TextBoxMenu.Attach(_name);
        TextBoxMenu.Attach(_lookIn);
        Closed += (_, _) => StopIndex();
        Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };

        _lookIn.Text = scope;
        StartIndex();
    }

    /// <summary>Another folder to look in (the window is already open): it reads it at once.</summary>
    public void SetScope(string scope)
    {
        if (string.IsNullOrEmpty(scope)) return;
        _lookIn.Text = scope;
        StartIndex();
    }

    // ── Layout pieces ──────────────────────────────────────────────────────────────────────────────────

    private static DataTemplate NameCell()
    {
        // The Windows folder icon, the same one for every row (no disk is asked), and the name.
        var icon = IconHelper.GetIconForName("folder", true, IconHelper.ListIconSize);
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var image = new FrameworkElementFactory(typeof(Image));
        image.SetValue(Image.SourceProperty, icon);
        image.SetValue(FrameworkElement.WidthProperty, (double)IconHelper.ListIconSize);
        image.SetValue(FrameworkElement.HeightProperty, (double)IconHelper.ListIconSize);
        image.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0));
        image.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        panel.AppendChild(image);
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding(nameof(FolderEntry.Name)));
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        panel.AppendChild(text);
        return new DataTemplate { VisualTree = panel };
    }

    private static StackPanel DateLine(string label, DatePicker from, DatePicker to, double top)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, top, 0, 0) };
        p.Children.Add(new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(new TextBlock { Text = "From", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        p.Children.Add(from);
        p.Children.Add(new TextBlock { Text = "To", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 8, 0) });
        p.Children.Add(to);
        return p;
    }

    private void BuildRowMenu()
    {
        var menu = new ContextMenu();
        var open = new MenuItem { Header = "Open", FontWeight = FontWeights.Bold, ToolTip = "Go to this folder in the tab you are in. The tree follows." };
        open.Click += (_, _) => Open(FindFolderTarget.ThisTab);
        var newTab = new MenuItem { Header = "Open in new tab" };
        newTab.Click += (_, _) => Open(FindFolderTarget.NewTab);
        var asRoot = new MenuItem { Header = "Set as tree root", ToolTip = "Make this folder the top of the folder tree in the tab you are in, and go there. Not remembered." };
        asRoot.Click += (_, _) => Open(FindFolderTarget.TreeRoot);
        var newTabRoot = new MenuItem { Header = "Open in new tab as tree root", ToolTip = "Open this folder in a new tab, with the folder as the top of that tab's folder tree. Not remembered." };
        newTabRoot.Click += (_, _) => Open(FindFolderTarget.NewTabTreeRoot);
        var copy = new MenuItem { Header = "Copy as path", ToolTip = "Copy the full path of this folder as text, in quotes" };
        copy.Click += (_, _) =>
        {
            if (_list.SelectedItem is FolderEntry f) try { Clipboard.SetText("\"" + f.FullPath + "\""); } catch { /* the clipboard is busy */ }
        };
        menu.Items.Add(open);
        menu.Items.Add(newTab);
        menu.Items.Add(asRoot);
        menu.Items.Add(newTabRoot);
        menu.Items.Add(new Separator());
        menu.Items.Add(copy);
        menu.Opened += (_, _) => { foreach (var i in menu.Items.OfType<MenuItem>()) i.IsEnabled = _list.SelectedItem != null; };
        _list.ContextMenu = menu;
    }

    // ── The index and the list ─────────────────────────────────────────────────────────────────────────

    private void StopIndex()
    {
        _queryCts?.Cancel();
        _debounce.Stop();
        if (_index != null) { _index.Stop(); _index = null; }
    }

    private List<string> ParseRoots(out string problem)
    {
        problem = "";
        var roots = new List<string>();
        foreach (var raw in _lookIn.Text.Split(';'))
        {
            var s = raw.Trim().Trim('"').Trim();
            if (s.Length == 0) continue;
            if (s.Length > 3) s = s.TrimEnd('\\', '/');
            if (Directory.Exists(s)) { if (!roots.Contains(s, StringComparer.OrdinalIgnoreCase)) roots.Add(s); }
            else problem = $"The folder \"{s}\" does not exist.";
        }
        if (roots.Count == 0 && problem.Length == 0) problem = "Choose a folder to look in.";
        return roots;
    }

    /// <summary>(Re)starts reading the folders below the "Look in" folder(s).</summary>
    private void StartIndex()
    {
        StopIndex();
        _version++;
        _list.ItemsSource = null;

        var roots = ParseRoots(out var problem);
        if (roots.Count == 0)
        {
            _status.Text = problem;
            return;
        }

        var excluded = CurrentExcluded();
        _excludedUsed = string.Join("\n", excluded);

        var index = new FolderIndex();
        _index = index;
        index.Changed += () => Dispatcher.BeginInvoke(() => { if (ReferenceEquals(_index, index)) Requery(); });
        index.TagsChanged += () => Dispatcher.BeginInvoke(() => { if (ReferenceEquals(_index, index)) Requery(); });
        index.Start(roots, excluded);
        if (ByTag) index.StartReadingTags();
        _status.Text = "Reading folders...";
    }

    private List<string> CurrentExcluded() => _skipExcluded.IsChecked == true ? FileSearch.ParseExcluded(_excluded.Text) : new List<string>();

    /// <summary>The folders are read again when the list of folders to leave out is not the one they were read with.</summary>
    private void ExcludedChanged()
    {
        if (!string.Equals(_excludedUsed, string.Join("\n", CurrentExcluded()), StringComparison.OrdinalIgnoreCase)) StartIndex();
    }

    private void UpdateExcludedUi()
    {
        _excludedPanel.Visibility = _skipExcluded.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        var saved = string.Join("\n", FileSearch.ParseExcluded(AppSettingsStore.Current.SearchExcludedFolders));
        var now = string.Join("\n", FileSearch.ParseExcluded(_excluded.Text));
        _saveExcluded.IsEnabled = !string.Equals(saved, now, StringComparison.OrdinalIgnoreCase);
        _saveExcluded.ToolTip = _saveExcluded.IsEnabled
            ? "Keep this list in Settings > Search, so every search starts with it"
            : "This is the list in Settings > Search already";
    }

    private void AddExcludedFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Choose a folder to exclude" };
        if (dlg.ShowDialog(this) != true) return;
        var text = _excluded.Text.TrimEnd();
        _excluded.Text = (text.Length > 0 ? text + Environment.NewLine : "") + dlg.FolderName;
        _excluded.CaretIndex = _excluded.Text.Length;
        ExcludedChanged();
    }

    private void SaveExcludedAsStandard()
    {
        AppSettingsStore.Current.SearchExcludedFolders = string.Join("\n", FileSearch.ParseExcluded(_excluded.Text));
        AppSettingsStore.Save(AppSettingsStore.Current);
        UpdateExcludedUi();
    }

    private void Requery()
    {
        _debounce.Stop();
        _debounce.Start();
    }

    private FolderQuery BuildQuery() => new(_name.Text, _approx.IsChecked == true, (SearchHidden)Math.Max(0, _hidden.SelectedIndex),
                                           _modFrom.SelectedDate, _modTo.SelectedDate, _creFrom.SelectedDate, _creTo.SelectedDate,
                                           _sortColumn, _sortAscending, ByTag, AlsoByName);

    /// <summary>Name or Tags was chosen: the tags are read (once) when they are first asked for, the Tags column shows, and the list is made again.</summary>
    private void SearchByChanged()
    {
        _name.ToolTip = AlsoByName ? NameAndTagTip : ByTag ? TagTip : NameTip;
        if (ByTag) _index?.StartReadingTags();
        RebuildColumns();
        Requery();
        _name.Focus();
    }

    private async void RunQuery()
    {
        var index = _index;
        if (index == null) return;

        _queryCts?.Cancel();
        var cts = _queryCts = new CancellationTokenSource();
        int version = ++_version;
        var all = index.Snapshot();
        var query = BuildQuery();

        FolderQueryResult result;
        try { result = await Task.Run(() => FolderIndex.Query(all, query, RowCap, cts.Token), cts.Token); }
        catch { return; }   // canceled: a newer query is on its way
        if (version != _version || !ReferenceEquals(_index, index)) return;

        // The selected folder stays selected while the list changes under it.
        var keep = (_list.SelectedItem as FolderEntry)?.FullPath;
        _list.ItemsSource = result.Rows;
        if (result.Rows.Count > 0) FitColumns(result.Rows);
        if (keep != null)
        {
            var again = result.Rows.FirstOrDefault(r => string.Equals(r.FullPath, keep, StringComparison.OrdinalIgnoreCase));
            if (again != null) { _list.SelectedItem = again; _list.ScrollIntoView(again); }
        }

        string count = result.Total == all.Length ? $"{all.Length:N0} folders" : $"{result.Total:N0} of {all.Length:N0} folders";
        if (result.Total > RowCap) count += $" (the first {RowCap:N0} are shown: type more)";
        if (query.ByTag && index.TagsRunning) count = $"Reading tags ({index.TagsDone:N0} of {all.Length:N0} folders)... " + count;
        else if (index.Running) count = "Reading folders... " + count;
        else if (index.Capped) count += $". The reading stopped at {FolderIndex.MaxEntries:N0} folders: look in a smaller folder.";
        _status.Text = count;
    }

    // ── Dates and columns ──────────────────────────────────────────────────────────────────────────────

    private bool AnyDate => _modFrom.SelectedDate != null || _modTo.SelectedDate != null || _creFrom.SelectedDate != null || _creTo.SelectedDate != null;

    /// <summary>The date columns show when a date is used; the check box can override that (once it has been clicked the program leaves it alone).</summary>
    private void DatesChanged()
    {
        if (AnyDate && _showDates.IsChecked != true) { _showDates.IsChecked = true; ApplyDateColumns(); }
        else if (!AnyDate && !_datesTouched && _showDates.IsChecked == true) { _showDates.IsChecked = false; ApplyDateColumns(); }
        Requery();
    }

    private void ApplyDateColumns()
    {
        bool show = _showDates.IsChecked == true;
        bool shown = _grid.Columns.Contains(_colCreated);
        if (show == shown) return;
        RebuildColumns();
        if (!show && _sortColumn >= 2) { _sortColumn = 0; _sortAscending = true; UpdateHeaders(); Requery(); }
        if (show && _list.ItemsSource is List<FolderEntry> rows && rows.Count > 0) FitColumns(rows);
    }

    private GridViewColumn ColumnOf(int id) => id switch { 0 => _colName, 1 => _colLocation, 2 => _colCreated, 3 => _colModified, _ => _colTags };

    /// <summary>The shown columns, in the remembered order (the date columns only while they are on).</summary>
    private void RebuildColumns()
    {
        _rebuilding = true;
        try
        {
            _grid.Columns.Clear();
            bool dates = _showDates.IsChecked == true;
            foreach (var id in _order)
                if (id < 2 || dates) _grid.Columns.Add(ColumnOf(id));
            if (ByTag) _grid.Columns.Add(_colTags);   // after the others, whatever the user's order is
        }
        finally { _rebuilding = false; }
    }

    /// <summary>The user moved a column: the shown ones are in their new order, the hidden ones keep their places after them.</summary>
    private void SaveOrder()
    {
        var shown = _grid.Columns.Select(c => _columnId[c]).Where(id => id < 4).ToList();   // the Tags column is not part of the remembered order
        _order = shown.Concat(_order.Where(id => !shown.Contains(id))).ToList();
        AppSettingsStore.Current.FindFolderColumns = string.Join(",", _order);
        AppSettingsStore.Save(AppSettingsStore.Current);
    }

    private static List<int> ParseOrder(string? text)
    {
        var ids = new List<int>();
        foreach (var part in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (int.TryParse(part, out var id) && id is >= 0 and <= 3 && !ids.Contains(id)) ids.Add(id);
        foreach (var id in new[] { 0, 1, 2, 3 }) if (!ids.Contains(id)) ids.Add(id);   // a damaged value: what is missing is added
        return ids;
    }

    /// <summary>Every column is as wide as its longest text (the 30 longest names and places are measured, as in the main list), the header too.</summary>
    private void FitColumns(List<FolderEntry> rows)
    {
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(_list.FontFamily, _list.FontStyle, _list.FontWeight, _list.FontStretch);
        double Width(string text) => new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, _list.FontSize, Brushes.Black, dpi).WidthIncludingTrailingWhitespace;
        double Widest(IEnumerable<string> texts) => texts.Select(Width).DefaultIfEmpty(0).Max();

        double header(int id) => Width(ColumnTitles[id] + " ▲") + 28;   // room for the triangle
        _colName.Width = Math.Max(header(0), Widest(rows.Select(r => r.Name).OrderByDescending(n => n.Length).Take(30)) + IconHelper.ListIconSize + 6 + 18);
        _colLocation.Width = Math.Max(header(1), Widest(rows.Select(r => r.Location).OrderByDescending(n => n.Length).Take(30)) + 18);
        var sampleDate = new DateTime(2026, 12, 28, 23, 59, 0).ToString("g");
        _colCreated.Width = Math.Max(header(2), Width(sampleDate) + 18);
        _colModified.Width = Math.Max(header(3), Width(sampleDate) + 18);
        _colTags.Width = Math.Max(header(4), Widest(rows.Select(r => r.TagsText).OrderByDescending(n => n.Length).Take(30)) + 18);
    }

    private void HeaderClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader { Column: { } column } || !_columnId.TryGetValue(column, out var id) || id == 4) return;   // the Tags column cannot be sorted by
        if (_sortColumn == id) _sortAscending = !_sortAscending;
        else { _sortColumn = id; _sortAscending = id < 2; }   // names and places A to Z, dates newest first
        UpdateHeaders();
        Requery();
    }

    /// <summary>The sorted column has the triangle (the same characters as the main list's headers).</summary>
    private void UpdateHeaders()
    {
        foreach (var (column, id) in _columnId)
            column.Header = ColumnTitles[id] + (id == _sortColumn ? (_sortAscending ? " ▲" : " ▼") : "");
    }

    // ── Going to a folder ──────────────────────────────────────────────────────────────────────────────

    private void Open(FindFolderTarget target)
    {
        var item = _list.SelectedItem as FolderEntry ?? _list.Items.OfType<FolderEntry>().FirstOrDefault();
        if (item == null) return;
        if (!Directory.Exists(item.FullPath))
        {
            MessageBox.Show(this, $"The folder \"{item.Name}\" is not there any more. Use the refresh button to read the folders again.",
                            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _go(item.FullPath, target);
        if (!_keepOpen.IsChecked.GetValueOrDefault()) Close();
    }

    private void Browse()
    {
        var first = _lookIn.Text.Split(';')[0].Trim().Trim('"');
        try { while (!string.IsNullOrEmpty(first) && !Directory.Exists(first)) first = Path.GetDirectoryName(first) ?? ""; }
        catch { first = ""; }
        var dlg = new OpenFolderDialog { Title = "Choose the folder to look in", InitialDirectory = first };
        if (dlg.ShowDialog(this) != true) return;
        _lookIn.Text = dlg.FolderName;
        StartIndex();
    }

    // ── Keys and mouse ─────────────────────────────────────────────────────────────────────────────────

    private void NameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Open((Keyboard.Modifiers & ModifierKeys.Control) != 0 ? FindFolderTarget.NewTab : FindFolderTarget.ThisTab); e.Handled = true; }
        else if (e.Key == Key.Down && _list.Items.Count > 0)
        {
            if (_list.SelectedIndex < 0) _list.SelectedIndex = 0;
            FocusSelected();
            e.Handled = true;
        }
    }

    private void ListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Open((Keyboard.Modifiers & ModifierKeys.Control) != 0 ? FindFolderTarget.NewTab : FindFolderTarget.ThisTab); e.Handled = true; }
        else if (e.Key == Key.Up && _list.SelectedIndex == 0) { _name.Focus(); e.Handled = true; }   // back to the box from the top row
    }

    private void FocusSelected()
    {
        _list.Focus();
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_list.SelectedItem != null && _list.ItemContainerGenerator.ContainerFromItem(_list.SelectedItem) is ListViewItem li) { li.Focus(); _list.ScrollIntoView(_list.SelectedItem); }
        });
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5) { StartIndex(); e.Handled = true; return; }
        // Esc closes the window, but not while a calendar is open (Esc closes that).
        if (e.Key == Key.Escape && !(new[] { _modFrom, _modTo, _creFrom, _creTo }.Any(d => d.IsDropDownOpen)))
        {
            e.Handled = true;
            Close();
        }
    }

    /// <summary>The row (ListViewItem) the mouse is over, null for the header or empty space.</summary>
    private static ListViewItem? ItemOf(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is ListViewItem li) return li;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }
}
