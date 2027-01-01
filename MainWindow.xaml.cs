﻿﻿using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SwewolfFileExplorer.Converters;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.ViewModels;
using SwewolfFileExplorer.Views;

namespace SwewolfFileExplorer;

public partial class MainWindow : Window
{
    private MainViewModel VM => (MainViewModel)DataContext;

    /// <summary>
    /// Right-click on the Undo button: "Dismiss" takes the offer away for good (the user has decided never to undo it). There is one undo
    /// step for the whole program, so Ctrl+Z has nothing to undo afterwards either; the next file operation brings the button back.
    /// Made in code, as every menu on a WPF item with handlers is (see the notes on the tab strip).
    /// </summary>
    private void InitUndoDismissMenu()
    {
        var dismiss = new MenuItem { Header = "Dismiss", ToolTip = "Remove this Undo offer. Ctrl+Z will not undo it either." };
        dismiss.Click += (_, _) => FileUndo.Clear();
        UndoButton.ContextMenu = new ContextMenu { Items = { dismiss } };
    }

    public MainWindow()
    {
        InitializeComponent();
        InitUndoDismissMenu();
        StartProgramDialog.VirusTotalCheck = (path, owner) => SendToVirusTotalAsync(path, owner);   // the button of the question before a program starts
        InitPlayBar();
        InitDragOut();
        StartGamepad();
        DrivesListView.KeyUp += DrivesListView_KeyUp;
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => TogglePlayBar()), Key.P, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => { if (VM.InPlaylist) VM.ActiveTab.SavePlaylist(); }), Key.S, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => ToggleFilterBar()), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => ShowSearchWindow()), Key.F, ModifierKeys.Control | ModifierKeys.Shift));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => GoToDefaultFolder()), Key.Home, ModifierKeys.Alt));   // Alt+Home: the default folder
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => BookmarkSelectionOrFolder()), Key.D, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => MoveCopyShortcut()), Key.M, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(new SwewolfFileExplorer.Commands.RelayCommand(_ => GoToBookmarksNode()), Key.O, ModifierKeys.Control | ModifierKeys.Shift));   // Ctrl+Shift+O: the focus goes to the Bookmarks node

        // The height of the info panel as the user left it; the preview box follows the panel's size.
        InfoRow.Height = new GridLength(Math.Max(InfoPanelMinHeight, AppSettingsStore.Current.InfoPanelHeight));
        InfoPanel.SizeChanged += (_, _) => FitPreviewBox();
        Loaded += (_, _) => FitAddressBar();   // the toolbar's first size change came before IsLoaded
        TreeColumn.Width = _treeWidth;
        DataContext = new MainViewModel();
        VM.FolderCreated += OnFolderCreated;
        VM.SelectPathRequested += OnSelectPathRequested;
        VM.ViewOrder = () => FileListView.Items.OfType<FileItemViewModel>().ToList();
        VM.SelectPathsRequested += OnSelectPathsRequested;
        VM.SelectionRestoreRequested += OnSelectionRestoreRequested;
        VM.ClipboardFileRequested += NewFileFromClipboard;   // Ctrl+V with a picture or text on the clipboard, and the user said yes
        VM.TypedFileRequested += path =>   // a file in the address bar + Enter: shown in its folder, then opened (Shift: only shown)
        {
            var item = GoToItem(path);
            if (item != null && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) VM.ActiveTab.OpenItem(item);
        };
        VM.AddressPasteRequested += text =>   // Ctrl+V on This PC with text on the clipboard: into the address bar, no Enter
        {
            AddressBar.Focus();
            AddressBar.Text = text;
            AddressBar.CaretIndex = text.Length;
        };
        VM.RipRequested += (folder, tracks) => Dispatcher.BeginInvoke(new Action(() => RipDroppedTracks(folder, tracks)));   // audio CD tracks copied / dropped into a folder
        VM.BookmarksPasteRequested += PasteIntoBookmarks;   // Ctrl+V in the Bookmarks folder: bookmarks are made, nothing is copied there
        VM.SortChanged   += () => ApplySort(VM.SortColumn, VM.SortAscending);
        VM.LastTabClosed += Close;

        // Swapping the tab's tree can select its nodes, which must not navigate the tab.
        VM.ActiveTabChanging += () => _switchingTab = true;
        VM.ActiveTabChanged  += OnActiveTabChanged;

        _layout.AddRange(new[]
        {
            new ColumnInfo(SortColumn.Name,         "Name",          NameColumn),
            new ColumnInfo(SortColumn.Location,     "Location",      LocationColumn, visible: false),   // search results only
            new ColumnInfo(SortColumn.DateModified, "Date modified", DateColumn),
            new ColumnInfo(SortColumn.DateCreated,  "Date created",  CreatedColumn),
            new ColumnInfo(SortColumn.DateTaken,    "Date taken",    DateTakenColumn, visible: false),
            new ColumnInfo(SortColumn.Type,         "Type",          TypeColumn),
            new ColumnInfo(SortColumn.Size,         "Size",          SizeColumn),
            new ColumnInfo(SortColumn.Artist,       "Artist",        ArtistColumn, visible: false),
            new ColumnInfo(SortColumn.Title,        "Title",         TitleColumn, visible: false),
            new ColumnInfo(SortColumn.Year,         "Year",          YearColumn, visible: false),
            new ColumnInfo(SortColumn.TrackNumber,  "#",             TrackColumn, visible: false, menuTitle: "# (Track Number)"),
            new ColumnInfo(SortColumn.Length,       "Length",        LengthColumn, visible: false),
            new ColumnInfo(SortColumn.Bitrate,      "Bitrate",       BitrateColumn, visible: false),
            new ColumnInfo(SortColumn.VideoBitrate, "Video bitrate", VideoBitrateColumn, visible: false),
            new ColumnInfo(SortColumn.AudioBitrate, "Audio bitrate", AudioBitrateColumn, visible: false),
            new ColumnInfo(SortColumn.Dimensions,   "Dimensions",    DimensionsColumn, visible: false),
            new ColumnInfo(SortColumn.ProductName,  "Product name",  ProductNameColumn, visible: false),
            new ColumnInfo(SortColumn.ProductVersion, "Product version", ProductVersionColumn, visible: false),
            new ColumnInfo(SortColumn.Comment,      "Comment",       CommentColumn, visible: false),
            new ColumnInfo(SortColumn.Rating,       "Rating",       RatingColumn, visible: false),
            new ColumnInfo(SortColumn.Expectation,  "Expectation",   ExpectationColumn, visible: false)
        });
        FolderTabViewModel.FileWorkEnded += () => Dispatcher.BeginInvoke(QueueAutoFit, System.Windows.Threading.DispatcherPriority.Background);
        VM.DisplayNamesChanged += () => { ApplyFilter(); QueueAutoFit(); };   // the extensions are shown or hidden: the filter works on the names shown, and the Name column fits them
        FileListView.AddHandler(System.Windows.Controls.ScrollViewer.ScrollChangedEvent,
            new System.Windows.Controls.ScrollChangedEventHandler((_, _) => PrioritizeVisibleTags()));
        FileListView.SizeChanged += (_, _) => PrioritizeVisibleTags();
        VM.TagsLoaded += () => { if (IsTagColumn(_sortColumn)) ApplySort(_sortColumn, _sortAscending); QueueAutoFit(); };
        VM.ItemsAdded += ScrollToNewFiles;
        VM.ItemsChangedInPlace += () => { if (_sortColumn != SortColumn.None) ApplySort(_sortColumn, _sortAscending); QueueAutoFit(); };   // a file changed size or date: the order may too

        UpdateFoldersTip();
        VM.PropertyChanged += (_, e) =>
        {
            // An empty name means "everything changed" (another tab became active).
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.ShowFolders))
                UpdateFoldersTip();
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.ShowTree))
                UpdateTreePane();

            // The folder's picture goes to the preview while nothing is selected and the one under the tree is not shown.
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(MainViewModel.ShowTree) or nameof(MainViewModel.ShowFolderPicture)
                    or nameof(MainViewModel.FolderPicture) or nameof(MainViewModel.HasFolderPicture))
                ShowFolderPreview();

            // Entering a playlist opens the Play bar (it is what a playlist is for); leaving it does not close it.
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(MainViewModel.InPlaylist) or nameof(MainViewModel.PlaylistDirty))
                UpdatePlaylistBar();

            if (e.PropertyName == nameof(MainViewModel.InPlaylist))
            {
                if (VM.InPlaylist && PlayBar.Visibility != Visibility.Visible) ShowPlayBar(true, byPlaylist: true);
                else if (!VM.InPlaylist && _playBarOpenedByPlaylist && !_playRunning) ShowPlayBar(false);   // only if the playlist opened it
            }

            // The hidden items were counted, shown or hidden: the warning about them may change.
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(MainViewModel.HiddenText) or nameof(MainViewModel.HasHiddenItems))
                QueueInfoUpdate();

            // Another folder (or another tab): the filter goes away, so a folder never looks empty because of an old filter.
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(MainViewModel.CurrentPath) or nameof(MainViewModel.HasFolder))
                UpdateRipButton();   // the Rip button is there while an audio CD is shown

            // Search results (a tab of their own): the search bar, and the columns with Location.
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is nameof(MainViewModel.InSearch) or nameof(MainViewModel.SearchStatus) or nameof(MainViewModel.SearchRunning))
                UpdateSearchBar();
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.InSearch))
                ApplyFolderColumns();

            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.CurrentPath))
            {
                CloseFilterOnFolderChange();
                ApplyFolderColumns();   // the folder's own columns, or the default ones
                QueueInfoUpdate();   // what the info panel says about an archive as the folder shown follows
            }

            // The panel under the info line is hidden (the "x" far right) or shown again (the button at the right end of the info line).
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.ShowInfoPanel))
                UpdateInfoPanelVisibility();

            // This PC shows the drives list instead of the file list (an empty name: another tab became active).
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(MainViewModel.IsThisPcShown))
            {
                UpdateDrivesList();
                QueueDrivesFit();
            }

            // The Icons button was pressed, or the tiles got another size.
            if (e.PropertyName == nameof(MainViewModel.IsIconView)) ApplyViewMode();
            if (e.PropertyName == nameof(MainViewModel.IconViewSize)) IconSizeChanged();

            // The text of the list got bigger or smaller (Ctrl + wheel, or another tab with another size): so do the columns.
            if (e.PropertyName is nameof(MainViewModel.ListFontSize) or nameof(MainViewModel.ContentFontFamily))
            {
                QueueAutoFit();
                QueueDrivesFit();
            }
        };

        // The drives list of This PC fits its columns to its text too (when it is shown, when its rows change, when the font changes).
        FolderTabViewModel.DriveRowsChanged += QueueDrivesFit;
        DrivesListView.Loaded += (_, _) => QueueDrivesFit();

        VM.Tabs.CollectionChanged += (_, e) => { if (e.Action == NotifyCollectionChangedAction.Add) ResetPlayMode(); };   // a new tab: Slide Show again

        // The info panel under the list follows the items (a folder was loaded, a sort order was applied).
        ((INotifyCollectionChanged)FileListView.Items).CollectionChanged += (_, _) => { QueueInfoUpdate(); QueueAutoFit(); };

        UpdateDrivesList();   // the program starts on This PC
        UpdateInfoPanelVisibility();   // the panel was hidden in an earlier run
        LoadColumnLayout();
        ApplySort(VM.SortColumn, VM.SortAscending);

        FileListView.PreviewKeyDown += IconView_PreviewKeyDown;
        ApplyViewMode();   // the Icons view, if it was on in the last run

        Closing += (_, e) =>
        {
            if (VM.Tabs.Any(t => !t.ConfirmLeavePlaylist())) { e.Cancel = true; return; }   // a playlist with changes that are not saved
            SaveColumnLayout();
            VM.Session.Flush();   // the last file selected is written before the program ends
        };

        VM.Session.Changed += UpdateSessionUi;
        UpdateSessionUi();

        // The lookup of an audio CD (MusicBrainz, in the background) found its titles and cover: every tab that shows that disc reads its
        // tags again and looks for the album cover, and the preview and the details of a selected track follow.
        CdDiscInfo.Updated += discId => Dispatcher.BeginInvoke(new Action(() =>
        {
            foreach (var tab in VM.Tabs) tab.OnCdInfoUpdated(discId);
            ApplyFolderColumns();   // the disc just became known: its folder switches from the file names to Artist, Title, Track Number
            VM.SyncDrivesNow();   // the drive's node and its line on This PC now say "Artist - Album" instead of "Audio CD"
            if (_mediaPreviewItem is { } shown && AudioTagReader.IsCdTrackName(shown.FullPath)) ShowThumbnail(shown);
            QueueInfoUpdate();
        }));

        // An album cover from the internet arrived (OnlineCovers, background): the folder picture of the tab that shows the folder, and the
        // preview of a selected song in it, are looked for again.
        OnlineCovers.Updated += folder => Dispatcher.BeginInvoke(new Action(() =>
        {
            foreach (var tab in VM.Tabs) tab.OnOnlineCoverUpdated(folder);
            if (_mediaPreviewItem is { } shown
                && string.Equals(System.IO.Path.GetDirectoryName(shown.FullPath)?.TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                ShowThumbnail(shown);
        }));

        // A few seconds after the window is on screen: load the media player once in the background (antivirus scan, disk cache).
        ContentRendered += (_, _) =>
        {
            // The first Send to menu of a run took about 7 s on the UI thread (the shell looks up the icon of each SendTo shortcut: its target
            // program is read from the disk); the second takes 64 ms. So the first lookup is done now, in the background, and the shell keeps the answers.
            var sendToWarm = new Thread(() => { try { SendToHelper.GetEntries(); } catch { } }) { IsBackground = true, Name = "SendTo warm-up" };
            sendToWarm.SetApartmentState(ApartmentState.STA);
            sendToWarm.Priority = ThreadPriority.BelowNormal;
            sendToWarm.Start();

            var warmUp = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            warmUp.Tick += (_, _) => { warmUp.Stop(); MediaPlayerLauncher.WarmUpPlayer(); };
            warmUp.Start();

            if (AppSettingsStore.Current.CheckForUpdatesOnStartup) _ = CheckForUpdateAsync();
        };

        // A workspace or session file given on the command line is opened (replacing the tab the program starts with).
        Loaded += (_, _) =>
        {
            if (App.StartupMovedTab != null)
                VM.RestoreTabs(new TabSetFile { Format = WorkspaceStore.WorkspaceFormat, Tabs = { App.StartupMovedTab } }, replace: true);
            else if (App.StartupFile != null) OpenTabSet(App.StartupFile, atStartup: true);
            else if (App.StartupFolder != null) VM.SetTreeRoot(App.StartupFolder);   // a folder on the command line is the root of the tree
            else if (App.StartupSelectFile != null) GoToFile(App.StartupSelectFile);
        };

        // The media player is another program and marks files read while it plays: look again when the window comes back.
        Activated += (_, _) =>
        {
            if (_refreshOnActivate) { _refreshOnActivate = false; RefreshKeepingSelection(); }
            VM.RefreshReadState();
            VM.ReloadBookmarksIfChanged();   // a bookmark added, renamed or removed in Windows Explorer
            VM.SyncDrivesNow();              // a drive mounted or removed meanwhile

            // The player (another process) may have set the preview picture of the selected video while this window was
            // in the background: look for it again now, so it shows without F5 or selecting another file.
            // (The item whose preview is shown is remembered: the list does not report its selection reliably at this moment.)
            if (_mediaPreviewItem is { } shown) ShowThumbnail(shown);
        };

        _titleTimer.Tick += (_, _) =>
        {
            _titleTimer.Stop();
            Title = BaseTitle;
        };
    }

    /// <summary>Selects an item in the list again, e.g. after it was renamed (the list was read again).</summary>
    private void OnSelectPathRequested(string path)
    {
        var item = VM.CurrentItems.FirstOrDefault(i =>
            string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase));
        if (item == null) return;   // not listed (the folders are hidden)

        FileListView.SelectedItem = item;
        FileListView.ScrollIntoView(item);
    }

    /// <summary>A tab is shown again: what was selected in it when it was left is selected again (no focus change: Ctrl+Tab goes on working).</summary>
    private void OnSelectionRestoreRequested(List<string> paths)
    {
        var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        var items = VM.CurrentItems.Where(i => set.Contains(i.FullPath)).ToList();
        if (items.Count == 0) return;   // gone, or not listed yet

        FileListView.SelectedItems.Clear();
        foreach (var i in items) FileListView.SelectedItems.Add(i);
        FileListView.ScrollIntoView(items[0]);
    }

    /// <summary>The files just pasted: all selected, the last one scrolled into view, the list has the focus (so they stand out).</summary>
    private void OnSelectPathsRequested(List<string> paths)
    {
        var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        var items = VM.CurrentItems.Where(i => set.Contains(i.FullPath)).ToList();
        if (items.Count == 0) return;   // not listed (a folder with the folders hidden, a filter)

        FileListView.SelectedItems.Clear();
        foreach (var i in items) FileListView.SelectedItems.Add(i);
        FileListView.ScrollIntoView(items[0]);
        FileListView.Focus();
        if (FileListView.ItemContainerGenerator.ContainerFromItem(items[0]) is ListViewItem c) c.Focus();
    }

    private void OnFolderCreated(FileItemViewModel folder)
    {
        if (VM.CurrentItems.Contains(folder))   // not there when the folders are hidden
        {
            FileListView.SelectedItem = folder;
            FileListView.ScrollIntoView(folder);
        }
        ShowRenameDialog(folder, isNew: true);   // the name of a new folder is asked for, not changed
    }

    // ── Filter bar (the list shows only the names that contain what is typed) ──

    private string[] _filterTerms = Array.Empty<string>();

    /// <summary>The tree header's triangle button: ascending and descending take turns.</summary>
    private void TreeSortDirection_Click(object sender, RoutedEventArgs e) =>
        VM.TreeSortDirectionIndex = VM.TreeSortDirectionIndex == 0 ? 1 : 0;

    private void FilterToggle_Click(object sender, RoutedEventArgs e) => ShowFilterBar(FilterToggle.IsChecked == true);

    // Ctrl+F opens the bar, or, when it is open already, goes back to the text box and selects the text (it never closes the bar:
    // closing clears the filter). Closing is the X, Esc, or the toolbar's Filter button.
    private void ToggleFilterBar() => ShowFilterBar(true);

    /// <summary>Shows or hides the bar. Hiding it clears the filter, so no file stays hidden without the bar saying so.</summary>
    private void ShowFilterBar(bool show, bool focusList = true)
    {
        FilterToggle.IsChecked = show;
        FilterBar.Visibility   = show ? Visibility.Visible : Visibility.Collapsed;

        if (show)
        {
            FilterBox.Focus();
            FilterBox.SelectAll();
        }
        else
        {
            FilterBox.Text = "";   // clears the filter (TextChanged)
            RatingModeBox.SelectedIndex = RatingAny;   // and the rating filter
            DateModeBox.SelectedIndex = DateAny;       // and the date filter
            if (focusList) FileListView.Focus();
        }
    }

    /// <summary>
    /// Alt+Home. When the folder tree has the keyboard focus its focus frame must move with the selection: it stayed on the old folder
    /// ("CD") while This PC was selected, which looked wrong.
    /// </summary>
    private void GoToDefaultFolder()
    {
        bool treeHadFocus = NavigationTree.IsKeyboardFocusWithin;
        VM.GoToDefaultFolder();
        if (!treeHadFocus) return;

        Dispatcher.BeginInvoke(() =>
        {
            var node = NavigationTree.Items.OfType<TreeItemViewModel>().FirstOrDefault(n => n.IsSelected);
            if (node != null && NavigationTree.ItemContainerGenerator.ContainerFromItem(node) is TreeViewItem item)
                item.Focus();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private string _lastFolderKey = "";

    /// <summary>
    /// The filter bar is closed (and the filter cleared) whenever another folder is shown: the user's rule, 2026-10-22, so an old filter is not
    /// forgotten and a folder does not look empty. A setting for it may come later. A re-read of the same folder (F5) keeps the filter.
    /// </summary>
    private void CloseFilterOnFolderChange()
    {
        var path = VM.CurrentPath;
        string key;
        try { key = string.IsNullOrEmpty(path) ? "" : SharedState.Key(path); }   // This PC has no path (Key throws for an empty one: Alt+Home crashed)
        catch { key = path ?? ""; }
        if (key == _lastFolderKey) return;
        _lastFolderKey = key;
        if (FilterBar.Visibility == Visibility.Visible) ShowFilterBar(false, focusList: false);
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Several words: every one of them must be somewhere in the name.
        _filterTerms = FilterBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        _filterMatcher = null;
        ApplyFilter();
    }

    private void FilterApprox_Changed(object sender, RoutedEventArgs e)
    {
        if (FileListView == null) return;   // raised while the window is being built
        _filterMatcher = null;
        ApplyFilter();
    }

    // The name test of the filter: the same as the Search window's (words contained, * and ? for the whole name, "phrases", approximate).
    private Func<string, bool, bool>? _filterMatcher;

    private void FilterClose_Click(object sender, RoutedEventArgs e) => ShowFilterBar(false);

    private void FilterClear_Click(object sender, RoutedEventArgs e)
    {
        FilterBox.Text = "";
        RatingModeBox.SelectedIndex = RatingAny;
        DateModeBox.SelectedIndex = DateAny;
        FilterBox.Focus();
    }

    /// <summary>
    /// Esc in the address bar: what was typed is dropped and the folder shown is back in the box, and the focus goes to the list (so the
    /// next Esc can close the filter bar). Enter navigates, as before (a key binding).
    /// </summary>
    // Tab in the address bar suggests a folder, as in the Command Prompt: the first one that starts with the letters typed after the last backslash,
    // and the next one at every Tab (Shift+Tab goes back). Only real folders. Any other change of the text starts again.
    private List<string>? _tabMatches;
    private int _tabIndex;
    private string _tabText = "";     // what the box held after the last suggestion: the same text means "go on to the next"
    private int _tabVersion;
    private int _tabPending;          // Tab presses that came while the folders were being read

    private async void AddressTab(bool backwards)
    {
        var typed = AddressBar.Text;
        if (_tabMatches != null && typed == _tabText) { StepAddressSuggestion(backwards ? -1 : 1); return; }

        if (_tabReading) { _tabPending += backwards ? -1 : 1; return; }   // a second press while the folders are read: the next one is shown when they are in
        _tabReading = true;
        int version = ++_tabVersion;
        var current = VM.HasFolder && !VM.InArchive ? VM.CurrentPath : null;
        List<string> matches;
        try { matches = await Task.Run(() => FolderCompletion.Suggest(typed, current)); }
        finally { _tabReading = false; }

        int pending = _tabPending;
        _tabPending = 0;
        if (version != _tabVersion || AddressBar.Text != typed || matches.Count == 0) { _tabMatches = null; return; }

        _tabMatches = matches;
        _tabIndex = backwards ? matches.Count - 1 : 0;
        ShowAddressSuggestion();
        if (pending != 0) StepAddressSuggestion(pending);
    }

    private bool _tabReading;

    private void StepAddressSuggestion(int steps)
    {
        if (_tabMatches == null || _tabMatches.Count == 0) return;
        _tabIndex = ((_tabIndex + steps) % _tabMatches.Count + _tabMatches.Count) % _tabMatches.Count;
        ShowAddressSuggestion();
    }

    private void ShowAddressSuggestion()
    {
        _tabText = _tabMatches![_tabIndex];
        AddressBar.Text = _tabText;
        AddressBar.CaretIndex = AddressBar.Text.Length;
    }

    private void AddressBar_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift && AppSettingsStore.Current.TabSuggestsFolders)
        {
            e.Handled = true;
            AddressTab(Keyboard.Modifiers == ModifierKeys.Shift);
            return;
        }
        if (e.Key is Key.Enter or Key.Return && Keyboard.Modifiers == ModifierKeys.Shift)
        {
            // Shift+Enter: only show the item (file or folder) in its folder, without opening or playing it.
            e.Handled = true;
            ShowItemFromAddress();
            KeepAddressCaretAtEnd();
            return;
        }
        if (e.Key is Key.Enter or Key.Return) KeepAddressCaretAtEnd();   // the navigation (a key binding) may spell the text again: the caret must not jump to the start
        if (e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None) return;

        VM.AddressText = VM.CurrentPath;
        FileListView.Focus();
        e.Handled = true;
    }

    /// <summary>When the address bar's text is replaced by the spelled path (Enter or Go), WPF puts the caret at the start: put it back at the end, so the user can go on typing.</summary>
    private void KeepAddressCaretAtEnd() =>
        Dispatcher.BeginInvoke(() => AddressBar.CaretIndex = AddressBar.Text.Length, System.Windows.Threading.DispatcherPriority.Background);

    private void AddressGo_Click(object sender, RoutedEventArgs e) => KeepAddressCaretAtEnd();

    /// <summary>
    /// A path too long for the box: while the box is not being edited, show the END of it (the folder you are in matters more than the drive), not the start.
    /// While the user types or has the caret in it, the box scrolls as usual.
    /// </summary>
    private void AddressBar_ShowEnd(object sender, RoutedEventArgs e)
    {
        if (AddressBar.IsKeyboardFocusWithin) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (!AddressBar.IsKeyboardFocusWithin) AddressBar.ScrollToHorizontalOffset(double.MaxValue);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void FilterBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            // The first Esc clears the text, the next closes the bar.
            if (FilterBox.Text.Length > 0) FilterBox.Text = "";
            else ShowFilterBar(false);
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Down)
        {
            // On to the list (the first item gets selected if nothing is).
            FileListView.Focus();
            if (FileListView.SelectedItem == null && FileListView.Items.Count > 0) FileListView.SelectedIndex = 0;
            (FileListView.ItemContainerGenerator.ContainerFromIndex(Math.Max(0, FileListView.SelectedIndex)) as ListViewItem)?.Focus();
            e.Handled = true;
        }
    }

    /// <summary>Puts the filter on the list's view (a new view for every tab: also called when the sort is applied).</summary>
    private void ApplyFilter()
    {
        if (CollectionViewSource.GetDefaultView(FileListView.ItemsSource) is ListCollectionView view)
        {
            var terms = _filterTerms;
            int mode  = _ratingMode;
            int value = _ratingValue;
            int dateMode = _dateMode;
            DateTime day = _dateValue;

            if (terms.Length == 0 && mode == RatingAny && dateMode == DateAny)
            {
                view.IsLiveFiltering = false;
                view.Filter = null;
            }
            else
            {
                var matcher = _filterMatcher ??= FileSearch.NameMatcher(FilterBox.Text, FilterApproxBox.IsChecked == true);
                view.Filter = o => o is FileItemViewModel item
                                   && (terms.Length == 0 || matcher(item.DisplayName, item.IsDirectory))
                                   && RatingMatches(item.Rating, mode, value)
                                   && DateMatches(item.DateModified, dateMode, day);

                // An item rated (here, in the picture viewer) or changed while the filter is on comes or goes at once.
                bool live = false;
                if (mode != RatingAny)
                {
                    if (!view.LiveFilteringProperties.Contains(nameof(FileItemViewModel.Rating)))
                        view.LiveFilteringProperties.Add(nameof(FileItemViewModel.Rating));
                    live = true;
                }
                if (dateMode != DateAny)
                {
                    if (!view.LiveFilteringProperties.Contains(nameof(FileItemViewModel.DateModified)))
                        view.LiveFilteringProperties.Add(nameof(FileItemViewModel.DateModified));
                    live = true;
                }
                view.IsLiveFiltering = live;
            }
        }
        UpdateFilterCount();
        QueueInfoUpdate();   // "File 3/12" and the count of items follow
    }

    // The rating filter: modes are the order of the choices in RatingModeBox.
    private const int RatingAny = 0, RatingAtLeast = 1, RatingExactly = 2, RatingAtMost = 3, RatingUnrated = 4;
    private int _ratingMode = RatingAny;
    private int _ratingValue = 5;

    private static bool RatingMatches(int? rating, int mode, int value) => mode switch
    {
        RatingAtLeast => rating is { } r && r >= value,
        RatingExactly => rating is { } r && r == value,
        RatingAtMost  => rating is { } r && r <= value,   // an item with no rating is not "at most": it has none
        RatingUnrated => rating == null,
        _             => true,
    };

    private void RatingFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (RatingModeBox == null || RatingValueBox == null || FileListView == null) return;   // raised while the window is being built (the list comes later in the XAML)

        _ratingMode  = Math.Max(0, RatingModeBox.SelectedIndex);
        _ratingValue = RatingValueBox.SelectedIndex + 1;
        RatingValueBox.IsEnabled = _ratingMode is RatingAtLeast or RatingExactly or RatingAtMost;
        ApplyFilter();
    }

    // The date filter ("modified later / earlier than"): modes are the order of the choices in DateModeBox. Only the day counts (no time of
    // day), and the chosen day itself is included in both comparisons.
    private const int DateAny = 0, DateLater = 1, DateEarlier = 2;
    private int _dateMode = DateAny;
    private DateTime _dateValue = DateTime.Today;

    // The chosen moment is a date and a time of day to the minute (no seconds); a file's own seconds are left out, so a file modified at
    // 14:30:45 matches 14:30 in both comparisons.
    private static bool DateMatches(DateTime modified, int mode, DateTime when)
    {
        if (mode == DateAny) return true;
        var m = modified.AddTicks(-(modified.Ticks % TimeSpan.TicksPerMinute));
        return mode == DateLater ? m >= when : m <= when;
    }

    private TimeSpan _timeOfDay;          // the time box, to the minute
    private bool _timeEdited;             // the user changed the time: it is not reset to the mode's default any more
    private bool _settingTime;            // the code writes the box: not an edit

    private static string TimeText(TimeSpan t) => DateTime.Today.Add(t).ToString("t", CultureInfo.CurrentCulture);   // as Windows writes the time (24 h or AM / PM)

    private void SetTimeBox(TimeSpan t)
    {
        _timeOfDay = new TimeSpan(t.Hours, t.Minutes, 0);
        _settingTime = true;
        DateTimeBox.Text = TimeText(_timeOfDay);
        _settingTime = false;
    }

    private void UpdateDateValue() => _dateValue = (DateValuePicker.SelectedDate ?? DateTime.Today).Date + _timeOfDay;

    private void DateFilter_Changed(object sender, EventArgs e)
    {
        if (DateModeBox == null || DateValuePicker == null || DateTimeBox == null || FileListView == null) return;   // raised while the window is being built

        int old = _dateMode;
        _dateMode = Math.Max(0, DateModeBox.SelectedIndex);
        bool show = _dateMode != DateAny;
        DateValuePicker.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        DateTimeBox.Visibility     = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) _timeEdited = false;
        if (show && DateValuePicker.SelectedDate == null) DateValuePicker.SelectedDate = DateTime.Today;   // raises this again with the date

        // Later Than starts at the beginning of the day and Earlier Than at its end, so the whole chosen day is included until the user picks a time.
        if (show && !_timeEdited && (old != _dateMode || DateTimeBox.Text.Length == 0))
            SetTimeBox(_dateMode == DateEarlier ? new TimeSpan(23, 59, 0) : TimeSpan.Zero);

        UpdateDateValue();
        ApplyFilter();
    }

    private void DateTime_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_settingTime) return;
        if (!DateTime.TryParse(DateTimeBox.Text, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out var parsed)) return;   // half typed: wait

        _timeEdited = true;
        _timeOfDay = new TimeSpan(parsed.Hour, parsed.Minute, 0);
        UpdateDateValue();
        ApplyFilter();
    }

    // The theme's small "x" in the box (it clears a text box) sets the time to midnight, 00:00, instead of leaving the box empty.
    private void DateTime_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null && d != DateTimeBox; d = VisualTreeHelper.GetParent(d))
        {
            if (d is not System.Windows.Controls.Primitives.ButtonBase) continue;
            _timeEdited = true;
            SetTimeBox(TimeSpan.Zero);
            UpdateDateValue();
            ApplyFilter();
            e.Handled = true;
            return;
        }
    }

    // Text that is not a time goes back to the last good one.
    private void DateTime_LostFocus(object sender, RoutedEventArgs e) => SetTimeBox(_timeOfDay);

    private void ChangeTime(int minutes)
    {
        _timeEdited = true;
        var t = _timeOfDay + TimeSpan.FromMinutes(minutes);
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        if (t > new TimeSpan(23, 59, 0)) t = new TimeSpan(23, 59, 0);
        SetTimeBox(t);
        UpdateDateValue();
        ApplyFilter();
    }

    private void DateTime_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        int minutes = e.Key switch { Key.Up => 1, Key.Down => -1, Key.PageUp => 60, Key.PageDown => -60, _ => 0 };
        if (minutes == 0) return;
        ChangeTime(minutes);
        e.Handled = true;
    }

    private void DateTime_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!DateTimeBox.IsKeyboardFocused) return;
        ChangeTime(e.Delta > 0 ? 1 : -1);
        e.Handled = true;
    }

    /// <summary>"12 of 125" while a filter (name, rating or date) is on.</summary>
    private void UpdateFilterCount()
    {
        bool on = _filterTerms.Length > 0 || _ratingMode != RatingAny || _dateMode != DateAny;
        FilterCountText.Text = on ? $"{FileListView.Items.Count} of {VM.CurrentItems.Count}" : "";
    }

    // ── Sorting ───────────────────────────────────────────────────────────────

    private SortColumn _sortColumn;
    private bool _sortAscending;

    private void FileListView_HeaderClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader { Column: { } column }) return;
        var info = _layout.FirstOrDefault(c => c.Column == column);
        if (info == null) return;

        // A second click on the same column reverses the order. Rating and expectation start with the highest first.
        bool firstAscending = info.Key is not (SortColumn.Rating or SortColumn.Expectation);
        bool ascending = info.Key != _sortColumn ? firstAscending : !_sortAscending;
        VM.SetSort(info.Key, ascending);   // remembered for this folder; comes back as SortChanged
    }

    // The columns that need the files to be read (tags, length, bitrate, size in pixels).
    private static bool IsTagColumn(SortColumn key) =>
        key is SortColumn.Artist or SortColumn.Title or SortColumn.TrackNumber or SortColumn.Length or SortColumn.Bitrate or SortColumn.VideoBitrate or SortColumn.AudioBitrate or SortColumn.Dimensions
            or SortColumn.ProductName or SortColumn.ProductVersion or SortColumn.DateTaken or SortColumn.Comment or SortColumn.Year;

    private void ApplySort(SortColumn key, bool ascending)
    {
        _sortColumn    = key;
        _sortAscending = ascending;
        UpdateSortButton();

        // The tags of the music files are read only if a column that shows them is in use (shown, or sorted by).
        VM.SetTagColumnsVisible(IsTagColumn(key) || _layout.Any(c => c.Visible && IsTagColumn(c.Key)));

        // The view's sort survives navigation and refresh, and keeps the selection.
        // No sort (None): the view shows the items as they were read, which for an archive is the order stored in it.
        if (CollectionViewSource.GetDefaultView(FileListView.ItemsSource) is ListCollectionView view)
            view.CustomSort = key == SortColumn.None ? null : new FileItemComparer(key, ascending);

        foreach (var info in _layout)
        {
            info.Column.Header = info.Key == key
                ? $"{info.Title} {(ascending ? "▲" : "▼")}"
                : info.Title;
        }

        ApplyFilter();       // a new view (another tab) has no filter yet
    }

    // ── Column layout (which columns are shown, in what order) ────────────────

    private class ColumnInfo
    {
        public SortColumn Key { get; }
        public string Title { get; }
        /// <summary>The name in the header menu and in the Choose Details window (the header itself says <see cref="Title"/>: "#" for the track number).</summary>
        public string MenuTitle { get; }
        public GridViewColumn Column { get; }
        public bool Visible { get; set; }
        public double Width { get; set; }

        public ColumnInfo(SortColumn key, string title, GridViewColumn column, bool visible = true, string? menuTitle = null)
        {
            Key     = key;
            Title   = title;
            MenuTitle = menuTitle ?? title;
            Column  = column;
            Visible = visible;
            Width   = column.Width;
        }
    }

    /// <summary>All columns in display order; hidden ones are kept here but are not in the GridView.</summary>
    private readonly List<ColumnInfo> _layout = new();

    private GridView ListGrid => _detailsGrid ??= (GridView)FileListView.View;   // the Details columns; View is null while the Icons view is on

    private void LoadColumnLayout()
    {
        var saved = ColumnLayoutStore.Load();
        if (saved != null)
        {
            // Saved order first; a column the file does not know (a newer version) goes last.
            var ordered = new List<ColumnInfo>();
            foreach (var state in saved)
            {
                var info = _layout.FirstOrDefault(c => c.Key.ToString() == state.Key);
                if (info == null || ordered.Contains(info)) continue;

                info.Visible = state.Visible;
                if (state.Width >= 20) info.Width = state.Width;
                ordered.Add(info);
            }
            ordered.AddRange(_layout.Except(ordered));

            _layout.Clear();
            _layout.AddRange(ordered);
        }
        EnsureSomeColumnShown();   // a file with no column shown at all counts as "the default columns"

        // What columns.json says is the default: the layout of every folder that has none of its own (see ApplyFolderColumns).
        _defaultColumns = _layout.Select(c => (c.Key, c.Visible)).ToList();

        // A change in the list itself (a header dragged to another place) is a change of this folder's layout.
        ((INotifyCollectionChanged)ListGrid.Columns).CollectionChanged += (_, e) =>
        {
            if (!_applyingColumns && e.Action == NotifyCollectionChangedAction.Move) SaveFolderColumns();
        };

        ApplyColumns();
    }

    /// <summary>The layout of columns.json (order and visibility); the layout of a folder without a layout of its own. Widths are fitted anyway.</summary>
    private List<(SortColumn Key, bool Visible)>? _defaultColumns;

    /// <summary>The columns shown when nothing else says (the first ones of the list in <c>_layout</c>'s constructor, as before there was a choice).</summary>
    private static readonly SortColumn[] BuiltInColumns =
        { SortColumn.Name, SortColumn.DateModified, SortColumn.DateCreated, SortColumn.Type, SortColumn.Size };

    /// <summary>The columns of the default layout (columns.json); the built-in ones if that has none.</summary>
    private List<SortColumn> DefaultShownColumns()
    {
        var keys = _defaultColumns?.Where(c => c.Visible).Select(c => c.Key).ToList();
        return keys is { Count: > 0 } ? keys : BuiltInColumns.ToList();
    }

    /// <summary>
    /// Every column can be hidden, the Name column too (the user's wish 2026-11-14); only "no column at all" is not possible: it counts as
    /// the default columns being shown. Returns true if the default columns were put back.
    /// </summary>
    private bool EnsureSomeColumnShown()
    {
        if (_layout.Any(c => c.Visible)) return false;
        var shown = DefaultShownColumns();
        foreach (var info in _layout) info.Visible = shown.Contains(info.Key);
        return true;
    }

    private bool _applyingColumns;

    /// <summary>
    /// Every folder can have its own columns (which are shown, in what order; kept in the library database). A folder without a layout of
    /// its own shows the default one. Called when another folder or tab is shown; nothing is rebuilt when the columns are the right ones.
    /// </summary>
    private void ApplyFolderColumns()
    {
        if (_defaultColumns == null || (!VM.HasFolder && !VM.InSearch)) return;   // This PC and the like: the file list is not shown, keep what is there

        SyncLayoutFromGrid();
        // Search results: Name, Location (only here), the dates, Type, Size, every time (nothing is saved for a search).
        var wantedShown = VM.InSearch
            ? new List<SortColumn> { SortColumn.Name, SortColumn.Location, SortColumn.DateModified, SortColumn.DateCreated, SortColumn.Type, SortColumn.Size }
            : VM.Shared.TryGetFolderColumnsOrInherited(VM.CurrentPath, out var saved)   // its own, else the nearest parent's
                ? saved.ToList()
                : _defaultColumns.Where(c => c.Visible).Select(c => c.Key).ToList();
        wantedShown.RemoveAll(k => k == SortColumn.Location && !VM.InSearch);   // the Location column belongs to search results only
        // An audio CD: Artist, Title, Track Number, in that order, every time the folder is entered (a template, hard-coded for now; the
        // user may change the columns meanwhile, and nothing is saved for the disc).
        if (!VM.InSearch && CdDiscInfo.IsKnownAudioCd(VM.CurrentPath))   // only when the disc was found: otherwise the folder shows its file names as usual
            wantedShown = new List<SortColumn> { SortColumn.Artist, SortColumn.Title, SortColumn.TrackNumber };
        wantedShown = wantedShown.Where(k => _layout.Any(c => c.Key == k)).ToList();
        if (wantedShown.Count == 0) wantedShown = DefaultShownColumns();   // no column at all counts as the default columns

        var current = _layout.Where(c => c.Visible).Select(c => c.Key).ToList();
        if (current.SequenceEqual(wantedShown.Where(k => _layout.Any(c => c.Key == k)))) return;

        // The shown columns in the wanted order, then the others in the default order.
        var ordered = new List<ColumnInfo>();
        foreach (var key in wantedShown)
            if (_layout.FirstOrDefault(c => c.Key == key) is { } info && !ordered.Contains(info)) ordered.Add(info);
        foreach (var info in ordered) info.Visible = true;
        var rest = _layout.Where(c => !ordered.Contains(c)).ToList();
        foreach (var info in rest) info.Visible = false;
        rest = rest.OrderBy(c => _defaultColumns.FindIndex(d => d.Key == c.Key) is var i && i < 0 ? int.MaxValue : i).ToList();

        _layout.Clear();
        _layout.AddRange(ordered);
        _layout.AddRange(rest);

        _applyingColumns = true;
        try { ApplyColumns(); }
        finally { _applyingColumns = false; }
        QueueAutoFit();
    }

    /// <summary>The user changed the columns here: they are kept for this folder (and only this one).</summary>
    private void SaveFolderColumns()
    {
        if (!VM.HasFolder) return;
        SyncLayoutFromGrid();
        if (CdDiscInfo.IsAudioCdFolder(VM.CurrentPath)) return;   // an audio CD always starts with its template: nothing is kept for the disc
        VM.Shared.SetFolderColumns(VM.CurrentPath, _layout.Where(c => c.Visible).Select(c => c.Key).ToList());
    }

    /// <summary>The columns the folder shown has now become the default one (columns.json), for folders with no layout of their own.</summary>
    private void SetDefaultColumns()
    {
        SyncLayoutFromGrid();
        _defaultColumns = _layout.Select(c => (c.Key, c.Visible)).ToList();
        SaveColumnLayout();
    }

    /// <summary>
    /// The columns and the sort order of the folder shown are kept for it and become those of all the folders below it: they forget their
    /// own, and (because a folder without its own takes its parent's) so do folders made later. Asks first: it replaces what they have.
    /// </summary>
    private void UseColumnsInSubfolders()
    {
        if (!VM.HasFolder || VM.InArchive || VM.InPlaylist) return;

        var answer = MessageBox.Show(this,
            "Do you want all folders below this one to show the columns and the sort order of this folder?\n\n" +
            "The columns and sort orders they have chosen for themselves will be replaced.",
            AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        SaveFolderColumns();                            // this folder keeps these columns for itself ...
        VM.SetSort(VM.SortColumn, VM.SortAscending);    // ... and this sort order
        VM.Shared.ClearSubfolderLayouts(VM.CurrentPath);   // the folders below take them from it
        FlashTitle($"{BaseTitle} - Columns and sort order set for all subfolders");
    }

    /// <summary>The folder shown goes back to the default columns.</summary>
    private void ResetFolderColumns()
    {
        if (!VM.HasFolder) return;
        VM.Shared.SetFolderColumns(VM.CurrentPath, null);
        ApplyFolderColumns();
    }

    private void SaveColumnLayout()
    {
        SyncLayoutFromGrid();

        // columns.json holds the default layout (order and visibility, until "Use These Columns as the Default" changes it) and the widths.
        var states = new List<ColumnState>();
        foreach (var (key, visible) in _defaultColumns ?? _layout.Select(c => (c.Key, c.Visible)).ToList())
            if (_layout.FirstOrDefault(c => c.Key == key) is { } info)
                states.Add(new ColumnState { Key = key.ToString(), Visible = visible, Width = info.Width });
        foreach (var info in _layout.Where(c => !states.Any(s => s.Key == c.Key.ToString())))
            states.Add(new ColumnState { Key = info.Key.ToString(), Visible = info.Visible, Width = info.Width });
        ColumnLayoutStore.Save(states);
    }

    /// <summary>Takes over what the user did in the list itself: dragged a header, resized a column.</summary>
    private void SyncLayoutFromGrid()
    {
        var shown = new List<ColumnInfo>();
        foreach (var column in ListGrid.Columns)
        {
            var info = _layout.FirstOrDefault(c => c.Column == column);
            if (info == null) continue;

            double width = double.IsNaN(column.Width) ? column.ActualWidth : column.Width;
            if (width >= 20) info.Width = width;
            shown.Add(info);
        }

        var hidden = _layout.Where(c => !shown.Contains(c)).ToList();
        _layout.Clear();
        _layout.AddRange(shown);
        _layout.AddRange(hidden);
    }

    /// <summary>Rebuilds the GridView's columns from the layout.</summary>
    private void ApplyColumns()
    {
        ListGrid.Columns.Clear();
        foreach (var info in _layout.Where(c => c.Visible))
        {
            info.Column.Width = info.Width;
            ListGrid.Columns.Add(info.Column);
        }
        ApplySort(_sortColumn, _sortAscending);
    }

    /// <summary>A right-click on a column header shows the column menu, not the file menu.</summary>
    private void FileListView_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        UpdateIconSortMenu();   // "Sort by" in the Icons view, which has no column headers
        _contextOverEmpty = false;
        if (e.CursorLeft < 0) return;   // opened with the keyboard
        _contextOverEmpty = !IsOverListItem();

        // Shift + right-click: the Windows menu at once, as in Explorer (not on a column header).
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && !IsOverColumnHeader())
        {
            e.Handled = true;
            ShowWindowsMenu();
            return;
        }

        var hit = VisualTreeHelper.HitTest(FileListView, Mouse.GetPosition(FileListView));
        for (DependencyObject? d = hit?.VisualHit; d != null && d != FileListView; d = VisualTreeHelper.GetParent(d))
        {
            if (d is not GridViewColumnHeader) continue;

            e.Handled = true;
            ShowColumnMenu();
            return;
        }
    }

    /// <summary>The right-click that opened the list's menu was on the empty part of the list (the Windows menu is then the folder's).</summary>
    private bool _contextOverEmpty;

    private bool IsOverListItem()
    {
        var hit = VisualTreeHelper.HitTest(FileListView, Mouse.GetPosition(FileListView));
        for (DependencyObject? d = hit?.VisualHit; d != null && d != FileListView; d = VisualTreeHelper.GetParent(d))
            if (d is ListViewItem) return true;
        return false;
    }

    private bool IsOverColumnHeader()
    {
        var hit = VisualTreeHelper.HitTest(FileListView, Mouse.GetPosition(FileListView));
        for (DependencyObject? d = hit?.VisualHit; d != null && d != FileListView; d = VisualTreeHelper.GetParent(d))
            if (d is GridViewColumnHeader) return true;
        return false;
    }

    private void ShowColumnMenu()
    {
        SyncLayoutFromGrid();

        var menu = new ContextMenu();
        foreach (var info in _layout.Where(c => c.Key != SortColumn.Location || VM.InSearch))   // Location: search results only
        {
            var item = new MenuItem
            {
                Header      = info.MenuTitle,
                IsCheckable = true,
                IsChecked   = info.Visible
            };
            item.Click += (_, _) =>
            {
                info.Visible = item.IsChecked;
                EnsureSomeColumnShown();   // the last column hidden: the default columns are shown instead
                ApplyColumns();
                SaveColumnLayout();
                SaveFolderColumns();
                QueueAutoFit();   // a column that was just shown gets the width of its text
            };
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        var more = new MenuItem { Header = "More..." };
        more.Click += (_, _) => ShowChooseDetails();
        menu.Items.Add(more);

        var fit = new MenuItem { Header = "Size all columns to fit", InputGestureText = "Ctrl+Num *" };
        fit.Click += (_, _) => AutoFitColumns();
        menu.Items.Add(fit);

        // Each folder remembers its own columns; these two decide what a folder without columns of its own shows.
        menu.Items.Add(new Separator());
        var useDefault = new MenuItem
        {
            Header = "Forget the columns of this folder",
            IsEnabled = VM.HasFolder && VM.Shared.TryGetFolderColumns(VM.CurrentPath, out _),
            ToolTip = "Removes the columns this folder remembers; it then shows the columns of the nearest parent folder that has some, else the default columns"
        };
        useDefault.Click += (_, _) => ResetFolderColumns();
        menu.Items.Add(useDefault);

        var makeDefault = new MenuItem
        {
            Header = "Use these columns as the default",
            ToolTip = "Folders that have no columns of their own will show these columns"
        };
        makeDefault.Click += (_, _) => SetDefaultColumns();
        menu.Items.Add(makeDefault);

        var toSubfolders = new MenuItem
        {
            Header = "Use these columns and sort order in all subfolders",
            IsEnabled = VM.HasFolder && !VM.InArchive && !VM.InPlaylist,
            ToolTip = "Every folder below this one forgets its own columns and sort order and shows the ones of this folder"
        };
        toSubfolders.Click += (_, _) => UseColumnsInSubfolders();
        menu.Items.Add(toSubfolders);

        menu.PlacementTarget = FileListView;
        menu.IsOpen = true;
    }

    private void ShowChooseDetails()
    {
        SyncLayoutFromGrid();

        var dlg = new ChooseDetailsDialog(_layout.Where(c => c.Key != SortColumn.Location || VM.InSearch).Select(c => new ColumnChoice
        {
            Key       = c.Key.ToString(),
            Title     = c.MenuTitle,
            IsVisible = c.Visible,
            Width     = Math.Round(c.Width)
        })) { Owner = this };

        if (dlg.ShowDialog() != true) return;

        var ordered = new List<ColumnInfo>();
        foreach (var choice in dlg.Result)
        {
            var info = _layout.First(c => c.Key.ToString() == choice.Key);
            info.Visible = choice.IsVisible;
            info.Width   = choice.Width;
            ordered.Add(info);
        }
        ordered.AddRange(_layout.Except(ordered));   // a column the window did not offer (Location outside a search) keeps its place

        _layout.Clear();
        _layout.AddRange(ordered);
        EnsureSomeColumnShown();   // none chosen: the default columns
        ApplyColumns();
        SaveColumnLayout();
        SaveFolderColumns();
    }

    // ── Navigation tree ───────────────────────────────────────────────────────

    // ── Font size (Ctrl + mouse wheel, separate for the list and the tree) ────

    /// <summary>The window title: the program's name, and the session's name while one is on.</summary>
    private string BaseTitle => VM.Session.IsActive ? $"{AppInfo.Name} - Session {VM.Session.Name}" : AppInfo.Name;
    private readonly System.Windows.Threading.DispatcherTimer _titleTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private int _wheelDelta;

    private void List_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender == FileListView && ChangeIconSizeByWheel(e)) return;   // the Icons view: the size of the tiles
        ChangeFontSize(e, () => VM.ListFontSize, v => VM.ListFontSize = v, "List");
    }

    private void Tree_PreviewMouseWheel(object sender, MouseWheelEventArgs e) =>
        ChangeFontSize(e, () => VM.TreeFontSize, v => VM.TreeFontSize = v, "Tree");

    private void ChangeFontSize(MouseWheelEventArgs e, Func<double> get, Action<double> set, string what)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        e.Handled = true;   // no scrolling while Ctrl is held

        // One step per wheel notch (120); a touchpad sends many small amounts, so add them up.
        _wheelDelta += e.Delta;
        int steps = _wheelDelta / 120;
        if (steps == 0) return;
        _wheelDelta -= steps * 120;

        set(get() + steps);
        FlashTitle($"{BaseTitle} - {what} font size: {get():0.#} pt");
    }

    /// <summary>Shows a short message in the title bar for a couple of seconds.</summary>
    private void FlashTitle(string text)
    {
        Title = text;
        _titleTimer.Stop();
        _titleTimer.Start();
    }

    // ── Tabs ──────────────────────────────────────────────────────────────────

    private bool _switchingTab;

    private void OnActiveTabChanged()
    {
        // The list now shows the new tab's items, in a new view: give it the tab's sort order.
        ApplySort(VM.SortColumn, VM.SortAscending);

        // The tree creates its nodes later; keep ignoring their selection until it is idle.
        Dispatcher.BeginInvoke(() => _switchingTab = false, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    // ── Rename Tab (the text on the tab; the folder keeps its name) ───────────

    /// <summary>
    /// A right-click on a tab: a small menu made here, in code (a menu with handlers inside the tab strip's item style made the
    /// window fail to load: "Set connectionId threw an exception").
    /// </summary>
    private void TabStrip_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (FindItemUnder<FolderTabViewModel>(e.OriginalSource) is not { } tab) return;
        e.Handled = true;

        var rename = new MenuItem { Header = "Rename tab...", ToolTip = "Change the text on this tab. The name of the folder stays as it is." };
        rename.Click += (_, _) => RenameTab(tab);

        var reset = new MenuItem { Header = "Reset tab name", ToolTip = "Show the name of the folder on this tab again", IsEnabled = tab.CustomTitle != null };
        reset.Click += (_, _) => tab.SetCustomTitle(null);

        // As in Windows Explorer's tab menu (plus Close Tabs to the Left).
        int index = VM.Tabs.IndexOf(tab);
        var close = new MenuItem { Header = "Close tab", InputGestureText = "Ctrl+W" };
        close.Click += (_, _) => VM.CloseTabCommand.Execute(tab);

        var closeOthers = new MenuItem { Header = "Close other tabs", IsEnabled = VM.Tabs.Count > 1 };
        closeOthers.Click += (_, _) => VM.CloseOtherTabs(tab);

        var closeLeft = new MenuItem { Header = "Close tabs to the left", IsEnabled = index > 0 };
        closeLeft.Click += (_, _) => VM.CloseTabsToTheLeft(tab);

        var closeRight = new MenuItem { Header = "Close tabs to the right", IsEnabled = index >= 0 && index < VM.Tabs.Count - 1 };
        closeRight.Click += (_, _) => VM.CloseTabsToTheRight(tab);

        var duplicate = new MenuItem { Header = "Duplicate tab", ToolTip = "Open the same folder in a new tab next to this one" };
        duplicate.Click += (_, _) => VM.DuplicateTab(tab);

        var pickColor = new MenuItem { Header = "Select color for this tab...", ToolTip = "Give this tab a color of its own. It is saved in workspaces and sessions." };
        pickColor.Click += (_, _) =>
        {
            var chosen = TabColorDialog.Ask(this, tab.TabColor, tab.Title);
            if (chosen != null) tab.SetTabColor(chosen);
        };

        var resetColor = new MenuItem { Header = "Reset color for this tab", ToolTip = "Show this tab in the color of the style again", IsEnabled = tab.HasTabColor };
        resetColor.Click += (_, _) => tab.SetTabColor(null);

        var moveOut = new MenuItem
        {
            Header = "Move tab to new window",
            IsEnabled = VM.Tabs.Count > 1 && !tab.InSearch,
            ToolTip = tab.InSearch ? "A search cannot be moved to another window" : "Open this tab in a new window and close it here",
        };
        moveOut.Click += (_, _) => VM.MoveTabToNewWindow(tab);

        new ContextMenu
        {
            Items = { rename, reset, new Separator(), pickColor, resetColor, new Separator(), duplicate, moveOut, close, closeOthers, closeLeft, closeRight },
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint, IsOpen = true,
        };
    }

    /// <summary>
    /// A right-click on the "+" button: the folders that are bookmarks (no files, packed files or playlists, no groups), each once, by
    /// full path (segment by segment, so folders with the same parent stand together), then "Bookmark the Current Folder". A click opens
    /// the folder in a new tab. The bookmarks come from the nodes the tree already holds (nothing is read from the disk here: a disk that
    /// is not connected would make the menu wait); a folder that is not there is grey. No limit: the menu scrolls when it is long.
    /// </summary>
    /// <summary>Right-click on the ".ext" button: the two other extension choices of Settings > File names, as check marks.</summary>
    private void ExtButton_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var settings = AppSettingsStore.Current;

        MenuItem Choice(string header, bool isOn, Action<bool> set)
        {
            var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = isOn, StaysOpenOnClick = false };
            item.Click += (_, _) =>
            {
                set(item.IsChecked);
                AppSettingsStore.Save(settings);
                VM.ExtensionSettingChanged();   // every tab and the tree follow at once
            };
            return item;
        }

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        menu.Items.Add(Choice("Hide extensions for special shell and system file types (recommended)",
            settings.HideShellExtensions, on => settings.HideShellExtensions = on));
        menu.Items.Add(Choice("Always show extensions for files in the folder tree",
            settings.AlwaysShowExtensionsInTree, on => settings.AlwaysShowExtensionsInTree = on));
        menu.IsOpen = true;
    }

    // With Folders on, compressed files and playlists show as folders whatever the choices say, so there is no menu then (a click that
    // changes nothing looks like a fault) and the tooltip does not mention it.
    private void UpdateFoldersTip() =>
        FoldersButton.ToolTip = VM.ShowFolders ? "Show folders in the list" : "Show folders in the list\nRight-click for more choices";

    /// <summary>Right-click on the Folders button: keep compressed files and playlists in the list even when Folders is off, as check marks.</summary>
    private void FoldersButton_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (VM.ShowFolders) return;   // no menu while folders are shown (see UpdateFoldersTip)
        e.Handled = true;
        var settings = AppSettingsStore.Current;

        MenuItem Choice(string header, string tip, bool isOn, Action<bool> set)
        {
            var item = new MenuItem { Header = header, ToolTip = tip, IsCheckable = true, IsChecked = isOn, StaysOpenOnClick = false };
            item.Click += (_, _) =>
            {
                set(item.IsChecked);
                AppSettingsStore.Save(settings);
                VM.FolderListSettingChanged();   // every tab reads its folder again
            };
            return item;
        }

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        menu.Items.Add(Choice("Always show compressed files", "Compressed files (.zip ...) stay in the list when the Folders button is off",
            settings.AlwaysShowCompressedFiles, on => settings.AlwaysShowCompressedFiles = on));
        menu.Items.Add(Choice("Always show playlists", "Playlists (.m3u ...) stay in the list when the Folders button is off",
            settings.AlwaysShowPlaylists, on => settings.AlwaysShowPlaylists = on));
        menu.IsOpen = true;
    }

    private void NewTabButton_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        var node = VM.ActiveTab.BookmarksNode ?? VM.Tabs.Select(t => t.BookmarksNode).FirstOrDefault(n => n != null);
        var folders = new List<BookmarkEntry>();
        if (node != null) CollectBookmarkFolders(node, folders);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        folders = folders.Where(f => seen.Add(f.Target!.TrimEnd('\\'))).ToList();
        folders.Sort((a, b) => ComparePathParts(a.Target!, b.Target!));

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        foreach (var f in folders)
        {
            var path = f.Target!;
            var item = new MenuItem
            {
                Header = path.Replace("_", "__"),   // an underscore would be taken as an access key
                IsEnabled = f.Available,
                ToolTip = f.Available ? null : "This folder is not available (a disk that is not connected?)",
            };
            item.Click += (_, _) => OpenNewTabResponsively(menu, path);
            menu.Items.Add(item);
        }

        if (folders.Count > 0) menu.Items.Add(new Separator());
        var add = new MenuItem
        {
            Header = "Bookmark the current folder", InputGestureText = "Ctrl+D", IsEnabled = VM.HasFolder,
            ToolTip = "Add the folder shown in this tab to your bookmarks",
        };
        add.Click += (_, _) => AddBookmarks(new[] { VM.CurrentPath });
        menu.Items.Add(add);

        menu.IsOpen = true;
    }

    /// <summary>
    /// Opens a folder in a new tab from a menu: the menu is closed and the wait cursor shown FIRST, and the work (a big folder can take many seconds, on the
    /// window's thread) starts only when the window has been redrawn without the menu. The cursor stays until the tab is shown.
    /// </summary>
    private void OpenNewTabResponsively(ContextMenu menu, string path)
    {
        menu.IsOpen = false;
        Mouse.OverrideCursor = Cursors.Wait;
        Dispatcher.BeginInvoke(() =>
        {
            try { VM.OpenNewTab(path, activate: true); }
            finally
            {
                // Cleared right after the new tab has been laid out and drawn (Loaded runs after Render; ApplicationIdle could wait for a busy window).
                Dispatcher.BeginInvoke(() => Mouse.OverrideCursor = null, System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private static void CollectBookmarkFolders(TreeItemViewModel parent, List<BookmarkEntry> into)
    {
        foreach (var child in parent.Children)
        {
            if (child.Bookmark is not { } b) continue;
            if (b.IsGroup) CollectBookmarkFolders(child, into);
            else if (b.Target != null && !b.IsFile) into.Add(b);
        }
    }

    /// <summary>Compares two paths one folder name at a time, so a folder comes right before its subfolders ("C:\" then "C:\A" then "C:\A\B" then "C:\A B").</summary>
    private static int ComparePathParts(string a, string b)
    {
        var pa = a.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var pb = b.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < Math.Min(pa.Length, pb.Length); i++)
        {
            int c = string.Compare(pa[i], pb[i], StringComparison.CurrentCultureIgnoreCase);
            if (c != 0) return c;
        }
        return pa.Length.CompareTo(pb.Length);
    }

    /// <summary>F2 with a tab clicked (the tab strip has the focus) renames that tab, as F2 renames a file in the list.</summary>
    private void TabStrip_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F2) return;
        e.Handled = true;
        RenameTab(VM.ActiveTab);
    }

    private void RenameTab(FolderTabViewModel tab)
    {
        var dlg = new InputDialog("Rename tab", "Name of the tab:", tab.TitleForEditing,
            hint: "This only changes the text on the tab, not the name of the folder. Leave it empty to show the name of the folder again.")
            { Owner = this, Width = 520 };
        if (dlg.ShowDialog() == true) tab.SetCustomTitle(dlg.InputText);   // saved in a workspace or session with the rest
    }

    private void TabStrip_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Middle-click closes a tab, as in a browser.
        if (e.ChangedButton != MouseButton.Middle) return;
        if (FindItemUnder<FolderTabViewModel>(e.OriginalSource) is { } tab)
        {
            VM.CloseTabCommand.Execute(tab);
            e.Handled = true;
        }
    }

    // Drag a tab sideways to reorder; it moves along with the mouse.
    private FolderTabViewModel? _dragTab;
    private Point _dragStart;

    private void TabStrip_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragTab = null;
        if (IsOverButton(e.OriginalSource)) return;   // the close button is a click, not a drag

        _dragTab   = FindItemUnder<FolderTabViewModel>(e.OriginalSource);
        _dragStart = e.GetPosition(TabStrip);
    }

    private void TabStrip_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragTab == null || e.LeftButton != MouseButtonState.Pressed) return;

        var pos = e.GetPosition(TabStrip);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var tab = _dragTab;
        _dragTab = null;
        DragDrop.DoDragDrop(TabStrip, new DataObject(typeof(FolderTabViewModel), tab), DragDropEffects.Move);
    }

    private void TabStrip_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
        if (e.Data.GetData(typeof(FolderTabViewModel)) is not FolderTabViewModel dragged)
        {
            HoverSwitchTab(e);   // files dragged over another tab: it becomes the active one, so they can be dropped there
            return;
        }
        e.Effects = DragDropEffects.Move;

        if (FindItemUnder<FolderTabViewModel>(e.OriginalSource) is not { } target || target == dragged) return;
        if (TabStrip.ItemContainerGenerator.ContainerFromItem(target) is not FrameworkElement targetBox ||
            TabStrip.ItemContainerGenerator.ContainerFromItem(dragged) is not FrameworkElement draggedBox) return;

        // Swap only when the mouse is over the spot the dragged tab would then occupy.
        // Otherwise it would jump back and forth when the tabs differ in width.
        double x      = e.GetPosition(TabStrip).X;
        double left   = targetBox.TranslatePoint(new Point(0, 0), TabStrip).X;
        double right  = left + targetBox.ActualWidth;
        int    from   = VM.Tabs.IndexOf(dragged);
        int    to     = VM.Tabs.IndexOf(target);
        bool   movesRight = to > from;

        double newLeft  = movesRight ? right - draggedBox.ActualWidth : left;
        double newRight = newLeft + draggedBox.ActualWidth;
        if (x < newLeft || x > newRight) return;

        VM.Tabs.Move(from, to);
    }

    private FolderTabViewModel? _hoverTab;
    private System.Windows.Threading.DispatcherTimer? _hoverTabTimer;

    /// <summary>
    /// Files or folders dragged (left or right button) over a tab that is not the active one: after a short wait that tab is made the
    /// active one. Off with Settings > Drag and Drop > Disable Internal Drag and Drop.
    /// </summary>
    private void HoverSwitchTab(DragEventArgs e)
    {
        var tab = !Helpers.AppSettingsStore.Current.DisableInternalDragDrop && e.Data.GetDataPresent(DataFormats.FileDrop)
                  ? FindItemUnder<FolderTabViewModel>(e.OriginalSource) : null;
        if (tab == null || tab == VM.ActiveTab) { StopHoverTab(); return; }
        if (tab == _hoverTab) return;

        StopHoverTab();
        _hoverTab = tab;
        _hoverTabTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _hoverTabTimer.Tick += (_, _) =>
        {
            var target = _hoverTab;
            StopHoverTab();
            if (target != null && VM.Tabs.Contains(target)) VM.ActiveTab = target;
        };
        _hoverTabTimer.Start();
    }

    private void TabStrip_DragLeave(object sender, DragEventArgs e) => StopHoverTab();

    private void StopHoverTab()
    {
        _hoverTabTimer?.Stop();
        _hoverTabTimer = null;
        _hoverTab = null;
    }

    private static bool IsOverButton(object source)
    {
        for (var d = source as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase) return true;
            if (d is ListBoxItem) break;
        }
        return false;
    }

    private void FileListView_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        // A click on the empty part of the list gives the list the keyboard focus (it stayed in the tree after a click there, so Ctrl+V,
        // Ctrl+C, Delete ... did nothing). Not for the header or a scroll bar, which have their own handling.
        if (e.ChangedButton is MouseButton.Left or MouseButton.Right && !FileListView.IsKeyboardFocusWithin
            && FindItemUnder<FileItemViewModel>(e.OriginalSource) == null && !IsHeaderOrScrollBar(e.OriginalSource))
            FileListView.Focus();

        // Middle-click on a folder opens it in a new tab, behind the current one.
        if (e.ChangedButton != MouseButton.Middle) return;
        if (FindItemUnder<FileItemViewModel>(e.OriginalSource) is { IsDirectory: true } folder)
        {
            VM.OpenNewTab(folder.FullPath, activate: false);
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // F1: the help, from wherever the focus is.
        if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
        {
            HelpFiles.OpenHelp(AppInfo.Name);
            e.Handled = true;
            return;
        }

        // The Play / Pause key of the keyboard (not every keyboard has one): with the Play bar closed it opens the bar, as Ctrl+P does;
        // with the bar open it is a click on the bar's Play / Pause button. (Once a media player is in front it gets the key itself.)
        if ((e.Key == Key.MediaPlayPause || e.Key == Key.Play) && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (PlayBar.Visibility != Visibility.Visible) ShowPlayBar(true);
            else PlayButton_Click(PlayButton, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        // The Previous / Next Track keys of the keyboard: the Play bar's Previous File / Next File buttons, when the bar is open
        // (with the bar closed the keys are left alone).
        if ((e.Key == Key.MediaPreviousTrack || e.Key == Key.MediaNextTrack) && Keyboard.Modifiers == ModifierKeys.None
            && PlayBar.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.MediaPreviousTrack) PlayPrevious_Click(PlayPreviousButton, new RoutedEventArgs());
            else                                 PlayNext_Click(PlayNextButton, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        // Alt+Up: up one level, from wherever the focus is (the tree, the list and a combo box would each take the key for themselves).
        // With Alt held WPF reports the key as Key.System and the real key as SystemKey.
        if ((e.Key == Key.System ? e.SystemKey : e.Key) == Key.Up && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (VM.UpCommand.CanExecute(null)) VM.UpCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Backspace is the same as Alt+Up, from wherever the focus is, except where it deletes a letter (a text box, an editable combo box).
        if (e.Key == Key.Back && Keyboard.Modifiers == ModifierKeys.None
            && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox)
            && !(Keyboard.FocusedElement is System.Windows.Controls.ComboBox { IsEditable: true }))
        {
            if (VM.UpCommand.CanExecute(null)) VM.UpCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Ctrl+H: show / hide the hidden items. With the folder tree in focus it is the hidden folders of the tree (the line under the tree),
        // anywhere else the hidden files and folders of the list (the line under the list). It toggles: a second press hides them again.
        if (e.Key == Key.H && Keyboard.Modifiers == ModifierKeys.Control
            && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.PasswordBox))
        {
            e.Handled = true;
            if (NavigationTree.IsKeyboardFocusWithin)
            {
                if (VM.HasTreeHiddenFolders) { VM.ToggleTreeHiddenCommand.Execute(null); TreeHiddenLink_Click(this, new RoutedEventArgs()); }
                else FlashTitle("No hidden folders in this folder");
            }
            else if (VM.HasFolder)
            {
                if (VM.HasHiddenItems) { VM.ToggleHiddenCommand.Execute(null); ListHiddenLink_Click(this, new RoutedEventArgs()); }
                else FlashTitle("No hidden items in this folder");
            }
            return;
        }

        // Ctrl+Tab: the list would take it for moving the focus out of it.
        if (e.Key == Key.Tab && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? VM.PreviousTabCommand : VM.NextTabCommand).Execute(null);
            e.Handled = true;
        }
        // Esc closes the filter bar (and so clears the filter) from anywhere: the file list, the tree, the tabs ... Not from the filter box,
        // whose first Esc only clears its text, and not from the address bar, which keeps its own Esc. The focus stays where it is.
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && FilterBar.Visibility == Visibility.Visible
                 && !FilterBox.IsKeyboardFocusWithin && !AddressBar.IsKeyboardFocusWithin)
        {
            ShowFilterBar(false, focusList: false);
            e.Handled = true;
        }
        // Search results: the first Esc stops a search that is still going, the next one closes the tab (same as the button above the list).
        else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && VM.InSearch
                 && !FilterBox.IsKeyboardFocusWithin && !AddressBar.IsKeyboardFocusWithin)
        {
            SearchCancelOrClose();
            e.Handled = true;
        }
        // F6: into the address bar with its text selected, as in Explorer.
        else if (e.Key == Key.F6 && Keyboard.Modifiers == ModifierKeys.None)
        {
            AddressBar.Focus();
            AddressBar.SelectAll();
            e.Handled = true;
        }
        // Ctrl+A: select everything in the file list, whichever control has the focus (the tree, a tab, the toolbar ...). A text box keeps
        // its own Ctrl+A (select its text). The list gets the focus, so Ctrl+C / Ctrl+X / Delete that follow act on the files, not on the tree.
        else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control
                 && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.TextBoxBase or PasswordBox)
                 && FileListView.IsVisible && FileListView.Items.Count > 0)
        {
            if (!FileListView.IsKeyboardFocusWithin) FileListView.Focus();
            FileListView.SelectAll();
            e.Handled = true;
        }
        // Ctrl + numeric star: size all columns to fit (the same as the header menu's item), in Details view only.
        else if (e.Key == Key.Multiply && Keyboard.Modifiers == ModifierKeys.Control
                 && Keyboard.FocusedElement is not (System.Windows.Controls.Primitives.TextBoxBase or PasswordBox)
                 && FileListView.IsVisible && FileListView.View != null)
        {
            AutoFitColumns();
            e.Handled = true;
        }
        // The Icons view: the same keys change the size of the tiles.
        else if (Keyboard.Modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift) && ChangeIconSizeByKey(e))
        {
            e.Handled = true;
        }
        // Ctrl + plus / minus / 0: font size of the tree (when it has the focus) or else of the list, like Ctrl + mouse wheel; 0 = back to the default.
        else if (Keyboard.Modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift)
                 && e.Key is Key.OemPlus or Key.Add or Key.OemMinus or Key.Subtract or Key.D0 or Key.NumPad0)
        {
            bool tree = NavigationTree.IsKeyboardFocusWithin;
            int step = e.Key is Key.OemPlus or Key.Add ? 1 : e.Key is Key.OemMinus or Key.Subtract ? -1 : 0;
            double now = tree ? VM.TreeFontSize : VM.ListFontSize;
            double value = step == 0 ? AppSettings.DefaultFontSize : now + step;
            if (tree) VM.TreeFontSize = value; else VM.ListFontSize = value;
            FlashTitle($"{BaseTitle} - {(tree ? "Tree" : "List")} font size: {(tree ? VM.TreeFontSize : VM.ListFontSize):0.#} pt");
            e.Handled = true;
        }
    }

    private bool _autoFitQueued;

    /// <summary>
    /// Sizes the columns to their text once the current burst of changes is over (a folder fills the list item by item, the tags
    /// come later). Switched on and off by <see cref="AppSettings.AutoFitColumns"/>.
    /// </summary>
    private void QueueAutoFit()
    {
        if (_autoFitQueued || !AppSettingsStore.Current.AutoFitColumns) return;
        if (FolderTabViewModel.FileWorkRunning) return;   // a copy / delete is going on: the widths stay, and one fit comes when it is over (FileWorkEnded)
        _autoFitQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _autoFitQueued = false;
            AutoFitColumns(automatic: true);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>
    /// Gives each shown column the width of its widest text (header included), growing or shrinking it. Ctrl + numeric plus does it
    /// by hand (and saves the layout); <paramref name="automatic"/> is the same after a folder was read or the font size changed:
    /// it only sets the widths (the layout is saved with the next change and when the window closes).
    /// </summary>
    private void AutoFitColumns(bool automatic = false)
    {
        if (!automatic) SyncLayoutFromGrid();
        if (!FileListView.IsLoaded) return;

        // Measured in the style of the unread files (bold and/or italic, as set in Settings): they are the widest.
        var unread = UnreadStyle.Instance;
        var typeface = new Typeface(FileListView.FontFamily,
                                    unread.Style == FontStyles.Italic ? FontStyles.Italic : FileListView.FontStyle,
                                    unread.Weight == FontWeights.Bold ? FontWeights.Bold : FileListView.FontWeight, FileListView.FontStretch);
        double dpi = VisualTreeHelper.GetDpi(FileListView).PixelsPerDip;

        double TextWidth(string text) => string.IsNullOrEmpty(text) ? 0 :
            new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
                              FileListView.FontSize, Brushes.Black, new NumberSubstitution(),
                              TextFormattingMode.Display, dpi).WidthIncludingTrailingWhitespace;

        var sizeConverter = new FileSizeConverter();
        string Cell(ColumnInfo col, FileItemViewModel item) => col.Key switch
        {
            SortColumn.Name         => item.DisplayName,
            SortColumn.DateModified => Converters.DateTimeConverter.Format(item.DateModified),
            SortColumn.DateCreated  => Converters.DateTimeConverter.Format(item.DateCreated),
            SortColumn.DateTaken    => item.DateTakenText,
            SortColumn.Location     => item.Location,
            SortColumn.Type         => item.TypeName,
            SortColumn.Size         => sizeConverter.Convert(item.Size, typeof(string), null!, CultureInfo.CurrentCulture) as string ?? "",
            SortColumn.Length       => item.LengthText,
            SortColumn.Bitrate      => item.BitrateText,
            SortColumn.VideoBitrate => item.VideoBitrateText,
            SortColumn.AudioBitrate => item.AudioBitrateText,
            SortColumn.Dimensions   => item.DimensionsText,
            SortColumn.ProductName  => item.ProductName,
            SortColumn.ProductVersion => item.ProductVersion,
            SortColumn.Comment      => item.Comment,
            SortColumn.Year         => item.Year,
            SortColumn.Artist      => item.Artist,
            SortColumn.Title        => item.Title,
            SortColumn.TrackNumber  => item.TrackText,
            SortColumn.Rating       => item.RatingText,
            SortColumn.Expectation  => item.ExpectationText,
            _                       => ""
        };

        foreach (var col in _layout.Where(c => c.Visible))
        {
            // The header gets room for the sort arrow too, so sorting does not clip it.
            // A right-aligned header (Size, #) needs a little more: it has the template's margin on the right and was cut off on the left ("# ▲" showed only "▲").
            double width = TextWidth(col.Title + " ▲") + 16 + (col.Key is SortColumn.Size or SortColumn.TrackNumber ? 14 : 0);

            // Only the longest texts are measured (by number of characters): a folder of thousands of files would take too long
            // otherwise, and the widest text is among the longest.
            var longest = VM.CurrentItems.Select(item => Cell(col, item)).Where(t => t.Length > 0).Distinct()
                              .OrderByDescending(t => t.Length).Take(30);
            foreach (var text in longest)
            {
                // Cell padding (a little more for the slant of italic letters); the Name cell also holds the icon (it follows the list's font
                // size: 16 px or more) and its 5 px margin, the Size cell has the 11 px right margin of its template (it was cut off: "940.6 KI").
                double w = TextWidth(text) + 16 + (col.Key == SortColumn.Name ? IconHelper.ListIconSize + 5 : 0) + (col.Key is SortColumn.Size or SortColumn.TrackNumber ? 11 : 0);
                if (w > width) width = w;
            }

            // The Name column always gets the full width of the longest name (the user's rule: a file name is shown completely; a bar
            // scrolls sideways when the columns are wider than the window). Only a long comment is capped (an AI video can hold hundreds
            // of characters there): 40 % of the list in the automatic fit, 3000 px in the user's own "Size All Columns to Fit".
            if (col.Key == SortColumn.Comment)
                width = Math.Min(width, automatic ? Math.Max(300, FileListView.ActualWidth * 0.4) : 3000);

            col.Width = Math.Ceiling(width);
        }

        if (automatic)
        {
            foreach (var col in _layout.Where(c => c.Visible)) col.Column.Width = col.Width;   // no rebuild of the columns, no save
            return;
        }

        ApplyColumns();
        SaveColumnLayout();
    }

    /// <summary>The data item of the list or tab row the mouse is over, or null.</summary>
    private static bool IsHeaderOrScrollBar(object source)
    {
        for (var d = source as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
            if (d is GridViewColumnHeader or System.Windows.Controls.Primitives.ScrollBar) return true;
        return false;
    }

    private static T? FindItemUnder<T>(object source) where T : class
    {
        for (var d = source as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is ListBoxItem { DataContext: T item }) return item;   // ListViewItem is a ListBoxItem
        }
        return null;
    }

    // ── Menu ──────────────────────────────────────────────────────────────────

    private void MenuCreateShortcut_Click(object sender, RoutedEventArgs e) =>
        new CreateShortcutWindow { Owner = this }.ShowDialog();

    private void MenuSettings_Click(object sender, RoutedEventArgs e) => OpenSettings(showPlay: false);

    /// <summary>Right-click on Include subfolders > Settings: the settings window opens at the Play group (how Random order picks a file).</summary>
    private void PlaySubfoldersSettings_Click(object sender, RoutedEventArgs e) => OpenSettings(showPlay: true);

    private void OpenSettings(bool showPlay)
    {
        var window = new SettingsWindow { Owner = this };
        if (showPlay) window.ShowPlayGroup();
        // The list of hidden extensions may have changed: read the folder again.
        if (window.ShowDialog() == true)
        {
            VM.RefreshCommand.Execute(null);
            VM.UnreadStyleRuleChanged();    // so may the folders where unread files get their own font
            UpdateFileButtons();
            VM.FontFamilyChanged();       // the font of the list and the tree may have changed
            VM.ExtensionSettingChanged();   // "Hide extensions for known file types" may have changed: every tab and the button follow
            VM.FileTypeIconsChanged();      // so may the file type definitions (names are worked out again just above, icons here)
            QueueInfoUpdate();              // so may the warning about hidden items that are not selected
        }
    }

    private void MenuHelp_Click(object sender, RoutedEventArgs e) => HelpFiles.OpenHelp(AppInfo.Name);

    private void MenuAbout_Click(object sender, RoutedEventArgs e) =>
        new AboutWindow { Owner = this }.ShowDialog();

    // The release page of a newer version found by the startup check; the menu item opens it.
    private string? _updateReleasePageUrl;

    /// <summary>Asks GitHub Releases once, in the background (fails silently when offline); a newer version shows the item at the
    /// right end of the menu bar. Nothing is downloaded or installed. The version is read like the About window does.</summary>
    private async Task CheckForUpdateAsync()
    {
        var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        var result = await GitHubUpdateChecker.CheckAsync("SweWolf", "SwewolfFileExplorer", current);
        if (result is not { IsUpdateAvailable: true } || !IsLoaded) return;
        _updateReleasePageUrl = result.ReleasePageUrl;
        NewVersionMenuItem.Header = $"Version {result.LatestVersion} available";
        NewVersionMenuItem.Visibility = Visibility.Visible;
    }

    private void NewVersion_Click(object sender, RoutedEventArgs e)
    {
        if (_updateReleasePageUrl is { Length: > 0 } url && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    // Errors only are logged (LogFiles): what the program could not do, so the user can look into it afterwards.
    private void MenuOpenLogFile_Click(object sender, RoutedEventArgs e)
    {
        if (!System.IO.File.Exists(LogFiles.ErrorsLogFile))
        {
            MessageBox.Show(this, "There is no log file yet: nothing has gone wrong.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try { Process.Start(new ProcessStartInfo(LogFiles.ErrorsLogFile) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, $"Cannot open the log file: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void MenuOpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(LogFiles.LogFolder);
            // Shown in a new tab of this program; Windows' own Explorer is only the fallback.
            try { VM.OpenNewTab(LogFiles.LogFolder, activate: true); }
            catch { Process.Start("explorer.exe", $"\"{LogFiles.LogFolder}\""); }
        }
        catch (Exception ex) { MessageBox.Show(this, $"Cannot open the log folder: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    // ── Workspaces and sessions ───────────────────────────────────────────────

    /// <summary>
    /// Lists the saved workspaces or sessions at the bottom of the Workspace / Session menu, below its last separator (one click opens
    /// one; the session in use has a check mark). Made each time the menu opens: the ones from the last time are taken away first.
    /// Deleting, renaming and the folder are in the Workspace Manager / Session Manager.
    /// </summary>
    private void FillSavedList(MenuItem menu, StoreKind kind, string? checkedName)
    {
        for (int i = menu.Items.Count - 1; i >= 0; i--)
            if (menu.Items[i] is FrameworkElement { Tag: "saved" }) menu.Items.RemoveAt(i);

        var names = WorkspaceStore.Names(kind);
        if (names.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = kind == StoreKind.Workspace ? "(No workspaces saved)" : "(No sessions saved)", IsEnabled = false, Tag = "saved" });
            return;
        }

        foreach (var name in names)
        {
            var item = new MenuItem
            {
                Header    = name.Replace("_", "__"),   // a single underscore would be an access key
                IsChecked = string.Equals(name, checkedName, StringComparison.OrdinalIgnoreCase),
                Tag       = "saved",
            };
            item.Click += (_, _) => OpenTabSet(WorkspaceStore.PathFor(kind, name));
            menu.Items.Add(item);
        }
    }

    /// <summary>Asks for a name (it becomes a file name), starting with <paramref name="suggestion"/>. Null if canceled.</summary>
    private string? AskName(string title, string prompt, string suggestion = "")
    {
        var dialog = new InputDialog(title, prompt, suggestion, WorkspaceStore.CheckName) { Owner = this };
        return dialog.ShowDialog() == true ? dialog.InputText.Trim() : null;
    }

    private bool Confirm(string text) =>
        MessageBox.Show(this, text, AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    // The workspace opened or saved last in this run: Save Workspace suggests its name again (a workspace that exists asks before it is replaced).
    private string? _lastWorkspaceName;
    private string? _lastWorkspaceFile;   // its file (also one opened from the command line, wherever it lies): "Create shortcut to workspace" needs it

    /// <summary>
    /// The name Save Workspace starts with: the workspace opened or saved last, else (none yet in this run) the name of the tab
    /// that is open, without what a file name cannot hold.
    /// </summary>
    private string SuggestedWorkspaceName()
    {
        var name = _lastWorkspaceName ?? VM.ActiveTab.Title ?? "";
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        return new string(name.Where(c => Array.IndexOf(invalid, c) < 0).ToArray()).Trim();
    }

    private void WorkspaceSave_Click(object sender, RoutedEventArgs e)
    {
        var name = AskName("Save workspace", "Name of the workspace:", SuggestedWorkspaceName());
        if (name == null) return;

        var file = WorkspaceStore.PathFor(StoreKind.Workspace, name);
        if (System.IO.File.Exists(file) && !Confirm($"A workspace named \"{name}\" already exists. Do you want to replace it?"))
            return;

        if (WorkspaceStore.Write(file, StoreKind.Workspace, VM.CaptureState()))
        {
            _lastWorkspaceName = name;
            _lastWorkspaceFile = file;
            FlashTitle($"{BaseTitle} - Workspace saved: {name}");
        }
        else
            MessageBox.Show(this, $"The workspace could not be saved to:\n{file}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void SessionStart_Click(object sender, RoutedEventArgs e)
    {
        var name = AskName("Start new session", "Name of the session:");
        if (name == null) return;

        var file = WorkspaceStore.PathFor(StoreKind.Session, name);
        if (System.IO.File.Exists(file) && !Confirm($"A session named \"{name}\" already exists. Do you want to replace it with the tabs that are open now?"))
            return;

        VM.Session.Start(file);   // writes the open tabs at once, then keeps the file up to date
        if (!System.IO.File.Exists(file))
        {
            VM.Session.Stop();
            MessageBox.Show(this, $"The session could not be saved to:\n{file}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SessionStop_Click(object sender, RoutedEventArgs e) => VM.Session.Stop();

    private void WorkspaceOpenFile_Click(object sender, RoutedEventArgs e) => OpenTabSetFromDialog(StoreKind.Workspace);
    private void SessionOpenFile_Click(object sender, RoutedEventArgs e)   => OpenTabSetFromDialog(StoreKind.Session);

    private void OpenTabSetFromDialog(StoreKind kind)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title            = kind == StoreKind.Workspace ? "Open workspace" : "Open session",
            Filter           = "Workspace and session files (*.json)|*.json|All files (*.*)|*.*",
            InitialDirectory = WorkspaceStore.Folder(kind),
        };
        if (dialog.ShowDialog(this) == true) OpenTabSet(dialog.FileName);
    }

    // The folder of the saved workspaces / sessions is shown in a new tab of this program (not in Windows Explorer).
    private void ShowFolder(StoreKind kind)
    {
        try
        {
            var folder = WorkspaceStore.Folder(kind);
            System.IO.Directory.CreateDirectory(folder);
            VM.OpenNewTab(folder, activate: true);
        }
        catch { }
    }

    private bool DeleteSaved(StoreKind kind, string name, Window? owner = null)
    {
        owner ??= this;
        string what = kind == StoreKind.Workspace ? "workspace" : "session";
        if (MessageBox.Show(owner, $"Do you want to delete the {what} \"{name}\"?", "Confirm delete", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return false;

        if (kind == StoreKind.Session && string.Equals(VM.Session.Name, name, StringComparison.OrdinalIgnoreCase))
            VM.Session.Stop();

        if (!WorkspaceStore.Delete(kind, name))
        {
            MessageBox.Show(owner, $"The {what} could not be deleted.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    // ── Workspace Manager / Session Manager ───────────────────────────────────

    private void WorkspaceManager_Click(object sender, RoutedEventArgs e) => ShowTabSetManager(StoreKind.Workspace);
    private void SessionManager_Click(object sender, RoutedEventArgs e)   => ShowTabSetManager(StoreKind.Session);

    private void ShowTabSetManager(StoreKind kind)
    {
        var manager = new TabSetManagerWindow(kind,
            inUse:  () => kind == StoreKind.Session && VM.Session.IsActive ? VM.Session.Name : null,
            rename: (owner, name) => RenameSaved(owner, kind, name),
            delete: (owner, name) => DeleteSaved(kind, name, owner),
            move:   (owner, name) => MoveSavedToVolume(owner, kind, name)) { Owner = this };
        manager.ShowDialog();

        if (manager.Action == ManagerAction.None) return;
        if (manager.Action == ManagerAction.ShowFolder) { ShowFolder(kind); return; }

        var name = manager.SelectedName;
        if (string.IsNullOrEmpty(name)) return;
        var file = WorkspaceStore.PathFor(kind, name);
        if (manager.Action == ManagerAction.Open) OpenTabSet(file);
        else ShortcutToTabSet(file, kind == StoreKind.Workspace ? "Workspace" : "Session");
    }

    /// <summary>
    /// "Move to Volume...": moves the file of a saved workspace or session to a folder the user chooses on any drive (the drive of
    /// most of its tabs is where the folder box starts). Paths on the drive the file ends up on lose their drive letter (see
    /// <see cref="WorkspaceStore.Write"/>), so the drive may have another letter on another computer. Questions: a session in use must
    /// be stopped first; tabs on other drives keep their full paths (warning); a file with that name in the folder (replace?).
    /// The program does not remember where the file went: it is opened by starting the program with the file. True if it was moved.
    /// </summary>
    private bool MoveSavedToVolume(Window owner, StoreKind kind, string name)
    {
        string what = kind == StoreKind.Workspace ? "workspace" : "session";
        string caption = $"Move {(kind == StoreKind.Workspace ? "workspace" : "session")} to volume";
        var file = WorkspaceStore.PathFor(kind, name);

        var data = WorkspaceStore.Read(file, out _, out var error);
        if (data == null)
        {
            MessageBox.Show(owner, $"The {what} \"{name}\" cannot be read:\n{error}", caption, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // A session that is in use is recorded all the time: it has to be stopped before its file can leave.
        bool inUse = kind == StoreKind.Session && VM.Session.IsActive && string.Equals(VM.Session.Name, name, StringComparison.OrdinalIgnoreCase);
        if (inUse && MessageBox.Show(owner,
                $"The session \"{name}\" is in use now.\n\nDo you want to stop using this session now, so that its file can be moved?",
                caption, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK)
            return false;

        // The folder box starts at the root of the drive where most of the tabs are.
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = $"Choose the folder for the {what} \"{name}\"" };
        var start = WorkspaceStore.MostUsedDrive(data);
        if (start != null && System.IO.Directory.Exists(start)) dialog.InitialDirectory = start;
        if (dialog.ShowDialog(owner) != true) return false;

        var folder = dialog.FolderName;
        var destFile = System.IO.Path.Combine(folder, name + ".json");
        if (string.Equals(System.IO.Path.GetFullPath(destFile), System.IO.Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(owner, $"The {what} is in that folder already.", caption, MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        // Tabs on other drives (and on the network) keep their full paths: they may not be found on another computer.
        var volume = WorkspaceStore.DriveRootOf(System.IO.Path.GetFullPath(folder));
        if (volume != null)
        {
            var (on, elsewhere) = WorkspaceStore.CountTabs(data, volume);
            if (elsewhere > 0 && MessageBox.Show(owner,
                    $"{elsewhere} of the {on + elsewhere} tabs are not on the drive {volume.TrimEnd('\\')}. They keep their full paths, and may not be found on another computer.\n\nDo you want to move the {what} anyway?",
                    caption, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return false;
        }

        if (System.IO.File.Exists(destFile) && MessageBox.Show(owner,
                $"A file with this name already exists in that folder:\n\n{destFile}\n\nDo you want to overwrite it with this {what}?",
                caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK)
            return false;

        if (inUse) { VM.Session.Flush(); VM.Session.Stop(); }

        // Written at the new place first; the old file is removed only when that worked.
        if (!WorkspaceStore.Write(destFile, kind, data))
        {
            if (inUse) VM.Session.Start(file);
            MessageBox.Show(owner, $"The {what} could not be saved to:\n{destFile}\n\nNothing was moved.", caption, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        try { System.IO.File.Delete(file); }
        catch (Exception ex)
        {
            MessageBox.Show(owner, $"The {what} was saved to:\n{destFile}\n\nbut the old file could not be removed:\n{ex.Message}", caption, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (kind == StoreKind.Workspace && string.Equals(_lastWorkspaceFile, file, StringComparison.OrdinalIgnoreCase))
            _lastWorkspaceFile = destFile;

        MessageBox.Show(owner,
            $"The {what} \"{name}\" was moved to:\n\n{destFile}\n\nIt is no longer in the list. To open it, start {AppInfo.Name} with this file, for example from a shortcut.",
            caption, MessageBoxButton.OK, MessageBoxImage.Information);
        return true;
    }

    /// <summary>Asks for a new name and renames the saved workspace or session. Returns the new name, or null if nothing was renamed.</summary>
    private string? RenameSaved(Window owner, StoreKind kind, string name)
    {
        string what = kind == StoreKind.Workspace ? "workspace" : "session";
        var dialog = new InputDialog($"Rename {(kind == StoreKind.Workspace ? "workspace" : "session")}", $"New name of the {what}:", name,
            typed =>
            {
                var problem = WorkspaceStore.CheckName(typed);
                if (problem != null) return problem;
                var t = typed.Trim();
                return !string.Equals(t, name, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(WorkspaceStore.PathFor(kind, t))
                    ? $"A {what} named \"{t}\" exists already."
                    : null;
            }) { Owner = owner };
        if (dialog.ShowDialog() != true) return null;

        var newName = dialog.InputText.Trim();
        if (newName == name) return null;

        // The session in use keeps recording: it is stopped for the rename and goes on in the renamed file.
        bool inUse = kind == StoreKind.Session && VM.Session.IsActive && string.Equals(VM.Session.Name, name, StringComparison.OrdinalIgnoreCase);
        if (inUse) { VM.Session.Flush(); VM.Session.Stop(); }

        var oldFile = WorkspaceStore.PathFor(kind, name);
        bool ok = WorkspaceStore.Rename(kind, name, newName);
        if (inUse) VM.Session.Start(WorkspaceStore.PathFor(kind, ok ? newName : name));

        if (!ok)
        {
            MessageBox.Show(owner, $"The {what} could not be renamed.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        if (kind == StoreKind.Workspace && string.Equals(_lastWorkspaceFile, oldFile, StringComparison.OrdinalIgnoreCase))
        {
            _lastWorkspaceName = newName;
            _lastWorkspaceFile = WorkspaceStore.PathFor(kind, newName);
        }
        return newName;
    }

    /// <summary>
    /// Opens a workspace or session file; what it is, is read from the file itself, wherever it lies. If the user has been
    /// clicking around, asks first: for a session "All your current tabs will be closed. Do you want to continue?" (OK / Cancel;
    /// a session always replaces the tabs; not asked if a session is on, as the tabs are saved in it); for a workspace whether to
    /// close the open tabs first (Yes: close, No: keep and add, Cancel).
    /// A session goes on being saved into the same file. The mouse pointer is the wait pointer while the tabs open.
    /// </summary>
    private void OpenTabSet(string file, bool atStartup = false)
    {
        var data = WorkspaceStore.Read(file, out var kind, out var error);
        if (data == null)
        {
            MessageBox.Show(this, $"Cannot open \"{file}\":\n{error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // A session records every change to the tabs, so a workspace cannot be opened while one is on (it would add or close tabs in the
        // session). The menu item stays enabled so the user gets this explanation (2026-11-28, the user's decision).
        if (!atStartup && kind == StoreKind.Workspace && VM.Session.IsActive)
        {
            MessageBox.Show(this,
                $"You cannot open a workspace while a session is on.\n\nThe session \"{VM.Session.Name}\" records every change to your tabs. Stop the session first (Session > Stop Session), then open the workspace.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // If the user has been clicking around, a question first, in the app's own dialog (title "Open Workspace - <name>").
        // A session always replaces the open tabs (it is the whole state, never mixed with them): OK / Cancel; not asked when a
        // session is on already, as the open tabs are saved in it and closing them loses nothing. A workspace can also be added
        // to the open tabs: Yes (close them first) / No (keep them and add the workspace) / Cancel.
        bool replace = true;
        if (!atStartup && VM.HasUserActivity && !(kind == StoreKind.Session && VM.Session.IsActive))
        {
            bool session = kind == StoreKind.Session;
            var dialog = new ChoiceDialog(
                session ? "All your current tabs will be closed.\n\nDo you want to continue?" : "Do you want to close all current tabs first?",
                session ? new[] { "OK", "Cancel" } : new[] { "Yes", "No", "Cancel" },
                0, session ? 1 : 2)
            {
                Title    = $"Open {(session ? "Session" : "Workspace")} - {System.IO.Path.GetFileNameWithoutExtension(file)}",
                FontSize = 16,
                MinWidth = 560,
                Owner    = this,
            };
            dialog.ShowDialog();

            if (session) { if (dialog.Result != 0) return; }
            else
            {
                if (dialog.Result == 2) return;   // Cancel (or Esc)
                replace = dialog.Result == 0;     // Yes: close them first; No: keep them and add
            }
        }

        // Opening the folders takes a while (every tab reads its folder and its tree): the mouse pointer says so.
        var previousCursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            if (kind == StoreKind.Session)
            {
                VM.Session.Flush();   // the old session gets its last changes (a pending folder or selected file) written now...
                VM.Session.Stop();    // ...and does not record the switch itself
            }
            VM.RestoreTabs(data, replace);
            if (kind == StoreKind.Session) VM.Session.Start(file);
            else
            {
                _lastWorkspaceName = System.IO.Path.GetFileNameWithoutExtension(file);   // Save Workspace suggests it
                _lastWorkspaceFile = file;
            }
        }
        finally
        {
            Mouse.OverrideCursor = previousCursor;
        }
    }

    /// <summary>The name of the session that is on in this window, or null. A start that is handed over asks the user before it goes into a session.</summary>
    public string? ActiveSessionName => VM.Session.IsActive ? VM.Session.Name : null;

    /// <summary>
    /// Another start of the program handed its work to this window (SingleInstance; only called while the window can take it).
    /// The window comes to the front, then: a folder opens in a new tab, another file in a new tab with the file selected, a picture in the
    /// viewer (as Enter does), a workspace or session file as usual (with its question); with nothing named only the window comes forward.
    /// </summary>
    public void HandleExternalStart(StartupTarget target)
    {
        SingleInstance.BringToFront(this);

        if (target.TabSetFile != null) OpenTabSet(target.TabSetFile);
        else if (target.Folder != null) VM.OpenNewTab(target.Folder, activate: true);
        else if (target.Image != null)
        {
            var folder = System.IO.Path.GetDirectoryName(target.Image) ?? "";
            var viewer = CreateViewer(QuickPictureList(folder, target.Image), target.Image, owner: this);
            if (target.OpenLast) ApplyOpenLast(viewer);
            viewer.ShowDialog();
            AfterViewer(viewer);
        }
        else if (target.SelectFile != null)
        {
            VM.OpenNewTab(System.IO.Path.GetDirectoryName(target.SelectFile) ?? "", activate: true);
            GoToFile(target.SelectFile);
        }
    }

    /// <summary>The window title and the Stop Session item follow whether a session is on.</summary>
    private void UpdateSessionUi()
    {
        SessionStopMenuItem.IsEnabled = VM.Session.IsActive;
        Title = BaseTitle;

        // A start that names this session's file finds this window (one pipe per session that is on; see SingleInstance.SetSession).
        SingleInstance.SetSession(this, VM.Session.FilePath, () => ActiveSessionName, HandleExternalStart);
    }

    // ── Navigation tree ───────────────────────────────────────────────────────

    // Until the user can set the width of the tree pane: a fifth of the screen (the width it comes back to after being hidden too).
    private const double TreeWidthFraction = 0.20;
    private GridLength _treeWidth = new(Math.Round(SystemParameters.WorkArea.Width * TreeWidthFraction));

    /// <summary>Shows or hides the tree pane and its splitter; the width comes back as it was.</summary>
    private void UpdateTreePane()
    {
        bool show = VM.ShowTree;
        if (show == (TreePane.Visibility == Visibility.Visible)) return;

        if (show)
        {
            TreeColumn.MinWidth = 80;
            TreeColumn.Width    = _treeWidth;
        }
        else
        {
            _treeWidth = TreeColumn.Width;
            TreeColumn.MinWidth = 0;
            TreeColumn.Width    = new GridLength(0);
            if (NavigationTree.IsKeyboardFocusWithin) FileListView.Focus();
        }

        SplitterColumn.Width = new GridLength(show ? 4 : 0);
        TreePane.Visibility  = TreeSplitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ShowTreeButton.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        FitAddressBar();   // in the same step, so the items right of the address bar do not move
    }

    private void NavigationTree_SelectedItemChanged(object sender,
        RoutedPropertyChangedEventArgs<object> e)
    {
        if (_switchingTab) return;
        if (e.NewValue is not TreeItemViewModel item) return;
        HideBookmarkNote();   // another node: the note about the new bookmark has done its work

        // The tab selected this node itself, to follow a navigation: nothing to navigate to.
        if (VM.ConsumeProgrammaticTreeSelection(item)) return;

        FileUndo.Clear();   // a click on another folder: the Undo of the last file operation is over

        // A bookmark of a file: its folder is opened and the file selected.
        if (item.Bookmark is { IsFile: true } && !string.IsNullOrEmpty(item.FullPath))
        {
            GoToFile(item.FullPath);
            return;
        }

        if (!string.IsNullOrEmpty(item.FullPath))
            VM.NavigateAsync(item.FullPath);   // read in the background: a slow folder must not freeze the window
        else
            VM.ShowNoFolder(item.IconShape);   // This PC / Quick Access: not a folder, so the list is emptied (and they have a picture of their own)
    }

    // ── Expanding a folder by hand scrolls the tree so its subfolders can be seen ─────────────────────

    private bool _userToggle;   // an expand made by the user (the arrow, or the Right / + / * key), not by the program following a navigation
    private EventHandler? _treeScrollStep;

    private void MarkUserToggle()
    {
        _userToggle = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => _userToggle = false);
    }

    private void NavigationTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null && d != NavigationTree; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (d is System.Windows.Controls.Primitives.ToggleButton) { MarkUserToggle(); return; }
    }

    private void NavigationTree_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Right or Key.Add or Key.Multiply) MarkUserToggle();
    }

    private void TreeItem_Expanded(object sender, RoutedEventArgs e)
    {
        if (!_userToggle || e.OriginalSource != sender) return;
        var item = (TreeViewItem)sender;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () => ScrollToShowChildren(item));
    }

    /// <summary>
    /// After the user opens a folder in the tree: scrolls down so that all its subfolders are visible, but never so far that the folder
    /// itself leaves the top (with very many subfolders the folder stays on top and the rest is below it). A quick, smooth scroll.
    /// </summary>
    private void ScrollToShowChildren(TreeViewItem item)
    {
        var sv = FindScrollViewer(NavigationTree);
        if (sv == null || sv.CanContentScroll || !item.IsExpanded || item.Items.Count == 0) return;
        if (item.ItemContainerGenerator.ContainerFromIndex(item.Items.Count - 1) is not FrameworkElement last) return;

        double lastHeight = last is TreeViewItem t && t.IsExpanded ? 28 : last.ActualHeight;   // an opened last child: only its own line counts
        double top    = item.TranslatePoint(new Point(0, 0), sv).Y;
        double bottom = last.TranslatePoint(new Point(0, lastHeight), sv).Y;
        double shift  = Math.Min(bottom - sv.ViewportHeight, top);
        if (shift <= 0.5) return;

        double from = sv.VerticalOffset, to = from + shift;
        if (_treeScrollStep != null) System.Windows.Media.CompositionTarget.Rendering -= _treeScrollStep;
        long start = Environment.TickCount64;
        _treeScrollStep = (_, _) =>
        {
            double k = Math.Min(1, (Environment.TickCount64 - start) / 180.0);
            sv.ScrollToVerticalOffset(from + (to - from) * (1 - Math.Pow(1 - k, 3)));
            if (k >= 1 && _treeScrollStep != null)
            {
                System.Windows.Media.CompositionTarget.Rendering -= _treeScrollStep;
                _treeScrollStep = null;
            }
        };
        System.Windows.Media.CompositionTarget.Rendering += _treeScrollStep;
    }

    private void TreeItem_Selected(object sender, RoutedEventArgs e)
    {
        // Scroll the selected node into view (it bubbles up through the parent nodes: handle it once).
        if (e.OriginalSource == sender)
            ((TreeViewItem)sender).BringIntoView();
    }

    // ── File list ─────────────────────────────────────────────────────────────

    private void FileListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FileListView.SelectedItems.Count > 0) HideBookmarkNote();   // another file was clicked (an emptied list, as after a navigation, is not a click)
        var selected = FileListView.SelectedItems
            .Cast<FileItemViewModel>()
            .ToList();

        VM.UpdateSelectedItems(selected);
        UpdatePlaylistMoveButtons();
        QueueInfoUpdate();
    }

    // ── Info panel (under the list) ───────────────────────────────────────────

    private bool _infoUpdateQueued;
    private int _thumbnailVersion;

    /// <summary>Updates the panel once, after the current burst of changes (a folder loads item by item).</summary>
    private void QueueInfoUpdate()
    {
        if (_infoUpdateQueued) return;
        _infoUpdateQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _infoUpdateQueued = false;
            UpdateInfoPanel();
        }, DispatcherPriority.Background);
    }

    /// <summary>"File 14/17" (the place of the selected item in the list as shown) and the preview of a picture.</summary>
    /// <summary>
    /// "Warning: 2 hidden items not selected" (red, next to the hidden-items link) while everything shown in the list is selected, the folder has
    /// hidden items and they are not shown: a copy or move of the selection leaves them out. Settings can turn it off.
    /// </summary>
    private void UpdateHiddenWarning()
    {
        var tab = VM.ActiveTab;
        int shown = FileListView.Items.Count;
        // With a filter on, "everything shown is selected" says nothing about the folder (the filter leaves most items out of the list
        // anyway), so the warning is not given then.
        bool filtering = FilterBar.Visibility == Visibility.Visible
                         && (FilterBox.Text.Length > 0 || _ratingMode != RatingAny || _dateMode != DateAny);
        bool warn = AppSettingsStore.Current.WarnHiddenNotSelected && !filtering
                    && tab.HiddenItemCount > 0 && !tab.HiddenItemsShown
                    && shown > 1 && FileListView.SelectedItems.Count == shown;   // one visible file clicked is no "select all" (2026-11-28)

        HiddenWarning.Visibility = warn ? Visibility.Visible : Visibility.Collapsed;
        if (warn) HiddenWarning.Text = $"Warning: {tab.HiddenItemCount} hidden {(tab.HiddenItemCount == 1 ? "item" : "items")} not selected";
    }

    private (FileItemViewModel Item, long Size, DateTime Modified)? _panelThumbKey;   // the file whose preview UpdateInfoPanel last asked for

    private void UpdateInfoPanel()
    {
        UpdateFilterCount();
        UpdateHiddenWarning();
        var selected = FileListView.SelectedItems;

        if (selected.Count == 1 && selected[0] is FileItemViewModel item)
        {
            int position = FileListView.Items.IndexOf(item) + 1;   // in the order the list shows
            PositionText.Text = $"{(item.IsDirectory ? "Folder" : "File")} {position}/{FileListView.Items.Count}";
            if (!VM.ShowInfoPanel) _panelThumbKey = null;   // hidden: the next time it is shown the preview must be read
            if (VM.ShowInfoPanel)   // the panel is hidden: nothing under the info line is read (the web origin is also kept in the library, so that goes on)
            {
                // The same file, unchanged, is already shown (this update came from another file arriving in the folder, say):
                // reloading would blank the picture for a moment, which looks like a flicker.
                var thumbKey = (item, item.Size, item.DateModified);
                if (_panelThumbKey != thumbKey)
                {
                    _panelThumbKey = thumbKey;
                    ShowThumbnail(item);
                }
                ShowPlot(item);
                ShowAiInfo(item);
            }
            ShowWebOrigin(item);
            if (VM.ShowInfoPanel)
            {
                ShowGps(item);
                ShowDetails(new List<FileItemViewModel> { item });
            }
        }
        else
        {
            ShowDetails(selected.OfType<FileItemViewModel>().ToList());
            // Nothing selected: how many items the list has; several: how many are selected (the status bar no longer says it).
            var count = FileListView.Items.Count;
            // "files" while the list holds only files (the usual case); "items" as soon as a folder is in it (the Folders button, archives).
            bool onlyFiles = FileListView.Items.OfType<FileItemViewModel>().All(i => !i.IsDirectory);
            string Word(int n, bool files) => files ? (n == 1 ? "file" : "files") : (n == 1 ? "item" : "items");
            PositionText.Text = selected.Count > 1 ? $"{selected.Count} of {count} {Word(count, onlyFiles)} selected"
                              : !VM.HasFolder      ? ""   // This PC, Quick Access: nothing to count
                              :                      $"{count} {Word(count, onlyFiles)}";   // also "0 files"
            _panelThumbKey = null;
            ShowThumbnail(null);
            if (selected.Count == 0) ShowFolderPreview();
            ShowPlot(null);
            ShowAiInfo(null);
            ShowWebOrigin(null);
            ShowGps(null);
        }
    }

    // The preview shows the picture of the folder shown when nothing is selected and the picture under the tree is not there
    // (the tree pane is hidden, or the folder picture was closed with its "x").
    private bool _previewIsFolder;

    private void ShowFolderPreview()
    {
        bool treePictureShown = VM.ShowTree && VM.ShowFolderPicture;
        var picture = VM.FolderPicture;
        bool nothingSelected = FileListView.SelectedItems.Count == 0;
        if (_previewIsFolder && (treePictureShown || picture == null || !nothingSelected))
        {
            _previewIsFolder = false;   // ShowThumbnail clears the flag when a file takes the place, so here it is still the folder's picture
            ThumbnailImage.Source = null;
        }
        if (treePictureShown || picture == null || FileListView.SelectedItems.Count != 0 || !VM.ShowInfoPanel || !VM.HasFolder) return;

        ++_thumbnailVersion;   // a preview still being read for an earlier selection must not replace this
        ThumbnailImage.Source = picture;
        ShowPreviewFrame(false);
        _previewItem   = null;
        _previewSource = null;
        _previewIsFolder = true;
    }

    private int _aiInfoVersion;

    /// <summary>
    /// The prompt, negative prompt and seed that an AI program wrote into the selected PNG (ComfyUI, Automatic1111) or MP4 (Wan2GP), to the
    /// right of the preview picture and the plot; nothing (and no space) for any other file. Read in the background; a late answer for a
    /// file no longer selected is ignored.
    /// </summary>
    private async void ShowAiInfo(FileItemViewModel? item)
    {
        int version = ++_aiInfoVersion;

        if (item == null || item.IsDirectory || item.IsInArchive || !AiInfoReader.CanHave(item.FullPath))
        {
            AiInfoArea.Visibility = Visibility.Collapsed;
            SetInfoRow(AiSeedLabel, AiSeedBox, null);
            LayoutInfoColumns();
            return;
        }

        string path = item.FullPath;
        var info = await Task.Run(() => AiInfoReader.Read(path));
        if (version != _aiInfoVersion) return;

        if (info == null)
        {
            AiInfoArea.Visibility = Visibility.Collapsed;   // a file from somewhere else: no area, no space
            SetInfoRow(AiSeedLabel, AiSeedBox, null);
            LayoutInfoColumns();
            return;
        }

        AiPromptLabel.Text = info.PromptLabel;
        AiPromptBox.Text   = info.Prompt   ?? "";
        AiNegativeBox.Text = info.Negative ?? "";
        SetInfoRow(AiSeedLabel, AiSeedBox, info.Seed);
        AiPromptBox.ScrollToHome();
        AiNegativeBox.ScrollToHome();
        AiInfoArea.Visibility = Visibility.Visible;
        LayoutInfoColumns();
    }

    // ── The map symbol (where a picture or video was taken) ───────────────────

    private int _gpsVersion;
    private GpsPosition? _gps;

    /// <summary>
    /// A picture or video that says where it was taken gets a small map symbol in the lower right corner of the info panel. Looked for in
    /// the background when the file is selected (a file that cannot hold a position is not even opened); a late answer for a file no
    /// longer selected is ignored.
    /// </summary>
    private async void ShowGps(FileItemViewModel? item)
    {
        int version = ++_gpsVersion;
        _gps = null;
        GpsButton.Visibility = Visibility.Collapsed;
        InfoRightArea.Margin = new Thickness(16, 0, 0, 0);

        if (item == null || item.IsDirectory || item.IsInArchive || !GpsReader.CanHave(item.FullPath)) return;

        string path = item.FullPath;
        var position = await Task.Run(() => GpsReader.Read(path));
        if (version != _gpsVersion || position is not { } found) return;

        _gps = found;
        InfoRightArea.Margin = new Thickness(16, 0, 40, 0);   // the map symbol sits in the lower right corner
        GpsButton.ToolTip = $"GPS coordinates: {found.Text}{"\n"}Click to show the place on Google Maps.";
        GpsButton.Visibility = Visibility.Visible;
    }

    private void GpsButton_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => OpenGps();

    private void GpsOpen_Click(object sender, RoutedEventArgs e) => OpenGps();

    private void GpsCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_gps is { } position) CopyText(position.Text);
    }

    /// <summary>A map site chosen in the symbol's right-click menu (its key is the item's Tag: see <see cref="GpsPosition.UrlFor"/>).</summary>
    private void GpsSite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string site }) OpenGps(site);
    }

    private void OpenGps(string site = "google")
    {
        if (_gps is not { } position) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(position.UrlFor(site)) { UseShellExecute = true }); }
        catch { /* no browser: nothing to show */ }
    }

    // ── Right-click menu of the AI information boxes ──────────────────────────

    private static TextBox? AiBoxOf(object sender) =>
        sender is MenuItem { Parent: ContextMenu { PlacementTarget: TextBox box } } ? box : null;

    /// <summary>Copy Selected Text: what is selected, or all the text when nothing is.</summary>
    private void AiCopySelected_Click(object sender, RoutedEventArgs e)
    {
        if (AiBoxOf(sender) is not { } box) return;
        if (box.SelectionLength > 0) box.Copy();
        else CopyText(box.Text);
    }

    /// <summary>Ctrl+C in a prompt box with nothing selected copies all the text (with a selection the box does its usual copy).</summary>
    private void AiTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && sender is TextBox { SelectionLength: 0 } box)
        {
            CopyText(box.Text);
            e.Handled = true;
        }
    }

    /// <summary>Double-click on a web address of the right-hand part (Host URL, Referrer URL): open it in the default browser.</summary>
    private void WebUrlBox_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is TextBox box) OpenWebAddress(box.Text, null);
        e.Handled = true;
    }

    /// <summary>Right-click on such an address: Open in the default browser, in any installed browser, or Copy. Built in code each time (the installed browsers are looked up then).</summary>
    private void WebUrlBox_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not TextBox box) return;
        box.ContextMenu = WebUrlMenu.Build(box.Text, OpenWebAddress, CopyText, "Double-click does the same", "Ctrl+C");
    }

    private void OpenWebAddress(string url, WebBrowsers.Browser? browser)
    {
        if (!WebBrowsers.IsWebAddress(url)) return;   // only real web addresses are opened
        try
        {
            if (browser == null) WebBrowsers.OpenInDefault(url); else WebBrowsers.Open(browser, url);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "The address could not be opened: " + ex.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Only the letters of a prompt, in lower case: spaces, commas, dots, dashes, digits and so on do not count.</summary>
    private static string SimplifiedPrompt(string? prompt) =>
        prompt == null ? "" : new string(prompt.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

    /// <summary>
    /// "Select All Files with This Prompt": the files of the list (the folder shown) with the same extension as the selected file whose
    /// simplified prompt equals this one's; negative prompt and seed are not compared.
    /// </summary>
    private void AiSelectSamePrompt_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItems.Count != 1 || FileListView.SelectedItems[0] is not FileItemViewModel current) return;

        string wanted = SimplifiedPrompt(AiPromptBox.Text);
        if (wanted.Length == 0)
        {
            MessageBox.Show(this, "This file has no prompt to compare.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string extension = System.IO.Path.GetExtension(current.Name);
        var candidates = FileListView.Items.OfType<FileItemViewModel>()
            .Where(i => !i.IsDirectory && !i.IsInArchive
                        && string.Equals(System.IO.Path.GetExtension(i.Name), extension, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Many files can take a while: a window of its own explains it and locks the main window; Cancel stops the search.
        var matches = WaitWindow.RunWithProgress<List<FileItemViewModel>>(this, AppInfo.Name,
            "Looking for files with the same prompt...", candidates.Count, "files checked",
            (ct, progress, nextToOnly) => Task.Run(() =>
            {
                // The files are checked outward from the selected one, one above and one below in turn, so that "next to the
                // selected file" (a box the user may check while this runs) can stop early: each direction ends at its first miss.
                int n = candidates.Count, cur = candidates.IndexOf(current);
                int up = cur - 1, down = cur + 1, done = 1;
                bool upGap = false, downGap = false;
                var upAll = new List<FileItemViewModel>();   var upRun = new List<FileItemViewModel>();     // matches; matches before the first miss
                var downAll = new List<FileItemViewModel>(); var downRun = new List<FileItemViewModel>();
                progress.Report(done);

                bool Matches(FileItemViewModel item)
                {
                    try { return SimplifiedPrompt(AiInfoReader.Read(item.FullPath)?.Prompt) == wanted; }
                    catch { return false; }   // an unreadable file simply does not match
                }

                while (up >= 0 || down < n)
                {
                    ct.ThrowIfCancellationRequested();
                    if (nextToOnly())
                    {
                        if (upGap) up = -1;
                        if (downGap) down = n;
                        if (up < 0 && down >= n) break;
                    }

                    if (up >= 0)
                    {
                        var item = candidates[up--];
                        if (Matches(item)) { upAll.Add(item); if (!upGap) upRun.Add(item); } else upGap = true;
                        progress.Report(++done);
                    }
                    if (down < n)
                    {
                        var item = candidates[down++];
                        if (Matches(item)) { downAll.Add(item); if (!downGap) downRun.Add(item); } else downGap = true;
                        progress.Report(++done);
                    }
                }
                progress.Report(n);   // stopped early: the bar goes to the end

                var chosen = new HashSet<FileItemViewModel>(nextToOnly() ? upRun.Concat(downRun) : upAll.Concat(downAll)) { current };
                return candidates.Where(chosen.Contains).ToList();   // in the order of the list
            }, ct), "Only check files next to the selected file");

        // Canceled: nothing changes, the file the user started from is still the selected one (and gets the focus back).
        if (matches == null)
        {
            if (!FileListView.SelectedItems.Contains(current)) { FileListView.SelectedItems.Clear(); FileListView.SelectedItems.Add(current); }
            FileListView.Focus();
            return;
        }

        FileListView.SelectedItems.Clear();
        foreach (var item in matches) FileListView.SelectedItems.Add(item);
        FileListView.Focus();
    }

    private void AiCopyAll_Click(object sender, RoutedEventArgs e)
    {
        if (AiBoxOf(sender) is { } box) CopyText(box.Text);
    }

    /// <summary>The seed is always copied whole: a part of a number is of no use, so Ctrl+C in that box takes all of it.</summary>
    private void AiSeedBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && sender is TextBox box)
        {
            CopyText(box.Text);
            e.Handled = true;
        }
    }

    private static void CopyText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.COMException) { /* another program holds the clipboard right now: nothing is copied */ }
    }

    /// <summary>
    /// The plot and the AI information (a Wan2GP video has both) share the room right of the picture; a column the area of which is
    /// not shown gets no width at all. Called whenever one of the two is shown or hidden.
    /// </summary>
    private void LayoutInfoColumns()
    {
        bool plot = PlotArea.Visibility == Visibility.Visible, ai = AiInfoArea.Visibility == Visibility.Visible;
        bool right = AiSeedBox.Visibility == Visibility.Visible || WebZoneBox.Visibility == Visibility.Visible
                  || WebHostBox.Visibility == Visibility.Visible || WebReferrerBox.Visibility == Visibility.Visible
                  || AudioSourceBox.Visibility == Visibility.Visible;

        InfoRightArea.Visibility = right ? Visibility.Visible : Visibility.Collapsed;
        PlotColumn.Width   = new GridLength(plot || (!ai && !right) ? 1 : 0, GridUnitType.Star);   // free room goes to the plot column when nothing else is shown
        AiInfoColumn.Width = new GridLength(ai ? 3 : 0, GridUnitType.Star);

        // The right-hand part: a share of the room next to the AI boxes (1.5 parts to their 3: the seed has its label above it now, so it needs
        // less width), but never narrower than 170 px or wider than 420 px.
        // (A column of width 0 must have no minimum either, or it would still take room.)
        InfoRightColumn.MinWidth = right ? 170 : 0;
        // With nothing else shown it takes all the room (long web addresses show in full; the line above it runs to the right edge).
        InfoRightColumn.MaxWidth = right && (ai || plot) ? 420 : double.PositiveInfinity;
        InfoRightColumn.Width    = new GridLength(right ? (ai ? 1.5 : (plot ? 1.5 : 1)) : 0, GridUnitType.Star);
        if (_previewIsText) FitPreviewBox();   // the text preview leaves room for these rows
    }

    /// <summary>A row of the right-hand part: the value in its text box (and as its tooltip), or the row hidden when there is none.</summary>
    private static void SetInfoRow(TextBlock label, TextBox box, string? value, bool openable = false)
    {
        bool has = !string.IsNullOrEmpty(value);
        label.Visibility = box.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        box.Text    = has ? value! : "";
        box.ToolTip = !has ? null
                    : openable && WebBrowsers.IsWebAddress(value) ? "Double-click or right-click to open the URL:" + Environment.NewLine + value
                    : value;
        if (has) box.ScrollToHome();
    }

    private int _webVersion;

    /// <summary>
    /// What the web says about the selected file: the zone, the address it was downloaded from and the page that linked to it, from the
    /// Mark of the Web that browsers attach to a download (<see cref="MarkOfTheWeb"/>). Read in the background when the file is selected;
    /// a file without it (most files) or a folder on the disk shows nothing. Inside an archive (or with nothing selected while an archive
    /// is the folder shown) it is the archive file's.
    /// </summary>
    private async void ShowWebOrigin(FileItemViewModel? item)
    {
        int version = ++_webVersion;

        // What to look at: the selected file itself; for a file or folder inside an archive, and when nothing (or several items) is
        // selected while the folder shown is an archive or inside one, the archive file: everything in it came with that download.
        bool wantArchive;
        string? path;
        if (item != null)
        {
            if (item.IsDirectory && !item.IsInArchive) { ClearWebRows(); return; }   // a folder on the disk: nothing to read
            path = item.FullPath;
            wantArchive = item.IsInArchive;
        }
        else
        {
            path = VM.HasFolder ? VM.CurrentPath : null;
            wantArchive = true;
        }

        if (string.IsNullOrEmpty(path)) { ClearWebRows(); return; }

        // The audio source (a music file's own web page) is only looked for in a selected music file on the disk.
        bool wantAudioSource = item is { IsDirectory: false, IsInArchive: false };
        var (origin, audioSource) = await Task.Run(() =>
            (ReadWebOrigin(path, wantArchive), wantAudioSource ? AudioSourceReader.Read(path) : null));
        if (version != _webVersion) return;

        SetInfoRow(WebZoneLabel,     WebZoneBox,     origin?.ZoneText);
        SetInfoRow(WebHostLabel,     WebHostBox,     origin?.HostUrl, openable: true);
        SetInfoRow(WebReferrerLabel, WebReferrerBox, origin?.ReferrerUrl, openable: true);
        SetInfoRow(AudioSourceLabel, AudioSourceBox, audioSource, openable: true);
        LayoutInfoColumns();
    }

    /// <summary>
    /// Where a file came from: its own Mark of the Web, with what it lacks filled in from the library (and what it says copied to the library).
    /// For something inside an archive (<paramref name="wantArchive"/>) the archive file's. Also used by the picture viewer's Host URL. Not on the UI thread.
    /// </summary>
    internal static WebOrigin? ReadWebOrigin(string path, bool wantArchive)
    {
        if (wantArchive)
        {
            var archive = ArchiveSupport.DiskArchiveOf(path);
            return archive == null ? null : MarkOfTheWeb.Read(archive);
        }

        // The file's own Mark of the Web wins; what it does not say (or all of it, after the file lost it) comes from the library.
        // What it says is copied to the library, so it is still known when the mark is lost (a USB stick, a zip, a re-saved file).
        var web = MarkOfTheWeb.Read(path);

        // A mark that only says "about:internet" or names this computer's own server (a local program) says nothing true about the
        // internet: it is left out, Zone ID included, as if the file had no mark.
        if (web != null && (web.HostUrl != null || web.ReferrerUrl != null))
        {
            var hostOk = WebAddresses.IsUseful(web.HostUrl);
            var refOk  = WebAddresses.IsUseful(web.ReferrerUrl);
            if (!hostOk && !refOk) web = null;
            else if (!hostOk || !refOk) web = new WebOrigin(web.ZoneId, hostOk ? web.HostUrl : null, refOk ? web.ReferrerUrl : null);
        }
        if (web is { HostUrl: not null } or { ReferrerUrl: not null }) LibraryService.SetItemInfo(path, web.HostUrl, web.ReferrerUrl);

        var saved = LibraryStore.GetItemInfo(path);
        var host = web?.HostUrl ?? saved?.HostUrl;
        var referrer = web?.ReferrerUrl ?? saved?.ReferrerUrl;
        return host == web?.HostUrl && referrer == web?.ReferrerUrl ? web : new WebOrigin(web?.ZoneId, host, referrer);
    }

    private void ClearWebRows()
    {
        SetInfoRow(WebZoneLabel,     WebZoneBox,     null);
        SetInfoRow(WebHostLabel,     WebHostBox,     null);
        SetInfoRow(WebReferrerLabel, WebReferrerBox, null);
        SetInfoRow(AudioSourceLabel, AudioSourceBox, null);
        LayoutInfoColumns();
    }

    private int _plotVersion;

    /// <summary>
    /// The plot from the .nfo file of the selected video or music file, to the right of the preview picture; nothing (and no
    /// space) when there is none. Read in the background; a late answer for a file no longer selected is ignored.
    /// </summary>
    private void ShowPlot(FileItemViewModel? item)
    {
        if (item == null)   // nothing selected: the folder shown can be a TV show (its tvshow.nfo)
            ShowPlotFor(VM.HasFolder && PlotFolderOk(VM.CurrentPath) ? VM.CurrentPath : null, isFolder: true);
        else if (item.IsDirectory)
            ShowPlotFor(!item.IsInArchive && PlotFolderOk(item.FullPath) ? item.FullPath : null, isFolder: true);
        else
            ShowPlotFor(!item.IsInArchive && (MediaPlayerLauncher.IsVideo(item.FullPath) || DiscImage.IsVideoDisc(item.FullPath) || AudioTagReader.HasTags(item.FullPath)) ? item.FullPath : null, isFolder: false);
    }

    // A real folder (not a drive, an archive, a playlist or the Bookmarks folder) can hold a tvshow.nfo.
    private bool PlotFolderOk(string folder) =>
        !VM.InArchive && !VM.InPlaylist && System.IO.Directory.Exists(folder) && !FolderTabViewModel.IsUnderBookmarks(folder)
        && !string.Equals(System.IO.Path.GetPathRoot(folder)?.TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private async void ShowPlotFor(string? path, bool isFolder)
    {
        int version = ++_plotVersion;

        if (path == null)
        {
            _plotPath = null;
            PlotArea.Visibility = Visibility.Collapsed;   // nothing that has a plot: no area, no hint, no space
            LayoutInfoColumns();
            return;
        }

        var (plot, aiWithoutNfo) = await Task.Run(() =>
        {
            var p = NfoPoster.Plot(path);
            // A file an AI program made (it carries a prompt) and that has no .nfo: no plot area, not even the hint (the prompt
            // is shown instead). With an .nfo beside it the plot shows as for any other video.
            bool ai = !isFolder && p == null && AiInfoReader.CanHave(path)
                      && !NfoPoster.NfoFilesOf(path).Any(System.IO.File.Exists)
                      && AiInfoReader.Read(path) != null;
            return (p, ai);
        });
        if (version != _plotVersion) return;

        if (aiWithoutNfo)
        {
            _plotPath = null;
            PlotArea.Visibility = Visibility.Collapsed;
            LayoutInfoColumns();
            return;
        }

        _plotPath = path;
        _plotIsFolder = isFolder;
        PlotArea.Visibility = Visibility.Visible;
        LayoutInfoColumns();

        if (plot == null)
        {
            // No plot: only a faint hint (the area is where a double-click adds one).
            PlotScroll.Visibility = Visibility.Collapsed;
            PlotHint.Visibility   = Visibility.Visible;
            return;
        }

        PlotHint.Visibility = Visibility.Collapsed;
        PlotText.Text = plot;
        PlotText.ToolTip = new ToolTip { Content = new TextBlock { Text = plot, TextWrapping = TextWrapping.Wrap, MaxWidth = 640 } };
        PlotScroll.ScrollToTop();
        PlotScroll.Visibility = Visibility.Visible;
    }

    private string? _plotPath;      // the file or folder whose plot (or hint) is shown
    private bool _plotIsFolder;

    // A double-click in the plot area (also where there is only the hint) opens Edit Plot.
    private void PlotArea_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2) return;
        e.Handled = true;
        EditPlot();
    }

    private void PlotEdit_Click(object sender, RoutedEventArgs e) => EditPlot();

    // The .nfo file that belongs to the file whose plot is shown (the same names the plot is read from), or null if there is none.
    private string? ExistingNfoOfPlotItem() =>
        _plotPath == null ? null : NfoPoster.NfoFilesOf(_plotPath).FirstOrDefault(System.IO.File.Exists);

    // "View/Edit NFO File" is only in the menu when the .nfo file exists.
    private void PlotArea_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var shown = ExistingNfoOfPlotItem() != null ? Visibility.Visible : Visibility.Collapsed;
        PlotEditNfoItem.Visibility = shown;
        PlotViewNfoPageItem.Visibility = shown;
    }

    // The details of the .nfo file as a temporary web page in the default browser.
    private void PlotViewNfoPage_Click(object sender, RoutedEventArgs e)
    {
        var nfo = ExistingNfoOfPlotItem();
        if (nfo == null) return;

        var error = NfoPage.Show(nfo);
        if (error != null)
            MessageBox.Show(this, $"Cannot show \"{System.IO.Path.GetFileName(nfo)}\" as a web page: {error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // Opens the .nfo file as a double-click on it does: in the text editor (a System Information file with Windows' program).
    private void PlotEditNfo_Click(object sender, RoutedEventArgs e)
    {
        var nfo = ExistingNfoOfPlotItem();
        if (nfo == null) return;

        if (NfoOpener.TryOpenInTextEditor(nfo)) return;
        try { Process.Start(new ProcessStartInfo(nfo) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, $"Cannot open \"{System.IO.Path.GetFileName(nfo)}\": {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void EditPlot()
    {
        if (_plotPath == null) return;

        var window = new PlotEditWindow(_plotPath) { Owner = this };
        if (window.ShowDialog() != true || !window.Saved) return;

        // A .nfo file may have been made: the folder is read again (the selection stays), and the plot and preview are read again
        // (a poster may be named in the changed file).
        var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();
        VM.RefreshCommand.Execute(null);
        ReselectInList(selected);
        UpdateInfoPanel();
    }

    // Twice the width of the preview box (so it stays sharp on a high-DPI screen); the box is 160 px wide until the panel is dragged taller.
    private int ThumbnailDecodeWidth = 320;

    // ── The height of the info panel (a divider above it) ────────────────────

    private const double InfoPanelMinHeight = 141;   // 1 (top line) + 8 + 24 (the info line) + 100 (the preview box) + 8

    // ── Hiding the panel under the info line ─────────────────────────────────

    private void InfoClose_Click(object sender, RoutedEventArgs e) => VM.ShowInfoPanel = false;

    private void InfoPanelShow_Click(object sender, RoutedEventArgs e) => VM.ShowInfoPanel = true;

    // ── Scroll the list to the very top / bottom (buttons at the right end of the info line) ──

    private void JumpLastButton_Click(object sender, RoutedEventArgs e) => JumpToLastOpened(ListMenuFolder());

    /// <summary>
    /// "N": among the files already opened (read), find the newest creation date; select the unread file whose creation date
    /// comes next (the oldest unread file created at or after that date). Does nothing but say so when there is none.
    /// </summary>
    private void NewFile_Click(object sender, RoutedEventArgs e)
    {
        var files = VM.CurrentItems.Where(i => !i.IsDirectory).ToList();
        var read = files.Where(i => !i.IsUnread).ToList();

        // Nothing read yet: the oldest unread file is "next".
        DateTime from = read.Count == 0 ? DateTime.MinValue : read.Max(i => i.DateCreated);

        var next = files.Where(i => i.IsUnread && i.DateCreated >= from)
                        .OrderBy(i => i.DateCreated).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                        .FirstOrDefault();
        if (next == null)
        {
            FlashTitle($"{BaseTitle} - No new files: nothing unread is newer than the newest file you have opened");
            return;
        }

        FileListView.SelectedItem = next;
        FileListView.ScrollIntoView(next);
        FileListView.Focus();
    }

    private void ScrollTop_Click(object sender, RoutedEventArgs e) => ScrollList(top: true);

    private void ScrollBottom_Click(object sender, RoutedEventArgs e) => ScrollList(top: false);

    /// <summary>Scrolls the file list as far up or down as it goes; the selection is not changed.</summary>
    private void ScrollList(bool top)
    {
        var sv = FindScrollViewer(FileListView);
        if (sv == null) return;
        if (top) sv.ScrollToTop(); else sv.ScrollToBottom();
    }

    /// <summary>Tells the background reading of lengths and tags which files are on screen, so they come first (a jump to the end of a big folder).</summary>
    private void PrioritizeVisibleTags()
    {
        if (FileListView.Visibility != Visibility.Visible || FileListView.Items.Count == 0) return;
        var sv = FindScrollViewer(FileListView);
        if (sv == null || !sv.CanContentScroll) return;   // item-based scrolling: the offset is the first visible item

        int first = Math.Max(0, (int)sv.VerticalOffset);
        int count = (int)Math.Ceiling(sv.ViewportHeight) + 4;   // a few extra below, for the next scroll step
        int last  = Math.Min(FileListView.Items.Count, first + count);
        var list  = new List<FileItemViewModel>(Math.Max(0, last - first));
        for (int i = first; i < last; i++)
            if (FileListView.Items[i] is FileItemViewModel f) list.Add(f);
        VM.PrioritizeTags(list);
    }

    private static System.Windows.Controls.ScrollViewer? FindScrollViewer(System.Windows.DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is System.Windows.Controls.ScrollViewer sv) return sv;
            var found = FindScrollViewer(child);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// The "x" at the far right of the panel hides everything under the info line (the details, the preview picture, the plot ...): the row
    /// is then only as high as the info line (and the Play bar when it is open), the dividers are not needed, and a small button at the
    /// right end of the info line brings the panel back with the height it had.
    /// </summary>
    private void FileButtonRename_Click(object sender, RoutedEventArgs e)
    {
        if (!VM.InArchive) RenameSelectionFromList();
    }

    /// <summary>Cut / Copy / Paste / Rename / Delete icon buttons in the info line: shown unless the user turned them off in Settings.</summary>
    private void UpdateFileButtons()
    {
        if (!_fileButtonMenusMade) MakeFileButtonMenus();
        FileButtons.Visibility = AppSettingsStore.Current.ShowFileButtons && FileButtonsFit() ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>False when the window is so narrow that the centered buttons would touch what stands left of them in the info line
    /// (position text, links, Undo, playlist buttons) or the J / N / scroll buttons on the right.</summary>
    private bool FileButtonsFit()
    {
        if (FileButtons.Parent is not FrameworkElement parent || parent.ActualWidth <= 0) return true;
        FileButtons.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = parent.ActualWidth, bw = FileButtons.DesiredSize.Width;
        double left  = (w - bw) / 2;
        double right = (w + bw) / 2;
        return left >= InfoLineLeft.ActualWidth + 12 && right + 12 <= w - ScrollButtons.ActualWidth - 40;
    }

    private bool _fileButtonMenusMade;

    /// <summary>Right-click menus of the five buttons, made in code: "Hide File Buttons" on all, "Open Recycle Bin" first on Delete,
    /// "View Clipboard Contents..." first on Paste.</summary>
    private void MakeFileButtonMenus()
    {
        _fileButtonMenusMade = true;
        // Fit again when the window, the left part of the info line or the right buttons change size.
        void Refit(object? s, SizeChangedEventArgs e) => UpdateFileButtons();
        InfoLineLeft.SizeChanged += Refit;
        ScrollButtons.SizeChanged += Refit;
        if (FileButtons.Parent is FrameworkElement p) p.SizeChanged += Refit;
        var buttons = FileButtons.Children.OfType<Button>().ToList();   // Cut, Copy, Paste, Rename, Delete
        for (int i = 0; i < buttons.Count; i++)
        {
            // The menu inherits the button's icon font, so its text must name a normal font; it also opens on a disabled button.
            var menu = new ContextMenu { FontFamily = SystemFonts.MessageFontFamily, FontSize = SystemFonts.MessageFontSize };
            ContextMenuService.SetShowOnDisabled(buttons[i], true);
            if (i == 2)
            {
                var view = new MenuItem { Header = "View clipboard contents..." };
                view.Click += (_, _) => new ClipboardViewWindow(this).ShowDialog();
                menu.Items.Add(view);
                menu.Items.Add(new Separator());
            }
            else if (i == 4)
            {
                var bin = new MenuItem { Header = "Open Recycle Bin" };
                bin.Click += (_, _) => OpenRecycleBin();
                menu.Items.Add(bin);
                menu.Items.Add(new Separator());
            }
            var hide = new MenuItem { Header = "Hide file buttons" };
            hide.Click += (_, _) => HideFileButtons();
            menu.Items.Add(hide);
            buttons[i].ContextMenu = menu;
        }
    }

    private void HideFileButtons()
    {
        AppSettingsStore.Current.ShowFileButtons = false;
        AppSettingsStore.Save(AppSettingsStore.Current);
        UpdateFileButtons();
        MessageBox.Show(this, "The Cut, Copy, Paste, Rename, and Delete buttons are hidden.\n\nTo show them again, go to Tools > Settings > General > File buttons and check \"Show Cut, Copy, Paste, Rename, and Delete Buttons\".",
                        AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>The Recycle Bin is the one place this program never lists: Windows' own Explorer shows it.</summary>
    private void OpenRecycleBin()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Maximized });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"The Recycle Bin could not be opened:\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void UpdateInfoPanelVisibility()
    {
        UpdateFileButtons();
        bool on = VM.ShowInfoPanel;
        InfoBody.Visibility            = on ? Visibility.Visible : Visibility.Collapsed;
        InfoPanelShowButton.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        ScrollButtons.Margin           = new Thickness(0, 0, on ? 2 : 34, 0);   // leaves room for the "show panel" button
        InfoDivider.Visibility         = on ? Visibility.Visible : Visibility.Collapsed;
        InfoLineDivider.Visibility     = on ? Visibility.Visible : Visibility.Collapsed;

        if (on)
        {
            InfoRow.MinHeight = InfoPanelMinHeight + _playBarHeight;
            InfoRow.Height    = new GridLength(Math.Max(InfoRow.MinHeight, AppSettingsStore.Current.InfoPanelHeight + _playBarHeight));
            FitPreviewBox();
            QueueInfoUpdate();   // what was skipped while it was hidden is read now
        }
        else
        {
            InfoRow.MinHeight = 0;
            InfoRow.Height    = GridLength.Auto;
        }
    }

    /// <summary>The preview box is as high as the panel allows and 1.6 times as wide (160 x 100 at the smallest panel).</summary>
    private void FitPreviewBox()
    {
        if (!VM.ShowInfoPanel) return;   // hidden: no picture to size
        double height = Math.Max(100, InfoPanel.ActualHeight - 17 - 24 - _playBarHeight);   // minus the line, the padding, the info line and the Play bar
        PreviewBox.Height = height;
        PreviewBox.Width  = Math.Round(height * 1.6);
        if (_previewIsText)
        {
            // A text file has no plot, so its preview takes the room of the plot column: all the width of the panel except the details
            // block and, when shown, the web-origin rows (Zone ID, Host URL ...), which keep their minimum.
            double room = InfoContent.ActualWidth - InfoContent.ColumnDefinitions[0].ActualWidth - 12;
            if (InfoRightArea.Visibility == Visibility.Visible) room -= 170 + 16;
            if (AiInfoArea.Visibility == Visibility.Visible) room -= 200;
            PreviewBox.Width = Math.Max(PreviewBox.Width, Math.Round(room));
        }
        ThumbnailDecodeWidth = (int)Math.Max(320, PreviewBox.Width * 2);
    }

    private void InfoDivider_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        var grid = (Grid)InfoPanel.Parent;
        double room = grid.ActualHeight - grid.RowDefinitions[0].MinHeight - grid.RowDefinitions[1].ActualHeight - grid.RowDefinitions[3].ActualHeight;
        double min = InfoPanelMinHeight + _playBarHeight;   // the Play bar, when shown, is room of its own
        double height = Math.Clamp(InfoRow.ActualHeight - e.VerticalChange, min, Math.Max(min, room));
        InfoRow.Height = new GridLength(height);
    }

    // The new height is remembered, and the preview is decoded again at the new size (it was made for the old one).
    private void InfoDivider_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        FitPreviewBox();
        var settings = AppSettingsStore.Current;
        settings.InfoPanelHeight = InfoRow.Height.Value - _playBarHeight;   // without the Play bar: it is hidden when the program starts
        AppSettingsStore.Save(settings);
        UpdateInfoPanel();
    }

    // What the preview shows, so that a click on it can open it in the viewer: the item it is of and, for a video or music
    // file, where its preview picture came from.
    private FileItemViewModel? _previewItem;
    private PreviewPicture? _previewSource;
    private string? _previewTextPath;   // the text file whose lines the preview shows

    /// <summary>Copy Contents: the whole text of the file (not only the lines shown) goes to the clipboard as text, not as a file.</summary>
    private async void PreviewCopyText_Click(object sender, RoutedEventArgs e)
    {
        var path = _previewTextPath;
        if (path == null) return;
        try
        {
            const long limit = 20 * 1024 * 1024;
            if (new System.IO.FileInfo(path).Length > limit)
            {
                MessageBox.Show("This file is larger than 20 MB, so its contents are not copied.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var text = await Task.Run(() => TextFiles.ReadAllText(path));
            Clipboard.SetText(text);
            FlashTitle("Contents copied to the clipboard");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"The contents could not be copied: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private bool _previewIsText;   // the preview shows the first lines of a text file: it may be much wider than a picture
    private FileItemViewModel? _mediaPreviewItem;   // the video or music file whose preview picture is looked for or shown

    private async void ShowThumbnail(FileItemViewModel? item)
    {
        int version = ++_thumbnailVersion;
        _previewIsFolder  = false;
        _previewItem      = null;
        _previewSource    = null;
        _mediaPreviewItem = null;
        PreviewText.Visibility = Visibility.Collapsed;
        PreviewText.Text = "";
        if (_previewIsText) { _previewIsText = false; FitPreviewBox(); }   // back to the normal size

        if (item == null)
        {
            ThumbnailImage.Source = null;
            ShowPreviewFrame(false);
            return;
        }

        string path = item.FullPath;

        // The previous picture goes at once: while the new one is read (seconds on a busy computer) the old one would look like
        // the same picture shown again. A hint appears if the reading takes more than a moment (BeginLoadingHint).
        ThumbnailImage.Source = null;
        ShowPreviewFrame(false);

        // A folder in the list (the Folders button): its folder picture, the one the tree pane shows when the folder is open
        // (a chosen picture, Folder.jpg / poster.jpg, an album cover ...). Not inside an archive (that can cost a 7-Zip run) or in Bookmarks.
        if (item.IsDirectory)
        {
            ThumbnailImage.Source = null;
            ShowPreviewFrame(false);
            if (item.IsInArchive || FolderTabViewModel.IsUnderBookmarks(path)) return;

            BeginLoadingHint(version);
            var cover = await Task.Run(() => FolderCoverFinder.Find(path, ThumbnailDecodeWidth, CancellationToken.None));
            if (version != _thumbnailVersion) return;   // another item was selected meanwhile
            if (cover == null) { ShowPreviewFrame(false); return; }   // the folder has none (also hides the hint)

            ThumbnailImage.Source = cover.Image;
            ShowPreviewFrame(false);
            _previewItem   = item;   // a click opens it in the viewer, as for the picture under the tree
            _previewSource = new PreviewPicture(cover.Image, cover.Path, cover.Data, false);
            return;
        }

        // A picture: off the UI thread, as a large photo takes a moment to decode and the arrow keys must stay responsive.
        if (ThumbnailLoader.IsImage(path))
        {
            BeginLoadingHint(version);
            var bitmap = await Task.Run(() => ThumbnailLoader.Load(path, ThumbnailDecodeWidth));
            if (version != _thumbnailVersion) return;   // another item was selected meanwhile

            ThumbnailImage.Source = bitmap;
            // A HEIC / AVIF that Windows cannot decode: a frame with a hint, so the user sees why nothing is shown.
            bool codecHint = bitmap == null && ThumbnailLoader.MissingCodecHint(path) != null;
            ShowPreviewFrame(codecHint);
            if (codecHint) PreviewEmptyText.Text = "Cannot show this picture. Windows may need the HEIF / HEVC / AV1 extensions from the Microsoft Store.";
            if (bitmap != null) _previewItem = item;
            return;
        }

        // A video or music file: the user's choice, a picture built into the file, a picture file next to it, for a video a
        // frame Windows makes (PreviewPictureFinder). Not inside an archive.
        // (A track of an audio CD too: the preview is the album's front cover, from MusicBrainz, kept on this computer.)
        if (!item.IsInArchive && (MediaPlayerLauncher.IsVideo(path) || DiscImage.IsVideoDisc(path) || AudioTagReader.HasTags(path) || AudioTagReader.IsCdTrackName(path)))
        {
            _mediaPreviewItem = item;
            BeginLoadingHint(version);
            var found = await Task.Run(() =>
            {
                LibraryService.WaitForQueued();   // a choice that was just made is written first
                return PreviewPictureFinder.Find(path, ThumbnailDecodeWidth);
            });
            if (version != _thumbnailVersion) return;

            ThumbnailImage.Source = found?.Image;
            ShowPreviewFrame(found == null);   // no picture: a frame and a hint, so the user sees where to right-click
            if (found != null) { _previewItem = item; _previewSource = found; }
            return;
        }

        // A Windows theme pack (a CAB with the wallpapers in it): its first picture says what the theme looks like.
        if (!item.IsInArchive && ThemePackPreview.Applies(path))
        {
            BeginLoadingHint(version);
            var found = await Task.Run(() => ThemePackPreview.Find(path, ThumbnailDecodeWidth));
            if (version != _thumbnailVersion) return;

            ThumbnailImage.Source = found?.Image;
            ShowPreviewFrame(false);
            if (found != null) { _previewItem = item; _previewSource = found; }
            return;
        }

        // A text file (txt, md, xml, html, json, log, source code ...): its first lines, in a small box with a thin frame.
        if (!item.IsInArchive && TextFiles.IsTextPreviewable(path))
        {
            BeginLoadingHint(version);
            var text = await Task.Run(() => TextFiles.ReadPreview(path));
            if (version != _thumbnailVersion) return;

            ShowPreviewFrame(false);
            if (text != null)
            {
                PreviewText.Text = text;
                PreviewText.Visibility = Visibility.Visible;
                PreviewBox.BorderThickness = new Thickness(1);
                _previewIsText = true;
                _previewTextPath = path;
                FitPreviewBox();
            }
            return;
        }

        ThumbnailImage.Source = null;
        ShowPreviewFrame(false);
    }

    /// <summary>A thin frame with the text "No Preview Picture" in the empty preview of a video or music file.</summary>
    private bool _previewLoading;

    /// <summary>Shows "Loading Preview Picture..." if the preview of this selection is still being read after 0.3 s
    /// (no flicker for pictures that come at once). Any end state goes through <see cref="ShowPreviewFrame"/>, which hides it.</summary>
    private async void BeginLoadingHint(int version)
    {
        _previewLoading = true;
        await Task.Delay(300);
        if (_previewLoading && version == _thumbnailVersion && ThumbnailImage.Source == null)
            PreviewLoadingText.Visibility = Visibility.Visible;
    }

    private void ShowPreviewFrame(bool show)
    {
        _previewLoading = false;
        PreviewLoadingText.Visibility = Visibility.Collapsed;
        PreviewBox.BorderThickness = new Thickness(show ? 1 : 0);
        PreviewBox.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        PreviewEmptyText.Text = "No preview picture";   // a hint for a picture that cannot be shown replaces it after this call
        PreviewEmptyText.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    // ── The right-click menu of the preview square ───────────────────────────

    /// <summary>The file the preview menu is for: one selected video or music file (not a folder, a picture or something in an archive).</summary>
    private FileItemViewModel? PreviewMenuTarget() =>
        FileListView.SelectedItems.Count == 1
        && FileListView.SelectedItems[0] is FileItemViewModel { IsDirectory: false, IsInArchive: false } item
        && (MediaPlayerLauncher.IsVideo(item.FullPath) || DiscImage.IsVideoDisc(item.FullPath) || AudioTagReader.HasTags(item.FullPath))
            ? item : null;

    private void PreviewBox_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var item      = PreviewMenuTarget();               // a video or music file: its own preview picture
        var candidate = FolderPictureCandidate();          // a picture file in this folder that the preview shows
        bool hasFolderChoice = !string.IsNullOrEmpty(VM.CurrentPath) && LibraryStore.GetFolderPicture(VM.CurrentPath) != null;

        bool text = _previewIsText && _previewTextPath != null;
        if (item == null && candidate == null && !hasFolderChoice && !text) { e.Handled = true; return; }   // no menu where there is nothing to choose

        Visibility V(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

        // A text file's preview: only "Copy Contents" (the whole text, not just the lines shown).
        PreviewCopyTextItem.Visibility = V(text);
        if (text)
        {
            PreviewChooseItem.Visibility = PreviewScrapeItem.Visibility = PreviewNoneItem.Visibility = PreviewAutoItem.Visibility = Visibility.Collapsed;
            PreviewSaveItem.Visibility = PreviewSaveSeparator.Visibility = FolderPictureSeparator.Visibility = Visibility.Collapsed;
            FolderPictureSetItem.Visibility = FolderPictureAutoItem.Visibility = Visibility.Collapsed;
            return;
        }

        // The preview picture of a video or music file.
        var choice = item == null ? null : LibraryStore.GetPreviewChoice(item.FullPath);
        PreviewChooseItem.Visibility = V(item != null);
        PreviewScrapeItem.Visibility = V(item != null && !MediaPlayerLauncher.IsVideo(item.FullPath) && AudioTagReader.HasTags(item.FullPath));
        PreviewNoneItem.Visibility   = V(item != null && choice is not { None: true });
        PreviewAutoItem.Visibility   = V(item != null && choice != null);

        // Save As only when there is a picture to save.
        bool save = item != null && _previewSource != null;
        PreviewSaveItem.Visibility      = V(save);
        PreviewSaveSeparator.Visibility = V(save);

        // The picture of the folder (the one under the tree).
        FolderPictureSeparator.Visibility = V(item != null && (candidate != null || hasFolderChoice));
        FolderPictureSetItem.Visibility   = V(candidate != null);
        FolderPictureAutoItem.Visibility  = V(hasFolderChoice);
    }

    /// <summary>
    /// The picture file that Set as Folder Picture would choose: the picture file selected (it shows itself), or the picture file
    /// beside a video that its preview shows (a poster next to it) when that file is in the same folder. Its name alone is kept,
    /// so a picture from inside the file, a frame of a video, or a file elsewhere cannot be chosen (no file would be made for it).
    /// Null in an archive (read-only) and when nothing like that is shown.
    /// </summary>
    private string? FolderPictureCandidate()
    {
        if (_previewItem is not { IsDirectory: false, IsInArchive: false } item || string.IsNullOrEmpty(VM.CurrentPath)) return null;

        string? file = _previewSource == null
            ? (ThumbnailLoader.IsImage(item.FullPath) ? item.FullPath : null)
            : _previewSource.File;
        if (file == null) return null;

        var folder = System.IO.Path.GetDirectoryName(file);
        return string.Equals(folder?.TrimEnd('\\', '/'), VM.CurrentPath.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ? file : null;
    }

    private void FolderPictureSet_Click(object sender, RoutedEventArgs e)
    {
        if (FolderPictureCandidate() is not { } file) return;

        var name = System.IO.Path.GetFileName(file);
        var folder = VM.CurrentPath;
        LibraryService.Queue(() => LibraryStore.SetFolderPicture(folder, name));
        RefreshFolderPictureSoon();
    }

    // Right-click on the folder picture under the tree: choose a picture file, none, or the automatic one again.
    private void FolderPictureMenu_Opened(object sender, RoutedEventArgs e)
    {
        bool real   = VM.HasFolder && !VM.InArchive && System.IO.Directory.Exists(VM.CurrentPath);
        var  chosen = real ? LibraryStore.GetFolderPicture(VM.CurrentPath) : null;
        FolderPicChooseItem.IsEnabled = real;
        FolderPicNoneItem.IsEnabled   = real;
        FolderPicScrapeItem.IsEnabled = real;
        FolderPicNoneItem.Visibility  = chosen == "" ? Visibility.Collapsed : Visibility.Visible;   // already none
        FolderPicAutoItem.Visibility  = chosen != null ? Visibility.Visible : Visibility.Collapsed;   // only when there is a choice to forget

        // An audio CD: look the disc up again (the picture is the album's cover, so this is where the user looks).
        bool audioCd = real && CdDiscInfo.IsAudioCdFolder(VM.CurrentPath);
        FolderPicLookUpItem.Visibility = FolderPicLookUpSeparator.Visibility = audioCd ? Visibility.Visible : Visibility.Collapsed;

        // Not for an audio CD (its cover comes from MusicBrainz, not from this lookup).
        FolderPicCoversItem.Visibility = FolderPicCoversSeparator.Visibility = audioCd ? Visibility.Collapsed : Visibility.Visible;
        PrepareCoversItem(FolderPicCoversItem, real ? VM.CurrentPath : null);
        if (!OnlineCovers.Enabled) FolderPicCoversSeparator.Visibility = Visibility.Collapsed;
    }

    private void FolderPictureChoose_Click(object sender, RoutedEventArgs e)
    {
        var folder = VM.CurrentPath;
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title            = "Choose folder picture",
            Filter           = "Pictures|*.jpg;*.jpeg;*.jpe;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.ico|All files|*.*",
            InitialDirectory = folder,
        };
        if (dialog.ShowDialog(this) != true) return;

        if (ThumbnailLoader.Load(dialog.FileName, 300) == null)
        {
            MessageBox.Show(this, "That file is not a picture the program can show.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // The name only when the picture lies in the folder itself (it then follows a rename of the folder), else its full path.
        var picture = string.Equals(System.IO.Path.GetDirectoryName(dialog.FileName)?.TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
            ? System.IO.Path.GetFileName(dialog.FileName)
            : dialog.FileName;
        LibraryService.Queue(() => LibraryStore.SetFolderPicture(folder, picture));
        RefreshFolderPictureSoon();
    }

    private void FolderPictureNone_Click(object sender, RoutedEventArgs e)
    {
        var folder = VM.CurrentPath;
        LibraryService.Queue(() => LibraryStore.SetFolderPicture(folder, ""));   // an empty name: no picture at all
        RefreshFolderPictureSoon();
    }

    private void FolderPictureAuto_Click(object sender, RoutedEventArgs e)
    {
        var folder = VM.CurrentPath;
        LibraryService.Queue(() => LibraryStore.SetFolderPicture(folder, null));
        RefreshFolderPictureSoon();
    }

    // The folder picture is looked for again once the choice is written (the library writes in the background, in order).
    private void RefreshFolderPictureSoon()
    {
        ThumbnailService.ForgetFolder(VM.CurrentPath);   // its tile in the Icons view of the folder above

        Task.Run(() => LibraryService.WaitForQueued()).ContinueWith(_ => Dispatcher.InvokeAsync(() => VM.RefreshFolderPicture()));
    }

    /// <summary>
    /// Save Preview Picture As...: the picture shown can be saved as a file. The suggestion is the same folder and name when the
    /// picture already is a file (a poster beside the video, or the one the user chose); otherwise (a picture inside the file, or a
    /// frame of the video) it is <c>&lt;video name&gt;-poster.png</c> (.jpg for a JPEG cover) in the folder of the video, which is
    /// what the preview picture finder looks for. A frame is made again at full size, not saved at the size of the preview.
    /// </summary>
    private async void PreviewSave_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is not { } item || _previewSource is not { } source) return;

        string videoPath = item.FullPath;
        string folder, name;
        if (source.File != null)
        {
            folder = System.IO.Path.GetDirectoryName(source.File)!;
            name   = System.IO.Path.GetFileName(source.File);
        }
        else
        {
            bool jpeg = source.Bytes is { Length: > 2 } b && b[0] == 0xFF && b[1] == 0xD8;
            folder = System.IO.Path.GetDirectoryName(videoPath)!;
            name   = System.IO.Path.GetFileNameWithoutExtension(videoPath) + "-poster" + (jpeg ? ".jpg" : ".png");
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title            = "Save preview picture as",
            InitialDirectory = folder,
            FileName         = name,
            Filter           = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files|*.*",
            DefaultExt       = System.IO.Path.GetExtension(name),
            OverwritePrompt  = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        var target = dialog.FileName;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            await Task.Run(() => WritePreviewPicture(source, videoPath, target));

            // The folder shown may be the one saved into, and a new poster file may now be what the preview shows.
            if (IsSameFolder(System.IO.Path.GetDirectoryName(target), VM.CurrentPath))
            {
                var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();
                VM.RefreshCommand.Execute(null);
                ReselectInList(selected);   // the selection stays, and the preview is made again by it
            }
            ShowThumbnail(item);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot save the picture: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private static bool IsSameFolder(string? a, string? b) =>
        a != null && b != null &&
        string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    // Writes the picture in the format of the file name; the original bytes when the format is the same, otherwise it is
    // decoded and encoded again. A frame of the video is made again at full size.
    private static void WritePreviewPicture(PreviewPicture source, string videoPath, string target)
    {
        string targetExt = System.IO.Path.GetExtension(target).ToLowerInvariant();

        if (source.File != null)
        {
            if (SameFormat(System.IO.Path.GetExtension(source.File), targetExt))
            {
                if (!string.Equals(System.IO.Path.GetFullPath(source.File), System.IO.Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                    System.IO.File.Copy(source.File, target, overwrite: true);
                return;
            }
            WriteBitmap(DecodeFull(System.IO.File.ReadAllBytes(source.File)), target, targetExt);
            return;
        }

        if (source.Bytes is { } bytes)
        {
            bool jpeg = bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xD8;
            if (SameFormat(jpeg ? ".jpg" : ".png", targetExt)) System.IO.File.WriteAllBytes(target, bytes);
            else WriteBitmap(DecodeFull(bytes), target, targetExt);
            return;
        }

        // A frame: Windows' thumbnail at a large size, else ffmpeg's frame at the size of the video (as the preview was found).
        var frame = ShellThumbnail.Get(videoPath, 1920)
                    ?? (FfmpegFrame.Get(videoPath, 0) is { } jpegBytes ? DecodeFull(jpegBytes) : null)
                    ?? throw new InvalidOperationException("the frame of the video could not be made again");
        WriteBitmap(frame, target, targetExt);
    }

    private static bool SameFormat(string a, string b)
    {
        static string Norm(string e) => e.ToLowerInvariant() switch { ".jpeg" or ".jpe" or ".jfif" => ".jpg", ".tiff" => ".tif", var x => x };
        return Norm(a) == Norm(b);
    }

    private static System.Windows.Media.Imaging.BitmapSource DecodeFull(byte[] bytes)
    {
        using var stream = new System.IO.MemoryStream(bytes);
        var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
        frame.Freeze();
        return frame;
    }

    private static void WriteBitmap(System.Windows.Media.Imaging.BitmapSource bitmap, string target, string ext)
    {
        System.Windows.Media.Imaging.BitmapEncoder encoder = ext switch
        {
            ".jpg" or ".jpeg" or ".jpe" or ".jfif" => new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 92 },
            ".bmp"                                  => new System.Windows.Media.Imaging.BmpBitmapEncoder(),
            ".gif"                                  => new System.Windows.Media.Imaging.GifBitmapEncoder(),
            ".tif" or ".tiff"                       => new System.Windows.Media.Imaging.TiffBitmapEncoder(),
            _                                       => new System.Windows.Media.Imaging.PngBitmapEncoder(),
        };
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var file = System.IO.File.Create(target);
        encoder.Save(file);
    }

    private void SetPreviewChoice(FileItemViewModel item, LibraryStore.PreviewChoice? choice)
    {
        var path = item.FullPath;
        LibraryService.Queue(() => LibraryStore.SetPreviewChoice(path, choice));
        ShowThumbnail(item);
    }

    private void PreviewChoose_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is not { } item) return;

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title            = "Choose preview picture",
            Filter           = "Pictures|*.jpg;*.jpeg;*.jpe;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.ico|All files|*.*",
            InitialDirectory = System.IO.Path.GetDirectoryName(item.FullPath),
        };
        if (dialog.ShowDialog(this) != true) return;

        if (ThumbnailLoader.Load(dialog.FileName, ThumbnailDecodeWidth) == null)
        {
            MessageBox.Show(this, "That file is not a picture the program can show.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        SetPreviewChoice(item, new LibraryStore.PreviewChoice(false, dialog.FileName));
    }

    private void PreviewNone_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is { } item) SetPreviewChoice(item, new LibraryStore.PreviewChoice(true, null));
    }

    private void PreviewAuto_Click(object sender, RoutedEventArgs e)
    {
        if (PreviewMenuTarget() is { } item) SetPreviewChoice(item, null);
    }

    /// <summary>
    /// A click on the preview opens its picture in the picture viewer: a picture of the list as any other (and the viewer goes
    /// on through the pictures of the list); the cover of a music file is saved to the temporary folder first, as the
    /// cover of a folder is, and shown alone.
    /// </summary>
    private void ThumbnailImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1 && _previewIsFolder && _previewItem == null && ThumbnailImage.Source != null)
        {
            FolderPicture_MouseLeftButtonDown(sender, e);   // the picture of the folder, as under the tree
            return;
        }
        if (e.ClickCount != 1 || _previewItem == null || ThumbnailImage.Source == null) return;
        e.Handled = true;

        var item   = _previewItem;
        var source = _previewSource;
        if (source == null)
        {
            OpenInViewer(item);   // a picture file shows itself, with the pictures of the list
            return;
        }

        try
        {
            string file;
            if (source.File != null)
            {
                file = source.File;   // a picture file: the one the user chose, or the one next to the video
            }
            else
            {
                // A picture from inside the file, or a frame Windows made: saved to the temporary folder first.
                var bytes = source.Bytes;
                bool png = bytes == null || (bytes.Length > 4 && bytes[0] == 0x89 && bytes[1] == 'P');
                if (bytes == null)
                {
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(source.Image));
                    using var memory = new System.IO.MemoryStream();
                    encoder.Save(memory);
                    bytes = memory.ToArray();
                }
                file = ArchiveSupport.SaveToTemp(System.IO.Path.GetFileNameWithoutExtension(item.Name) + (png ? ".png" : ".jpg"), bytes);
            }
            new PictureViewerWindow(new[] { file }, file) { Owner = this }.ShowDialog();
            FileListView.Focus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot show the picture: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ── The drives list of This PC ────────────────────────────────────────────

    /// <summary>On This PC the drives list takes the place of the file list (they are two grids with different columns).</summary>
    private void UpdateDrivesList()
    {
        bool drives = VM.IsThisPcShown;
        DrivesListView.Visibility = drives ? Visibility.Visible : Visibility.Collapsed;
        FileListView.Visibility   = drives ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool _drivesFitQueued;

    /// <summary>Fits the columns of the drives list once the current burst of changes is over (same switch as the file list: AutoFitColumns).</summary>
    private void QueueDrivesFit()
    {
        if (_drivesFitQueued || !AppSettingsStore.Current.AutoFitColumns) return;
        _drivesFitQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _drivesFitQueued = false;
            AutoFitDriveColumns();
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Gives each column of the drives list the width of its widest text (header included), as the file list does.</summary>
    private void AutoFitDriveColumns()
    {
        if (!DrivesListView.IsLoaded || DrivesListView.View is not GridView grid) return;

        var typeface = new Typeface(DrivesListView.FontFamily, DrivesListView.FontStyle, DrivesListView.FontWeight, DrivesListView.FontStretch);
        double dpi = VisualTreeHelper.GetDpi(DrivesListView).PixelsPerDip;

        double TextWidth(string text) => string.IsNullOrEmpty(text) ? 0 :
            new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
                              DrivesListView.FontSize, Brushes.Black, new NumberSubstitution(),
                              TextFormattingMode.Display, dpi).WidthIncludingTrailingWhitespace;

        // Name, Type, File System, Total Size, Free Space, Tracking Data Location (the order of the columns in the XAML).
        Func<DriveRow, string>[] cells = { r => r.Name, r => r.TypeName, r => r.FileSystem, r => r.TotalText, r => r.FreeText, r => r.TrackingText };

        for (int i = 0; i < grid.Columns.Count && i < cells.Length; i++)
        {
            bool right = i is 3 or 4;   // the two sizes: right-aligned, with the template's 11 px margin on the right
            double width = TextWidth((grid.Columns[i].Header as string) + " ▲") + 16 + (right ? 14 : 0);
            foreach (var row in VM.DriveRows)
                width = Math.Max(width, TextWidth(cells[i](row)) + 16 + (i == 0 ? 16 + 5 : 0) + (right ? 11 : 0));   // the Name cell holds the 16 px icon and its 5 px margin
            grid.Columns[i].Width = Math.Ceiling(width);
        }
    }

    private void OpenDrive(DriveRow? drive)
    {
        if (drive != null) VM.Navigate(drive.Root);
    }

    private void DrivesListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Only a double-click on a row opens it (not on a header or a scroll bar).
        if (ItemUnder(e.OriginalSource as DependencyObject) != null) OpenDrive(DrivesListView.SelectedItem as DriveRow);
    }

    private void DrivesListView_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DrivesListView.SelectedItem is DriveRow drive)
        {
            OpenDrive(drive);
            e.Handled = true;
        }
    }

    private static ListViewItem? ItemUnder(DependencyObject? d)
    {
        for (; d != null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is ListViewItem item) return item;
        return null;
    }

    /// <summary>A right-click selects the drive under the mouse, as in the file list.</summary>
    private void DrivesListView_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ItemUnder(e.OriginalSource as DependencyObject) is { } item) item.IsSelected = true;
    }

    /// <summary>The menu of a drive, built in code (a menu with handlers inside a style once stopped the window from loading).</summary>
    private void DrivesListView_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ItemUnder(e.OriginalSource as DependencyObject)?.DataContext is not DriveRow drive) return;
        ShowDriveMenu(drive, null);
        e.Handled = true;
    }

    /// <summary>The menu key on a drive (also the X button of a game controller). On the release: the menu would close again otherwise.</summary>
    private void DrivesListView_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Apps || DrivesListView.SelectedItem is not DriveRow drive) return;
        ShowDriveMenu(drive, DrivesListView.ItemContainerGenerator.ContainerFromItem(drive) as ListViewItem);
        e.Handled = true;
    }

    /// <param name="row">The row the menu opens below (from the keyboard); null opens it at the mouse.</param>
    private void ShowDriveMenu(DriveRow drive, ListViewItem? row)
    {
        var menu = new ContextMenu();
        MenuItem Add(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }

        Add("Open", () => OpenDrive(drive)).FontWeight = FontWeights.Bold;
        Add("Open in new tab", () => VM.OpenNewTab(drive.Root, activate: true));
        Add("Open in Windows Explorer", () => OpenInWindowsExplorer(drive.Root));
        menu.Items.Add(new Separator());
        var dataItem = Add(DriveDataHeader, () => ToggleDriveData(drive.Root));
        PrepareDriveDataItem(dataItem, drive.Root);
        PrepareCleanUpItem(Add(CleanUpHeader, () => CleanUpDriveData(drive.Root)), drive.Root);
        if (CdDiscInfo.IsAudioCdFolder(drive.Root))
            Add("Look up this disc again", () => LookUpDiscAgain(drive.Root)).ToolTip = "Ask MusicBrainz again for the titles and the cover of this audio CD. What is new replaces what is kept on this computer.";
        menu.Items.Add(new Separator());
        if (DriveEject.CanEject(drive.Root))
        {
            Add("Eject", () => EjectDisc(drive.Root)).ToolTip = "Eject the disc from this drive.";
            menu.Items.Add(new Separator());
        }
        Add("Properties", () => PropertiesHelper.Show(new[] { drive.Root }));
        Add("More options", () => Dispatcher.BeginInvoke(() => ShowWindowsMenuForFolder(drive.Root), DispatcherPriority.Background));

        menu.PlacementTarget = DrivesListView;
        if (row != null)
        {
            menu.PlacementTarget = row;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        }
        menu.IsOpen = true;
    }

    private void FileListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Quick clicks on a scroll bar (to page down) must not open the selected item.
        for (var d = e.OriginalSource as DependencyObject; d != null && d != FileListView; d = d is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            // (a double-click on a header or the divider between two headers only fits that column: it opens nothing)
            if (d is System.Windows.Controls.Primitives.ScrollBar or GridViewColumnHeader)
            {
                e.Handled = true;
                return;
            }
        }

        // A double-click on the Rating or Expectation cell edits it (as in TeraTool); anywhere else it opens the item.
        var column = ColumnUnderMouse(e);
        if (column is SortColumn.Rating or SortColumn.Expectation && FileListView.SelectedItem is FileItemViewModel)
        {
            RateSelectedItems(rating: column == SortColumn.Rating);
            e.Handled = true;
            return;
        }

        if (FileListView.SelectedItem is FileItemViewModel item)
            OpenItem(item);
    }

    /// <summary>The column of the cell under the mouse in a list row (null for a header, the empty space, or outside a row).</summary>
    private SortColumn? ColumnUnderMouse(MouseButtonEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null; d = d is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (d is not GridViewRowPresenter presenter) continue;

            // The cells are laid out from the left edge of the row, one column after the other.
            double x = e.GetPosition(presenter).X, left = 0;
            foreach (var column in ListGrid.Columns)
            {
                if (x < left + column.ActualWidth)
                    return _layout.FirstOrDefault(c => c.Column == column)?.Key;
                left += column.ActualWidth;
            }
            return null;
        }
        return null;
    }

    /// <summary>A picture opens in the picture viewer of this app (not in the program Windows has for it); anything else as usual.</summary>
    private void OpenItem(FileItemViewModel item)
    {
        // A bookmark made from a web folder of this program opens here, as a folder in a new tab (every other .url opens in the browser).
        if (!item.IsDirectory && !item.IsInArchive && BookmarkStore.IsWebFolderBookmark(item.FullPath)
            && BookmarkStore.ReadUrlOf(item.FullPath) is { Length: > 0 } webUrl)
        {
            VM.OpenNewTab(WebFolder.Normalize(Uri.UnescapeDataString(webUrl)), activate: true);
            return;
        }

        // A bookmark (a shortcut in the Bookmarks folder) opens what it points to, the way this program opens it: a folder in a
        // new tab, video and music in SweWolf Media Player, a picture in the viewer.
        if (!item.IsDirectory && !item.IsInArchive && BookmarkStore.TargetOfBookmarkFile(item.FullPath, out var startMs) is { } target)
        {
            OpenBookmarkTarget(target, startMs);
            return;
        }

        // Search results: a folder (or a packed file) opens in a new tab, so the results stay where they are.
        // (A disc image is not one of them: it is a file, and goes the way it does in a folder: player, associated program or its own tab.)
        if (VM.InSearch && (item.IsDirectory || ArchiveSupport.IsTreeArchiveName(item.Name)))
        {
            VM.OpenNewTab(item.FullPath, activate: true);
            return;
        }

        // A workspace or session file: asks whether to open it as one (or as the file it is).
        if (TryOpenAsTabSet(item)) return;

        if (!item.IsDirectory && ThumbnailLoader.IsImage(item.FullPath))
            OpenInViewer(item);
        else if (!TryPlayFromItem(item))
            VM.OpenItem(item);
    }

    /// <summary>Opens what a bookmark points to; <paramref name="startMs"/> is the point in a video or music file where it starts (null: the usual way).</summary>
    private void OpenBookmarkTarget(string target, long? startMs = null)
    {
        if (System.IO.Directory.Exists(target))
        {
            VM.OpenNewTab(target, activate: true);
            return;
        }

        if (!System.IO.File.Exists(target))
        {
            MessageBox.Show(this, $"\"{target}\" is not there any more. The drive may not be connected.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var name = System.IO.Path.GetFileName(target);
        if (ThumbnailLoader.IsImage(target))
        {
            var viewer = CreateViewer(QuickPictureList(System.IO.Path.GetDirectoryName(target) ?? "", target), target, owner: this);
            viewer.ShowDialog();
            AfterViewer(viewer);
        }
        else if (MediaPlayerLauncher.IsMedia(name))
        {
            // With a start point the saved resume point is not used or asked about.
            if (MediaPlayerLauncher.Open(target, null, startMs ?? 0, noResume: startMs.HasValue) == LaunchResult.UseDefaultProgram) FolderTabViewModel.OpenFile(target);
        }
        else
            FolderTabViewModel.OpenFile(target);
    }

    private void OpenInViewer(FileItemViewModel item)
    {
        var viewer = CreateViewer(PicturesInList(), item.FullPath, owner: this);
        viewer.ShowDialog();
        AfterViewer(viewer);
    }

    /// <summary>
    /// The program was started with a picture: the viewer opens at once, alone, with no Explorer window (the folder is not even
    /// opened in the Explorer yet, which costs time). Esc, X and the window's close button end the program; "Close" in the
    /// viewer's right-click menu goes on to the Explorer, in the folder of the picture.
    /// </summary>
    public void RunPictureOnly(string imagePath, bool openLast = false)
    {
        var folder = System.IO.Path.GetDirectoryName(imagePath) ?? "";

        var viewer = CreateViewer(QuickPictureList(folder, imagePath), imagePath, owner: null);
        if (openLast) ApplyOpenLast(viewer);

        // "Close" in the viewer's menu: the Explorer is made ready while the viewer stays on screen with an hourglass (the tree
        // takes a few seconds), then the viewer closes. Esc and the other ways out just end the program (ExitApplication).
        bool leaving = false;
        viewer.CloseToExplorerHandler = () =>
        {
            if (leaving) return;
            leaving = true;
            Mouse.OverrideCursor = Cursors.Wait;

            // The folder of the picture last shown (the viewer may have gone on to another folder).
            var shownFolder = System.IO.Path.GetDirectoryName(viewer.CurrentPath) ?? folder;
            if (!string.Equals(VM.ActiveTab.CurrentPath?.TrimEnd('\\', '/'), shownFolder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                VM.Navigate(shownFolder);

            ContentRendered += (_, _) =>
            {
                Mouse.OverrideCursor = null;
                viewer.Close();   // the Explorer is under it and shows now
                Activate();
            };
            Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;   // the Explorer is the program now
            Show();
        };

        viewer.ShowDialog();

        if (viewer.ExitApplication)
        {
            Application.Current.Shutdown();
            return;
        }

        AfterViewer(viewer);   // the Explorer is shown already
    }

    /// <summary>
    /// The pictures of a folder in the order the Explorer's list would show them (the sort the user chose for that folder, else
    /// by name), without opening the folder in the Explorer: hidden files are left out, the picture asked for is always there.
    /// </summary>
    private List<string> QuickPictureList(string folder, string imagePath)
    {
        var items = new List<FileItemViewModel>();
        try
        {
            foreach (var file in new System.IO.DirectoryInfo(folder).EnumerateFiles())
            {
                if (!ThumbnailLoader.IsImage(file.FullName)) continue;
                if (HiddenItems.IsHiddenFile(file.Attributes, file.Name)) continue;

                items.Add(new FileItemViewModel
                {
                    Name = file.Name, FullPath = file.FullName, IsDirectory = false,
                    DateModified = file.LastWriteTime, DateCreated = file.CreationTime, Size = file.Length,
                });
            }
        }
        catch { /* the folder cannot be read: the picture asked for is shown alone */ }

        var (column, ascending) = VM.Shared.TryGetFolderSortOrInherited(folder, out var saved) ? saved : (SortColumn.Name, true);
        items.Sort((x, y) => new FileItemComparer(column, ascending).Compare(x, y));

        var pictures = items.Select(i => i.FullPath).ToList();
        if (!pictures.Contains(imagePath, StringComparer.OrdinalIgnoreCase)) pictures.Insert(0, imagePath);
        return pictures;
    }

    /// <summary>--open-last-picture: a maximized window (not full screen), the host URL shown, and the newest picture shown automatically.</summary>
    private static void ApplyOpenLast(PictureViewerWindow viewer)
    {
        viewer.StartInWindow = true;
        viewer.ShowHostUrlAtStart = true;
        viewer.StartWithNewest = true;
    }

    private PictureViewerWindow CreateViewer(List<string> pictures, string current, Window? owner)
    {
        var viewer = new PictureViewerWindow(pictures, current) { IsPlaylist = VM.InPlaylist };
        if (owner != null) viewer.Owner = owner;

        // At the end of the list the viewer can go on to the next folder with pictures (tree order, same drive).
        // The search runs on a background thread, where VM (it reads the DataContext) must not be used: take what it needs here.
        var shared = VM.Shared;
        var tab    = VM.ActiveTab;
        var root   = VM.TreeRootPath;   // with a root for the tree there is no next folder above it
        viewer.FindNextFolder = (folder, cancel) =>
            NextFolderFinder.Find(folder, shared.GetTreeSort, tab.ShowsHiddenInTree, cancel, root);
        viewer.OpenFolder = folder =>
        {
            VM.Navigate(folder);   // the list, the tree and the address bar follow
            return string.Equals(VM.ActiveTab.CurrentPath?.TrimEnd('\\', '/'), folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
                ? PicturesInList()
                : null;
        };
        // Pictures another program added while the viewer is open: the folder is read again at the end of the list. With a filter
        // on in the Explorer the list as filtered is kept (the viewer goes through what the list shows).
        viewer.RefreshPictures = (folder, current) =>
            FilterBar.Visibility == Visibility.Visible && (FilterBox.Text.Length > 0 || _ratingMode != RatingAny || _dateMode != DateAny) && !VM.InPlaylist
                ? PicturesInList()
                : QuickPictureList(folder, current);
        viewer.MoveCopy = MoveCopyForViewer;
        // "Show host URL" is off every time the viewer opens (--open-last-picture turns it on, see ApplyOpenLast)
        viewer.GetHostUrl = path => ReadWebOrigin(path, wantArchive: !System.IO.File.Exists(path))?.HostUrl;
        viewer.GetMarks  = path => VM.GetMarks(path);
        viewer.SetRating = (path, value) =>
        {
            VM.SetRating(new[] { path }, value);   // the list and the label under the tree follow
            if (value != null) ShowColumn(SortColumn.Rating);
        };
        viewer.PictureChanged += path =>
        {
            SelectInList(path);      // the list follows the viewer
            // A picture shown here is a picture opened, except in "Show Newest Picture Automatically": that is a preview, not a reading.
            if (!viewer.NewestOn) VM.MarkPathRead(path);
        };
        return viewer;
    }

    private void AfterViewer(PictureViewerWindow viewer)
    {
        if (viewer.AnyDeleted)
            VM.RefreshCommand.Execute(null);   // pictures went to the Recycle Bin
        if (viewer.ShowInFolder && viewer.CurrentPath.Length > 0)
        {
            // "Close and open folder in new tab": the folder of the picture last shown is opened in a new tab and the picture is selected. A program
            // started on a picture (no owner) has just one tab, made ready for this: it is used.
            if (viewer.Owner != null)
                VM.OpenNewTab(System.IO.Path.GetDirectoryName(viewer.CurrentPath) ?? "", activate: true);
            GoToItem(viewer.CurrentPath);
            return;
        }
        SelectInList(viewer.CurrentPath);
        FileListView.Focus();
    }

    /// <summary>The pictures of the list, in the order it shows them: the viewer goes through them.</summary>
    private List<string> PicturesInList() =>
        FileListView.Items.OfType<FileItemViewModel>()
            .Where(i => !i.IsDirectory && ThumbnailLoader.IsImage(i.FullPath))
            .Select(i => i.FullPath)
            .ToList();

    /// <summary>
    /// A file named on the command line (by SweWolf Media Player and the other sibling programs), and the bookmark of a file: its
    /// folder is opened and the file is selected and has the focus. Nothing is played or opened. A hidden file is shown (the folder's hidden items are turned on).
    /// </summary>
    private void GoToFile(string file) => GoToItem(file);

    /// <summary>
    /// Shows a file or folder in its folder: the folder is opened (the tree follows and selects it; a tree locked to a root keeps its root
    /// when the folder is under it, else it goes back to the normal tree), the item is selected in the list and the list gets the focus.
    /// Nothing is played or opened. This one item is shown even when it is hidden (the folder's hidden items are turned on for it).
    /// A folder that the list does not show (the Folders button is off) is opened itself instead. Returns the item, or null.
    /// </summary>
    private FileItemViewModel? GoToItem(string path)
    {
        path = path.TrimEnd('\\', '/') is { Length: > 2 } t ? t : path;
        var folder = System.IO.Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder))
        {
            VM.Navigate(path);   // a drive: nothing above it to select it in
            return null;
        }

        VM.Navigate(folder);

        FileItemViewModel? Find() => VM.CurrentItems.FirstOrDefault(i => string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase));

        var item = Find();
        if (item == null)
        {
            VM.ActiveTab.ShowHiddenItems();   // a hidden item would not be listed
            item = Find();
        }
        if (item == null)
        {
            if (System.IO.Directory.Exists(path)) VM.Navigate(path);   // the list shows no folders: go into it
            return null;
        }

        FileListView.SelectedItem = item;
        FileListView.ScrollIntoView(item);
        FileListView.Focus();
        KeepInViewWhileSettling(item);
        return item;
    }

    /// <summary>
    /// The list is still changing right after a folder is opened (the sort is applied, the window is maximized, the info panel and the
    /// columns are fitted, the list is read again), so a single ScrollIntoView can end up with the item outside the visible part.
    /// Scroll to it again after the layout has settled, a few times, as long as it is still the selected item.
    /// </summary>
    private void KeepInViewWhileSettling(FileItemViewModel item)
    {
        void Again()
        {
            if (!ReferenceEquals(FileListView.SelectedItem, item) || !FileListView.Items.Contains(item)) return;
            FileListView.UpdateLayout();
            FileListView.ScrollIntoView(item);
        }

        Dispatcher.BeginInvoke(Again, System.Windows.Threading.DispatcherPriority.ContextIdle);
        foreach (var ms in new[] { 250, 700, 1500 })
        {
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += (_, _) => { timer.Stop(); Again(); };
            timer.Start();
        }
    }

    /// <summary>The address bar's item (file or folder) is shown in its folder and selected, without being opened (Shift+Enter, and the Go arrow's menu).</summary>
    private void ShowItemFromAddress()
    {
        var path = FolderTabViewModel.TidyTypedPath(AddressBar.Text);
        if (path.Length == 0) return;
        if (System.IO.File.Exists(path) || System.IO.Directory.Exists(path)) GoToItem(path);
        else VM.Navigate(path);   // says that it was not found
    }

    private void SelectInList(string path)
    {
        var item = FileListView.Items.OfType<FileItemViewModel>()
            .FirstOrDefault(i => string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase));
        if (item == null) return;

        FileListView.SelectedItem = item;
        FileListView.ScrollIntoView(item);
    }

    private readonly TypeAhead _typeAhead = new();

    /// <summary>
    /// A letter typed in the list goes to the next item whose name starts with it (again: the one after that; several letters quickly:
    /// the first name that starts with all of them), as in Windows Explorer. The name is the one the list shows.
    /// </summary>
    private void FileListView_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var typed = e.Text;
        if (string.IsNullOrEmpty(typed) || typed.Any(char.IsControl)) return;

        var items = FileListView.Items.OfType<FileItemViewModel>().ToList();
        if (items.Count == 0) return;

        int current = FileListView.SelectedItem is FileItemViewModel sel ? items.IndexOf(sel) : -1;
        int found = _typeAhead.Next(items.Select(i => i.DisplayName).ToList(), current, typed, DateTime.UtcNow);
        e.Handled = true;
        if (found < 0) return;

        var item = items[found];
        FileListView.SelectedItem = item;   // only this one (any other selected items are let go, as in Explorer)
        FileListView.ScrollIntoView(item);
        FileListView.UpdateLayout();
        (FileListView.ItemContainerGenerator.ContainerFromItem(item) as ListViewItem)?.Focus();   // the arrow keys go on from here
    }

    private readonly TypeAhead _treeTypeAhead = new();

    /// <summary>
    /// A letter typed in the tree goes to the next visible node whose name starts with it, as in Windows Explorer: only nodes that are
    /// already shown count (nothing is expanded by typing), children of expanded nodes included, in the order they appear.
    /// </summary>
    private void NavigationTree_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var typed = e.Text;
        if (string.IsNullOrEmpty(typed) || typed.Any(char.IsControl)) return;

        var nodes = new List<List<TreeItemViewModel>>();   // each entry: the path from a top node down to the visible node
        void Walk(IEnumerable<TreeItemViewModel> level, List<TreeItemViewModel> parents)
        {
            foreach (var node in level)
            {
                var path = new List<TreeItemViewModel>(parents) { node };
                nodes.Add(path);
                if (node.IsExpanded) Walk(node.Children, path);
            }
        }
        Walk(VM.TreeItems, new List<TreeItemViewModel>());
        if (nodes.Count == 0) return;

        int current = NavigationTree.SelectedItem is TreeItemViewModel sel ? nodes.FindIndex(p => p[^1] == sel) : -1;
        int found = _treeTypeAhead.Next(nodes.Select(p => p[^1].Name).ToList(), current, typed, DateTime.UtcNow);
        e.Handled = true;
        if (found < 0) return;

        var target = nodes[found];
        target[^1].IsSelected = true;

        // Give the node the keyboard focus (the arrow keys go on from here): walk down through the containers.
        NavigationTree.UpdateLayout();
        ItemsControl level2 = NavigationTree;
        foreach (var node in target)
        {
            if (level2.ItemContainerGenerator.ContainerFromItem(node) is not TreeViewItem container) return;
            level2 = container;
        }
        ((TreeViewItem)level2).BringIntoView();
        ((TreeViewItem)level2).Focus();
    }

    private void FileListView_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return && FileListView.SelectedItem is FileItemViewModel openItem)
        {
            OpenItem(openItem);
            e.Handled = true;
        }
        else if (e.Key == Key.System && e.SystemKey == Key.Return)   // Alt+Enter
        {
            ShowProperties();
            e.Handled = true;
        }
        else if (e.Key == Key.F2 && !VM.InArchive && FileListView.SelectedItems.Count > 0)
        {
            RenameSelectionFromList();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.R or Key.E)   // as in TeraTool
        {
            RateSelectedItems(rating: e.Key == Key.R);
            e.Handled = true;
        }
    }

    // ── Rating and expectation ────────────────────────────────────────────────

    private void CtxRating_Click(object sender, RoutedEventArgs e)
    {
        if (_menuMode == ListMenuMode.Empty) RateFolder(VM.CurrentPath, rating: true);
        else RateSelectedItems(rating: true);
    }

    private void CtxExpectation_Click(object sender, RoutedEventArgs e)
    {
        if (_menuMode == ListMenuMode.Empty) RateFolder(VM.CurrentPath, rating: false);
        else RateSelectedItems(rating: false);
    }

    private void TreeCtxRating_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) RateFolder(_treeMenuNode.FullPath, rating: true);
    }

    private void TreeCtxExpectation_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) RateFolder(_treeMenuNode.FullPath, rating: false);
    }

    // ── Tags of a folder (its desktop.ini, as in TeraTool's Set Tags) ─────────

    private void TreeCtxTags_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) EditFolderTags(_treeMenuNode.FullPath);
    }

    /// <summary>A double-click on the "Tags: ..." line under the tree edits the current folder's tags.</summary>
    private void FolderTags_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2) return;
        e.Handled = true;
        EditFolderTags(VM.ActiveTab.FolderPath);
    }

    /// <summary>Asks for the tags of a folder (the box starts with the present ones; empty removes them) and writes them to its desktop.ini.</summary>
    private void EditFolderTags(string folder)
    {
        if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder)) return;   // This PC, a folder in an archive

        var name = System.IO.Path.GetFileName(folder.TrimEnd('\\', '/'));
        if (name.Length == 0) name = folder;

        var dlg = new InputDialog("Set tags", $"Tags of \"{name}\" (separated by semicolons):", FolderTagReader.Read(folder) ?? "") { Owner = this, Width = 560 };
        if (dlg.ShowDialog() != true) return;

        if (!FolderTagWriter.TrySet(folder, dlg.InputText, out var error))
        {
            MessageBox.Show(this, $"The tags could not be saved:\n{error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // The line under the tree is for the current folder only.
        if (string.Equals(SharedState.Key(folder), SharedState.Key(VM.CurrentPath), StringComparison.OrdinalIgnoreCase))
            VM.ActiveTab.ReloadFolderTags();
    }

    // The two lines under the tree: a click edits the current folder's value.
    private void FolderRating_Click(object sender, MouseButtonEventArgs e)      => RateFolder(VM.ActiveTab.FolderPath, rating: true);
    private void FolderExpectation_Click(object sender, MouseButtonEventArgs e) => RateFolder(VM.ActiveTab.FolderPath, rating: false);

    /// <summary>Ctrl+R / Ctrl+E on the list: every selected item gets the value (the box starts with the first one's).</summary>
    private void RateSelectedItems(bool rating)
    {
        var items = FileListView.SelectedItems.OfType<FileItemViewModel>().ToList();
        if (items.Count == 0) return;

        var first = items[0];
        RateItems(items.Select(i => i.FullPath).ToList(), new LibraryStore.Marks(first.Rating, first.Expectation), rating);
    }

    private void RateFolder(string path, bool rating)
    {
        if (string.IsNullOrEmpty(path)) return;
        RateItems(new[] { path }, VM.GetMarks(path), rating);
    }

    /// <summary>
    /// Asks for a rating or an expectation and sets it. A number from 1 to 10 sets it, anything else removes it
    /// (blank, text, zero, negative, more than 10): see <see cref="RatingRules"/>. Cancel changes nothing.
    /// </summary>
    private void RateItems(IReadOnlyCollection<string> paths, LibraryStore.Marks current, bool rating)
    {
        var dialog = new InputDialog(
            rating ? "Rating" : "Expectation",
            rating ? "Rating from 1 to 10. Leave it empty to remove it:"
                   : "Expectation from 1 to 10 (decimals allowed). Leave it empty to remove it:",
            rating ? RatingRules.Format(current.Rating) : RatingRules.Format(current.Expectation)) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        if (rating)
        {
            var value = RatingRules.ParseRating(dialog.InputText);
            VM.SetRating(paths, value);
            if (value != null) ShowColumn(SortColumn.Rating);
        }
        else
        {
            var value = RatingRules.ParseExpectation(dialog.InputText);
            VM.SetExpectation(paths, value);
            if (value != null) ShowColumn(SortColumn.Expectation);
        }
    }

    /// <summary>The column of a value that was just set shows itself if it was hidden (TeraTool did the same).</summary>
    private void ShowColumn(SortColumn key)
    {
        var info = _layout.FirstOrDefault(c => c.Key == key);
        if (info == null || info.Visible) return;

        SyncLayoutFromGrid();
        info.Visible = true;
        ApplyColumns();
        SaveColumnLayout();
        SaveFolderColumns();
        QueueAutoFit();
    }

    // ── Context menu ──────────────────────────────────────────────────────────

    /// <summary>
    /// What the list's right-click menu is for: <b>Files</b> (one or more files, or several items: only what acts on them),
    /// <b>FolderRow</b> (exactly one folder row: the same as the tree's menu for that folder, so Paste and New go into it) or
    /// <b>Empty</b> (the empty part of the list, or the info panel under it: the folder shown).
    /// </summary>
    private enum ListMenuMode { Files, FolderRow, Empty }

    private ListMenuMode _menuMode = ListMenuMode.Empty;

    /// <summary>The folder the list's menu acts on in folder mode: the folder row clicked, else (empty area) the folder shown.</summary>
    private string ListMenuFolder() =>
        _menuMode == ListMenuMode.FolderRow && FileListView.SelectedItem is FileItemViewModel { IsDirectory: true } dir
            ? dir.FullPath
            : VM.CurrentPath;

    /// <summary>A right-click on the info panel (the info line, the empty parts) gives the list's menu for the folder shown.</summary>
    private void InfoPanel_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (!VM.HasFolder) return;
        if (e.OriginalSource is DependencyObject src && FileButtons.IsAncestorOf(src)) return;   // the five buttons have menus of their own

        // Only the info line (the strip with "File 6/7") counts; the details, picture, plot and boxes under it are as before.
        double lineBottom = InfoPanel.BorderThickness.Top + InfoPanel.Padding.Top + 24;
        if (Mouse.GetPosition(InfoPanel).Y > lineBottom) return;

        e.Handled = true;
        _contextOverEmpty = true;
        FileContextMenu.PlacementTarget = FileListView;
        FileContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        FileContextMenu.IsOpen = true;
    }

    private static readonly HashSet<string> EmptyAreaItems = new()
    {
        "Sort by",   // the Icons view's own item (see UpdateIconSortMenu)
        "Open in Windows Explorer", "Add to Bookmarks", "Paste", "Create playlist...", "Mirror to folder...",
        "Rating...", "Expectation...", "Open in Terminal", "Open in PowerShell", "Open in Command Prompt",
        "New folder", "New text document...", "New file from clipboard", "Look up this disc again", "Eject", "Properties", "More options"
    };

    private static readonly HashSet<string> FolderOnlyItems = new()
    {
        "Paste", "Create playlist...", "Open in Terminal", "Open in PowerShell", "Open in Command Prompt",
        "New folder", "New text document...", "New file from clipboard", "Look up this disc again", "Eject"
    };

    /// <summary>Hides what does not belong to the kind of click, then the separators that are left with nothing between them.</summary>
    private void ApplyListMenuMode(ContextMenu menu)
    {
        foreach (var mi in menu.Items.OfType<MenuItem>())
        {
            var header = mi.Header as string;
            if (header == null) continue;

            bool hide = _menuMode switch
            {
                ListMenuMode.Empty => !EmptyAreaItems.Contains(header),
                ListMenuMode.Files => FolderOnlyItems.Contains(header),
                _ => false
            };
            if (hide) mi.Visibility = Visibility.Collapsed;
        }

        // Send to VirusTotal and File Info Viewer belong to one file only.
        if (_menuMode != ListMenuMode.Files)
        {
            ListVirusTotalItem.Visibility = Visibility.Collapsed;
            ListFileInfoItem.Visibility = Visibility.Collapsed;
        }

        // On a read-only disc (an audio CD ...) everything that writes is hidden, not only disabled: the menu is long enough already.
        if (VM.HasFolder && ReadOnlyVolume.Is(ListMenuFolder()))
            foreach (var mi in menu.Items.OfType<MenuItem>())
                if (mi.Header is string h && WriteItems.Contains(h)) mi.Visibility = Visibility.Collapsed;

        TidySeparators(menu);
    }

    /// <summary>The menu items that change what is on the disk; hidden on a read-only volume.</summary>
    private static readonly HashSet<string> WriteItems = new()
    {
        "Cut", "Paste", "Delete", "Remove from playlist", "Rename...", "Hide", "Unhide", "Rename all selected music files and video files using smart rename",
        "Create playlist...", "Set tags...", "New folder", "New text document...", "New file from clipboard"
    };

    /// <summary>Shows a separator only when a visible item lies on both sides of it.</summary>
    private static void TidySeparators(ContextMenu menu)
    {
        bool itemBefore = false;
        Separator? pending = null;
        foreach (var item in menu.Items)
        {
            if (item is Separator s)
            {
                s.Visibility = Visibility.Collapsed;
                if (itemBefore) pending = s;
            }
            else if (item is UIElement { Visibility: Visibility.Visible })
            {
                if (pending != null) { pending.Visibility = Visibility.Visible; pending = null; }
                itemBefore = true;
            }
        }
    }

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        int selectedCount = FileListView.SelectedItems.Count;
        _menuMode = _contextOverEmpty || selectedCount == 0 ? ListMenuMode.Empty
                  : selectedCount == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: true } ? ListMenuMode.FolderRow
                  : ListMenuMode.Files;

        // Start from everything shown: the code below and ApplyListMenuMode hide what does not fit this time.
        foreach (var item in ((ContextMenu)sender).Items.OfType<UIElement>()) item.Visibility = Visibility.Visible;

        bool hasSelection = _menuMode != ListMenuMode.Empty && FileListView.SelectedItem != null;
        bool canPaste    = VM.PasteCommand.CanExecute(null)
                       || (VM.HasFolder && !VM.InArchive && ClipboardFile.Detect() == ClipboardFile.Kind.Image);   // a picture: Paste offers to save it as a PNG, as Ctrl+V does
        bool inArchive    = VM.InArchive;   // read-only: files can be opened and copied out, nothing else
        bool hasFolder    = VM.HasFolder;   // false on This PC and Quick Access: the list is empty and there is no folder to act on
        string menuFolder = ListMenuFolder();   // where Paste and New go: the folder row clicked, else the folder shown
        bool menuFolderOk = hasFolder && !string.IsNullOrEmpty(menuFolder) && System.IO.Directory.Exists(menuFolder);

        // Read the SendTo folder each time, so new shortcuts show up at once.
        FillSendToMenu(SendToMenu, hasSelection && !inArchive ? SendToHelper.GetEntries() : new(), SendToItem_Click);

        ShowTerminalItems(ListTerminalSeparator, TerminalItems(ListTerminalItem, ListPowerShellItem, ListCommandItem), ListTerminalFolder());
        bool oneFile = _menuMode == ListMenuMode.Files && FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: false };
        ShowFileInfoItem(ListFileInfoItem, oneFile);
        var selFiles = _menuMode == ListMenuMode.Files
            ? FileListView.SelectedItems.OfType<FileItemViewModel>().ToList() : new List<FileItemViewModel>();
        var selNames = selFiles.Any(f => f.IsDirectory) ? new List<string>() : selFiles.Select(f => f.Name).ToList();
        ShowSiblingItems(selNames);
        ShowVirusTotalItem(ListVirusTotalSeparator, ListVirusTotalItem, oneFile);

        var menu = (ContextMenu)sender;

        // Hide or Unhide: Unhide when every selected item (on the disk) has the Hidden attribute already.
        bool allHaveHidden = false;
        if (hasSelection && !inArchive)
        {
            var sel = FileListView.SelectedItems.OfType<FileItemViewModel>().Take(200).ToList();
            try { allHaveHidden = sel.Count > 0 && sel.All(i => (System.IO.File.GetAttributes(i.FullPath) & System.IO.FileAttributes.Hidden) != 0); }
            catch { allHaveHidden = false; }
        }

        foreach (var mi in menu.Items.OfType<MenuItem>())
        {
            if (mi.Header is "Hide" or "Unhide") mi.Header = allHaveHidden ? "Unhide" : "Hide";

            // In a playlist "Delete" takes the entries out of the list (the files stay).
            if (mi.Header is "Delete" or "Remove from playlist") mi.Header = VM.InPlaylist ? "Remove from playlist" : "Delete";

            // "Edit" (right under Open, as in Windows Explorer) only for one file whose type has an edit command (.bat, .cmd, pictures ...).
            if (mi.Header is "Edit")
                mi.Visibility = FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: false } editItem
                                && EditVerb.Exists(editItem.Name) ? Visibility.Visible : Visibility.Collapsed;

            // "Edit with SweWolf Media Player": one video or music file on the disk, and only when the player is found.
            if (mi.Header is "Edit with SweWolf Media Player")
            {
                var playerExe = FileListView.SelectedItems.Count == 1 && !inArchive
                                && FileListView.SelectedItem is FileItemViewModel { IsDirectory: false, IsInArchive: false } playerItem
                                && MediaPlayerLauncher.IsMedia(playerItem.Name) ? MediaPlayerLauncher.FindPlayer() : null;
                mi.Visibility = playerExe != null ? Visibility.Visible : Visibility.Collapsed;
                if (playerExe != null && mi.Icon == null && MediaPlayerLauncher.GetIcon(playerExe) is { } playerIcon)
                    mi.Icon = new Image { Source = playerIcon, Width = 16, Height = 16 };
            }

            // As in Windows Explorer, programs and scripts have no "Open with": it is not shown for them (it did nothing).
            if (mi.Header is "Open with...")
                mi.Visibility = FileListView.SelectedItem is FileItemViewModel { IsDirectory: false } openWithItem && !OpenWithHelper.IsNotApplicable(openWithItem.Name)
                    ? Visibility.Visible : Visibility.Collapsed;

            mi.IsEnabled = mi.Header switch
            {
                "Open"       => hasSelection,
                "Open with..." => FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: false },
                "Send to"    => hasSelection && !inArchive,
                "Add to Bookmarks" => (!inArchive && (hasSelection || (hasFolder && System.IO.Directory.Exists(VM.CurrentPath))))
                                      || (hasFolder && WebFolder.IsWebPath(VM.CurrentPath)),   // a web folder is bookmarked as an Internet shortcut
                "Open in Windows Explorer" => ListExplorerTarget() is { } explorerTarget
                                              && (System.IO.File.Exists(explorerTarget) || System.IO.Directory.Exists(explorerTarget)),
                "Open in new tab" => FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: true },
                "Cut"        => hasSelection && !inArchive,
                "Copy"       => hasSelection,
                "Paste"      => canPaste,
                "Copy as path" => hasSelection,
                "Create shortcut..." => hasSelection && !inArchive,   // a shortcut cannot point inside a compressed file
                "Create playlist..." => !inArchive && menuFolderOk,
                "Mark as read" or "Mark as unread" => hasSelection,
                "Rating..." or "Expectation..." => hasSelection || (_menuMode == ListMenuMode.Empty && hasFolder && !string.IsNullOrEmpty(VM.CurrentPath)),
                "Delete" or "Remove from playlist" => hasSelection && (!inArchive || VM.InPlaylist),
                "Rename..."  => hasSelection && !inArchive,
                "Hide" or "Unhide" => hasSelection && !inArchive && !VM.InPlaylist,
                "Rename all selected music files and video files using smart rename" =>
                    !inArchive && FileListView.SelectedItems.OfType<FileItemViewModel>().Any(i => !i.IsDirectory && !i.IsInArchive && SmartName.Applies(i.Name)),
                "New folder" => !inArchive && menuFolderOk,
                "New text document..." => !inArchive && menuFolderOk && !FolderTabViewModel.IsUnderBookmarks(menuFolder),
                "New file from clipboard" => !inArchive && menuFolderOk
                                             && !FolderTabViewModel.IsUnderBookmarks(menuFolder) && ClipboardFile.Detect() != ClipboardFile.Kind.None,
                "Properties" => !inArchive && (hasSelection || hasFolder),
                "More options" => !inArchive && (hasSelection || (hasFolder && System.IO.Directory.Exists(VM.CurrentPath))),
                _            => true
            };

            // Only the change that makes sense: unread files can be marked read, read files unread (both for a mixed selection).
            var files = FileListView.SelectedItems.OfType<FileItemViewModel>()
                .Where(i => !i.IsDirectory && !ArchiveSupport.IsTreeArchiveName(i.Name)).ToList();
            if (mi.Header is "Mark as read")   mi.Visibility = files.Count == 0 || files.Any(i => i.IsUnread)  ? Visibility.Visible : Visibility.Collapsed;
            if (mi.Header is "Mark as unread") mi.Visibility = files.Count == 0 || files.Any(i => !i.IsUnread) ? Visibility.Visible : Visibility.Collapsed;
        }

        // Eject and Look Up This Disc Again: only for the empty area (the folder shown) of an audio CD / a CD or DVD drive.
        string? discRoot = hasFolder && _menuMode == ListMenuMode.Empty && !string.IsNullOrEmpty(VM.CurrentPath) ? System.IO.Path.GetPathRoot(VM.CurrentPath) : null;
        foreach (var mi in menu.Items.OfType<MenuItem>())
        {
            if (mi.Header is "Eject")
                mi.Visibility = discRoot != null && DriveEject.CanEject(discRoot) ? Visibility.Visible : Visibility.Collapsed;
            if (mi.Header is "Look up this disc again")
                mi.Visibility = discRoot != null && CdDiscInfo.IsAudioCdFolder(discRoot) ? Visibility.Visible : Visibility.Collapsed;
        }

        // Mount / Eject Disc Image: one .iso file on the disk selected. The text says what a click does (mounted already: Eject).
        string? isoPath = FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: false, IsInArchive: false } isoItem
                          && DiscImage.IsIsoName(isoItem.Name) && System.IO.File.Exists(isoItem.FullPath) ? isoItem.FullPath : null;
        CtxMountItem.Visibility = isoPath != null ? Visibility.Visible : Visibility.Collapsed;
        if (isoPath != null) CtxMountItem.Header = DiscImageMount.IsMounted(isoPath) ? "Eject disc image" : "Mount disc image";

        // Search results: "Open File Location" shows the item in its own folder (a new tab). Not offered anywhere else.
        CtxOpenLocation.Visibility = VM.InSearch && _menuMode != ListMenuMode.Empty && FileListView.SelectedItems.Count == 1 ? Visibility.Visible : Visibility.Collapsed;

        // Mirror to Folder: only for a web folder (the folder row clicked, or the folder shown).
        ListMirrorItem.Visibility = ListMirrorSource() != null ? Visibility.Visible : Visibility.Collapsed;

        ApplyListMenuMode(menu);
        MenuChoices.Apply(menu, MenuChoices.List, AppSettingsStore.Current.HiddenListMenuItems, new HashSet<UIElement>());   // Settings > Menus
        TidySeparators(menu);
    }

    private void CtxEject_Click(object sender, RoutedEventArgs e)
    {
        if (System.IO.Path.GetPathRoot(VM.CurrentPath) is { Length: > 0 } root) EjectDisc(root);
    }

    private void CtxLookUpDisc_Click(object sender, RoutedEventArgs e)
    {
        if (System.IO.Path.GetPathRoot(VM.CurrentPath) is { Length: > 0 } root) LookUpDiscAgain(root);
    }

    /// <summary>
    /// A right-click on "Send to" offers "Edit Send To Menu": the SendTo folder (what <c>shell:sendto</c> is) opens in a new tab, where
    /// shortcuts can be added and removed. WPF does nothing with a right-click on a menu item, so this one makes the small menu itself,
    /// where the mouse is, after the big one has closed.
    /// </summary>
    private void SendToMenu_RightClick(object sender, MouseButtonEventArgs e) => EditSendToMenu(e, FileContextMenu);

    /// <summary>The same for the "Send to" of the tree's menu.</summary>
    private void TreeSendToMenu_RightClick(object sender, MouseButtonEventArgs e) => EditSendToMenu(e, TreeContextMenu);

    private void EditSendToMenu(MouseButtonEventArgs e, ContextMenu bigMenu)
    {
        e.Handled = true;
        bigMenu.IsOpen = false;

        var edit = new MenuItem { Header = "Edit Send to menu" };
        edit.Click += (_, _) =>
        {
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.SendTo);
            if (System.IO.Directory.Exists(folder)) VM.OpenNewTab(folder, activate: true);
            else MessageBox.Show(this, $"The Send To folder was not found:\n{folder}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
        };

        new ContextMenu { Items = { edit }, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint, IsOpen = true };
    }

    private void FillSendToMenu(MenuItem parent, List<SendToEntry> entries, RoutedEventHandler click)
    {
        parent.Items.Clear();
        foreach (var entry in entries)
        {
            var item = new MenuItem
            {
                Header = entry.Name.Replace("_", "__"),   // "_" would become an access key
                Icon   = entry.Icon == null ? null : new Image { Source = entry.Icon, Width = 16, Height = 16 },
                Tag    = entry.Path
            };

            if (entry.Children != null)
                FillSendToMenu(item, entry.Children, click);
            else
                item.Click += click;

            parent.Items.Add(item);
        }

        // An empty submenu would otherwise open as a blank box.
        if (parent.Items.Count == 0)
            parent.Items.Add(new MenuItem { Header = "(empty)", IsEnabled = false });
    }

    private void SendToItem_Click(object sender, RoutedEventArgs e)
    {
        var target = (string)((MenuItem)sender).Tag;
        var files  = FileListView.SelectedItems.Cast<FileItemViewModel>().Select(i => i.FullPath).ToList();

        try
        {
            SendToHelper.SendTo(target, files);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot send to '{System.IO.Path.GetFileNameWithoutExtension(target)}': {ex.Message}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        VM.RefreshCommand.Execute(null);
        ReselectInList(files);   // the files that were sent stay selected
    }

    /// <summary>Send to from the tree's menu: the folder under the mouse is what is sent.</summary>
    private void TreeSendToItem_Click(object sender, RoutedEventArgs e)
    {
        var target = (string)((MenuItem)sender).Tag;
        var folder = _treeMenuNode?.FullPath;
        if (folder == null) return;

        var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();

        try
        {
            SendToHelper.SendTo(target, new[] { folder });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot send to '{System.IO.Path.GetFileNameWithoutExtension(target)}': {ex.Message}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        VM.RefreshCommand.Execute(null);
        ReselectInList(selected);
    }

    /// <summary>Properties of the selected items, or of the current folder if nothing is selected.</summary>
    private void ShowProperties()
    {
        if (VM.InArchive) return;   // what is in an archive is not on the disk: Windows has no properties for it

        var paths = FileListView.SelectedItems.Cast<FileItemViewModel>().Select(i => i.FullPath).ToList();
        if (paths.Count == 0 && VM.HasFolder && !string.IsNullOrEmpty(VM.CurrentPath))
            paths.Add(VM.CurrentPath);
        if (paths.Count == 0) return;   // This PC: no folder, nothing to show

        try
        {
            PropertiesHelper.Show(paths, OnPropertiesChanged);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot show properties: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Something was changed from the Properties window (OK or Apply): a new track number, a new name, the Hidden attribute.
    /// The rows of the files that only changed in size, dates or tags are updated in place (and the list is sorted again);
    /// a file that is gone (renamed), a folder, or a changed Hidden attribute needs the folder to be read again.
    /// The selection stays.
    /// </summary>
    private void OnPropertiesChanged(IReadOnlyList<string> paths)
    {
        var current = VM.ActiveTab.FolderPath;
        var inPlace = new List<FileItemViewModel>();
        bool readAgain = false;

        foreach (var path in paths)
        {
            if (string.Equals(path.TrimEnd('\\', '/'), current.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                readAgain = true;   // the folder shown (its Properties were open)
                continue;
            }

            var item = VM.CurrentItems.FirstOrDefault(i => string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase));
            var parent = System.IO.Path.GetDirectoryName(path.TrimEnd('\\', '/'));
            if (item == null)
            {
                // Not listed: it may have become listed (no longer hidden) or have a new name, if it is in this folder.
                if (string.Equals(parent, current.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) readAgain = true;
                continue;
            }

            bool hiddenNow = false;
            try { hiddenNow = HiddenItems.IsHiddenFile(System.IO.File.GetAttributes(path), item.Name); } catch { readAgain = true; continue; }

            if (item.IsDirectory || hiddenNow != item.IsHidden || !System.IO.File.Exists(path)) readAgain = true;
            else inPlace.Add(item);
        }

        if (readAgain)
        {
            // Read the folder again, as F5 does, and select again what was selected.
            var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();
            VM.RefreshCommand.Execute(null);
            ReselectInList(selected);
            return;
        }

        if (inPlace.Count == 0) return;

        foreach (var item in inPlace) item.ReloadFileInfo();
        VM.ReloadTags(inPlace);                       // the tags come back by themselves, a sort by them is redone then
        ApplySort(_sortColumn, _sortAscending);       // a sort by size or date is redone now
        QueueInfoUpdate();
    }

    private void ReselectInList(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0) return;

        var items = FileListView.Items.OfType<FileItemViewModel>()
            .Where(i => paths.Contains(i.FullPath, StringComparer.OrdinalIgnoreCase)).ToList();
        if (items.Count == 0) return;

        FileListView.SelectedItems.Clear();
        foreach (var item in items) FileListView.SelectedItems.Add(item);
        FileListView.ScrollIntoView(items[0]);
    }

    private void CtxProperties_Click(object sender, RoutedEventArgs e)
    {
        // The empty area (and the info panel) is the folder shown, even when something is still selected.
        if (_menuMode == ListMenuMode.Empty && !VM.InArchive && VM.HasFolder && !string.IsNullOrEmpty(VM.CurrentPath))
        {
            try { PropertiesHelper.Show(new[] { VM.CurrentPath }, OnPropertiesChanged); }
            catch (Exception ex) { MessageBox.Show(this, $"Cannot show the properties:\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
            return;
        }
        ShowProperties();
    }

    private void CtxOpen_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is FileItemViewModel item)
            OpenItem(item);
    }

    private void CtxEdit_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is not FileItemViewModel { IsDirectory: false } file) return;

        // A file in an archive is unpacked first (an edit of the copy is lost, as for Open).
        var path = FolderTabViewModel.RealPathOf(file);
        if (path == null) return;

        try { EditVerb.Run(path); }
        catch (Exception ex)
        {
            var reason = ex is System.ComponentModel.Win32Exception w ? new System.ComponentModel.Win32Exception(w.NativeErrorCode).Message : ex.Message;
            MessageBox.Show(this, $"Cannot edit \"{file.Name}\": {reason}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CtxEditInPlayer_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is FileItemViewModel { IsDirectory: false, IsInArchive: false } file && System.IO.File.Exists(file.FullPath))
            MediaPlayerLauncher.Edit(file.FullPath);
    }

    private void CtxMarkRead_Click(object sender, RoutedEventArgs e) =>
        VM.MarkRead(FileListView.SelectedItems.OfType<FileItemViewModel>(), read: true);

    private void CtxMarkUnread_Click(object sender, RoutedEventArgs e) =>
        VM.MarkRead(FileListView.SelectedItems.OfType<FileItemViewModel>(), read: false);

    private void TreeCtxMarkRead_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.MarkFolderTree(_treeMenuNode.FullPath, read: true);
    }

    private void TreeCtxMarkUnread_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.MarkFolderTree(_treeMenuNode.FullPath, read: false);
    }

    /// <summary>Opens the file in a program of the user's choice (the Windows "Open with" dialog).</summary>
    private async void CtxOpenWith_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is not FileItemViewModel { IsDirectory: false } file) return;

        // A file in an archive is first unpacked to the temporary folder: the dialog needs a file on the disk.
        var path = FolderTabViewModel.RealPathOf(file);
        if (path == null) return;

        // The dialog is modal and would keep the menu on screen: close the menu first. The menu fades out (the first
        // version showed the dialog at once, and the half-faded menu stayed behind it), so wait until it is gone.
        if (sender is MenuItem { Parent: ContextMenu menu }) menu.IsOpen = false;
        await Task.Delay(300);

        try
        {
            OpenWithHelper.Show(path, new System.Windows.Interop.WindowInteropHelper(this).Handle);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot open: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CtxOpenInNewTab_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is FileItemViewModel { IsDirectory: true } folder)
            VM.OpenNewTab(folder.FullPath, activate: false);
    }

    private void CtxCut_Click(object sender, RoutedEventArgs e)     => VM.CutCommand.Execute(null);
    private void CtxCopy_Click(object sender, RoutedEventArgs e)    => VM.CopyCommand.Execute(null);
    private void CtxPaste_Click(object sender, RoutedEventArgs e)
    {
        // On a folder row the files go into that folder, as with the tree's menu.
        // A picture on the clipboard (no files): the same question as Ctrl+V, "save it as a new PNG file?"
        if (!FileClipboard.HasFiles() && !FolderTabViewModel.IsUnderBookmarks(ListMenuFolder())) { VM.PasteFromKeyboard(_menuMode == ListMenuMode.FolderRow ? ListMenuFolder() : null); return; }
        if (_menuMode == ListMenuMode.FolderRow) VM.PasteInto(ListMenuFolder());
        else VM.PasteCommand.Execute(null);
    }

    private void CtxDelete_Click(object sender, RoutedEventArgs e)  => VM.DeleteCommand.Execute(null);
    private void CtxNewFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_menuMode == ListMenuMode.FolderRow) VM.CreateFolderIn(ListMenuFolder());
        else VM.NewFolderCommand.Execute(null);
    }

    private void CtxRename_Click(object sender, RoutedEventArgs e)
    {
        RenameSelectionFromList();
    }

    private void CtxHide_Click(object sender, RoutedEventArgs e)
    {
        var items = FileListView.SelectedItems.OfType<FileItemViewModel>().Where(i => !i.IsInArchive).Select(i => i.FullPath).ToList();
        if (items.Count > 0) VM.SetHiddenAttribute(items, hide: CtxHideItem.Header as string != "Unhide");
    }

    /// <summary>Mount Disc Image / Eject Disc Image (the header says which). A mounted image opens in a new tab as a drive.</summary>
    private async void CtxMount_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItem is not FileItemViewModel { IsDirectory: false, IsInArchive: false } item || !DiscImage.IsIsoName(item.Name)) return;
        string iso = item.FullPath;
        bool eject = CtxMountItem.Header as string == "Eject disc image";

        Mouse.OverrideCursor = Cursors.Wait;
        string? root = null, error = null;
        try
        {
            if (eject) error = await Task.Run(() => DiscImageMount.Eject(iso));
            else root = await Task.Run(() => { var r = DiscImageMount.Mount(iso, out var err); error = err; return r; });
        }
        finally { Mouse.OverrideCursor = null; }

        VM.SyncDrivesNow();   // the drive appears in (or leaves) This PC and the tree at once
        if (error != null)
            MessageBox.Show(this, (eject ? "The disc image could not be ejected.\n\n" : "The disc image could not be mounted.\n\n") + error,
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        else if (!eject && root != null)
            VM.OpenNewTab(root, activate: true);
    }

    private void CtxCopyPath_Click(object sender, RoutedEventArgs e) => VM.CopyPathCommand.Execute(null);

    // ── Context menu of the tree ──────────────────────────────────────────────

    /// <summary>The folder the tree's menu was opened on (not necessarily the selected one).</summary>
    private TreeItemViewModel? _treeMenuNode;

    /// <summary>The nearest tree node (TreeViewItem) at or above an element.</summary>
    private static TreeViewItem? TreeViewItemAbove(DependencyObject? element)
    {
        while (element != null && element is not TreeViewItem)
            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        return element as TreeViewItem;
    }

    /// <summary>
    /// Settings > Folder tree: a right-click on a folder selects it first (the list opens it), as a right-click on a file selects the file.
    /// Quick Access and This PC have no menu and are left alone. With the setting off nothing happens here: the selection stays, and
    /// <see cref="NavigationTree_ContextMenuOpening"/> outlines the folder the menu is for.
    /// </summary>
    private void NavigationTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!AppSettingsStore.Current.RightClickSelectsTreeNode) return;

        var item = TreeViewItemAbove(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not TreeItemViewModel { FullPath.Length: > 0 }) return;

        if (!item.IsSelected) item.IsSelected = true;
        item.Focus();
    }

    private TreeItemViewModel? _outlinedTreeNode;

    /// <summary>Outlines the folder a menu is open on (only when a right-click does not select it); the outline goes when the menu closes.</summary>
    private void OutlineTreeNode(TreeItemViewModel? node)
    {
        ClearTreeOutline();
        if (node == null || AppSettingsStore.Current.RightClickSelectsTreeNode) return;
        node.IsContextTarget = true;
        _outlinedTreeNode = node;
    }

    private void ClearTreeOutline()
    {
        if (_outlinedTreeNode != null) _outlinedTreeNode.IsContextTarget = false;
        _outlinedTreeNode = null;
    }

    private void TreeContextMenu_Closed(object sender, RoutedEventArgs e) => ClearTreeOutline();

    private void NavigationTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        _treeMenuNode = null;
        ClearTreeOutline();

        // The node under the mouse (or with the keyboard focus, for the menu key): the nearest TreeViewItem above the source.
        var element = e.OriginalSource as DependencyObject;
        while (element != null && element is not TreeViewItem)
            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);

        // The Bookmarks part of the tree has a menu of its own (a bookmark is a shortcut: Delete and Cut must not touch the folder it points to).
        if ((element as TreeViewItem)?.DataContext is TreeItemViewModel { IsBookmarksRoot: true } or TreeItemViewModel { Bookmark: not null })
        {
            e.Handled = true;
            ShowBookmarkMenu((TreeItemViewModel)((TreeViewItem)element!).DataContext);
            return;
        }

        // Quick Access and This PC are not folders: no menu.
        if ((element as TreeViewItem)?.DataContext is TreeItemViewModel { FullPath.Length: > 0 } node)
        {
            _treeMenuNode = node;

            // Shift + right-click: the Windows menu of the folder at once, as in Explorer.
            if (e.CursorLeft >= 0 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                ShowWindowsMenuForFolder(node.FullPath);
            }
            else
            {
                OutlineTreeNode(node);   // closed again by TreeContextMenu_Closed
            }
        }
        else
        {
            e.Handled = true;
        }
    }

    /// <summary>A click on the picture of the folder opens it in the picture viewer.</summary>
    private void FolderPicture_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 1) return;   // a quick second click must not open a second viewer

        var file = VM.GetFolderPictureFile();
        if (file == null) return;

        new PictureViewerWindow(new[] { file }, file) { Owner = this }.ShowDialog();
        e.Handled = true;
    }

    // ── Bookmarks (shortcuts in the Bookmarks folder, under the "Bookmarks" node of the tree) ──

    /// <summary>Bookmarks these folders and files (Ctrl+D: the folder shown). Says what happened in the title bar.</summary>
    private void AddBookmarks(IEnumerable<string> paths, string? inFolder = null)
    {
        var list = paths.Where(p => !string.IsNullOrEmpty(p)).ToList();
        if (list.Count == 0)
        {
            FlashTitle($"{BaseTitle} - Open a folder first, then bookmark it");
            return;
        }

        // A web folder or a file on a web server is bookmarked as an Internet shortcut (.url), through the same flow as a pasted web address
        // (the page's title and icon, a name box). The others become .lnk shortcuts as before.
        var webPaths = list.Where(WebFolder.IsWebPath).ToList();
        if (webPaths.Count > 0)
        {
            list = list.Where(p => !WebFolder.IsWebPath(p)).ToList();
            foreach (var web in webPaths)
            {
                bool isFolder = WebFolder.GetEntry(web)?.IsDirectory ?? true;
                BookmarkWebAddress(WebFolder.RequestUri(web, isFolder).AbsoluteUri, inFolder ?? BookmarkStore.Folder, webFolder: isFolder);
            }
            if (list.Count == 0) return;
        }

        int added = 0;
        string? lastAdded = null, lastAlready = null, lastPath = null, lastAlreadyPath = null;
        var problems = new List<string>();
        foreach (var path in list)
        {
            var entry = BookmarkStore.Add(path, out var already, out var error, inFolder);
            if (entry == null) problems.Add(error);
            else if (already)  { lastAlready = entry.Name; lastAlreadyPath = entry.Path; }
            else               { added++; lastAdded = entry.Name; lastPath = entry.Path; }
        }

        if (added > 0) VM.ReloadBookmarks();
        if (added > 0 && inFolder != null)
        {
            VM.RefreshFolder(inFolder);   // pasted into a group: the list shows the new shortcuts, the last one selected
            if (lastPath != null) OnSelectPathRequested(lastPath);
        }

        if (problems.Count > 0)
            MessageBox.Show(this, $"The bookmark could not be made:\n{problems[0]}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        else if (added == 1)
            ShowBookmarkNote($"Bookmark added: {Shorten(lastAdded!)}", lastPath, withLink: inFolder == null);
        else if (added > 1)
            ShowBookmarkNote($"{added} bookmarks added", lastPath, withLink: inFolder == null);
        else if (lastAlready != null && inFolder != null)   // pasted: a message box, a paste that seems to do nothing looks like a fault
            MessageBox.Show(this, $"\"{lastAlready}\" is bookmarked in this folder already.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
        else if (lastAlready != null)
            ShowBookmarkNote($"\"{Shorten(lastAlready)}\" is bookmarked already", lastAlreadyPath, withLink: true);
    }

    // ── The note in the info line: what Ctrl+D did, and a link to the Bookmarks ──

    private string? _bookmarkNotePath;

    private static string Shorten(string name) => name.Length > 60 ? name[..60].TrimEnd() + "..." : name;

    /// <summary>
    /// Shows <paramref name="text"/> in the info line (right of "File 2/3"), with the link "Go to Bookmarks now?" when
    /// <paramref name="withLink"/>. It stays until another folder or file is clicked (<see cref="HideBookmarkNote"/>).
    /// </summary>
    private void ShowBookmarkNote(string text, string? bookmarkPath, bool withLink)
    {
        _bookmarkNotePath = bookmarkPath;
        BookmarkNoteText.Text = text;
        BookmarkNoteLink.Inlines.Clear();
        BookmarkNoteLink.Inlines.Add(new System.Windows.Documents.Run("Go to Bookmarks now?"));
        BookmarkNoteLink.TextDecorations = TextDecorations.Underline;
        // The link is hidden by emptying the run before it and the link's own text: a Hyperlink cannot be collapsed on its own.
        if (!withLink) BookmarkNoteLink.Inlines.Clear();
        BookmarkNote.Visibility = Visibility.Visible;
    }

    private void HideBookmarkNote()
    {
        if (BookmarkNote.Visibility != Visibility.Visible) return;
        BookmarkNote.Visibility = Visibility.Collapsed;
        _bookmarkNotePath = null;
    }

    /// <summary>The link: the Bookmarks node of the tree is selected (as Ctrl+Shift+O does) and the bookmark is selected in the list.</summary>
    private void BookmarkNoteLink_Click(object sender, RoutedEventArgs e)
    {
        var path = _bookmarkNotePath;
        GoToBookmarksNode();
        if (path == null) return;

        // The Bookmarks folder is opened by the selection of its node (in the background): select the bookmark as soon as it is listed.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        int tries = 0;
        timer.Tick += (_, _) =>
        {
            bool inBookmarks = string.Equals(VM.CurrentPath.TrimEnd('\\'), BookmarkStore.Folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            var item = inBookmarks ? VM.CurrentItems.FirstOrDefault(i => string.Equals(i.FullPath, path, StringComparison.OrdinalIgnoreCase)) : null;
            if (item != null)
            {
                FileListView.SelectedItem = item;
                FileListView.ScrollIntoView(item);
                timer.Stop();
            }
            else if (++tries >= 40) timer.Stop();   // 4 seconds: give up quietly
        };
        timer.Start();
    }

    private void TreeCtxBookmark_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) AddBookmarks(new[] { _treeMenuNode.FullPath });
    }

    private void CtxBookmark_Click(object sender, RoutedEventArgs e)
    {
        if (_menuMode == ListMenuMode.Empty)
        {
            if (VM.HasFolder && !string.IsNullOrEmpty(VM.CurrentPath)) AddBookmarks(new[] { VM.CurrentPath });
            return;
        }
        BookmarkSelectionOrFolder(menu: true);
    }

    /// <summary>Ctrl+D and the list's menu: the selected files and folders of the list, or the folder shown when nothing is selected (or the list does not have the focus).</summary>
    /// <summary>
    /// Ctrl+Shift+O: the "Bookmarks" node of the tree gets the focus and is selected (so the list shows the bookmarks, as for a click).
    /// The tree is shown first if it was hidden (F8). A tab whose tree has a root of its own has no Bookmarks node: the title bar says so.
    /// </summary>
    private void GoToBookmarksNode()
    {
        var node = VM.ActiveTab.BookmarksNode;
        if (node == null)
        {
            FlashTitle($"{BaseTitle} - This tree has no Bookmarks node (Reset Tree Root brings it back)");
            return;
        }

        if (!VM.ShowTree) VM.ShowTree = true;

        // The node is the first of the tree: its container exists once the tree has been laid out (at once, or after F8 showed it).
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (NavigationTree.ItemContainerGenerator.ContainerFromItem(node) is not TreeViewItem container) return;
            if (!container.IsSelected) container.IsSelected = true;
            container.Focus();
            container.BringIntoView();
        });
    }

    private void BookmarkSelectionOrFolder(bool menu = false)
    {
        var selected = menu || FileListView.IsKeyboardFocusWithin
            ? FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList()
            : new List<string>();
        if (selected.Count == 0 && !VM.HasFolder) return;   // This PC: no folder shown
        AddBookmarks(selected.Count > 0 ? selected : new[] { VM.CurrentPath });
    }

    /// <summary>
    /// The right-click menu of a node in the Bookmarks part of the tree, made here in code (as the tab's menu: handlers in XAML styles
    /// broke the window's loading once). Rename and Remove change the shortcut, never the folder it points to.
    /// </summary>
    /// <summary>
    /// Removes a bookmark (or a group) with no question: its shortcut goes to the Recycle Bin, so it can be brought back, and the folder it
    /// points to is never touched. Used by the menu and by the Delete key on a bookmark of the tree.
    /// </summary>
    private void RemoveBookmark(BookmarkEntry entry)
    {
        if (BookmarkStore.Remove(entry, out var error))
        {
            VM.ReloadBookmarks();
            FlashTitle($"{BaseTitle} - Bookmark removed: {entry.Name}");
        }
        else MessageBox.Show(this, error, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ShowBookmarkMenu(TreeItemViewModel node)
    {
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        OutlineTreeNode(node);
        menu.Closed += (_, _) => ClearTreeOutline();
        var entry = node.Bookmark;

        if (entry != null)
        {
            if (!entry.IsGroup && entry.Target != null && entry.Available && !entry.IsFile)
            {
                var newTab = new MenuItem { Header = "Open in new tab" };
                newTab.Click += (_, _) => VM.OpenNewTab(entry.Target, activate: false);
                menu.Items.Add(newTab);
            }

            var rename = new MenuItem { Header = entry.IsGroup ? "Rename group..." : "Rename bookmark...",
                                        ToolTip = "Change the name of the bookmark. The folder it points to keeps its name." };
            rename.Click += (_, _) =>
            {
                var dlg = new InputDialog("Rename bookmark", "Name of the bookmark:", entry.Name,
                    hint: "This only changes the name of the bookmark (its shortcut), not the name of the folder or file it points to.")
                    { Owner = this, Width = 520 };
                if (dlg.ShowDialog() != true) return;

                if (BookmarkStore.Rename(entry, dlg.InputText, out var error)) VM.ReloadBookmarks();
                else MessageBox.Show(this, error, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            };
            menu.Items.Add(rename);

            var remove = new MenuItem { Header = entry.IsGroup ? "Remove group" : "Remove bookmark",
                                        ToolTip = "Remove the bookmark. Its shortcut goes to the Recycle Bin; the folder it points to is not touched." };
            remove.Click += (_, _) => RemoveBookmark(entry);
            menu.Items.Add(remove);
            menu.Items.Add(new Separator());
        }
        else
        {
            var addCurrent = new MenuItem { Header = "Add this folder to Bookmarks", InputGestureText = "Ctrl+D" };
            addCurrent.Click += (_, _) => AddBookmarks(new[] { VM.CurrentPath });
            menu.Items.Add(addCurrent);
            menu.Items.Add(new Separator());
        }

        var show = new MenuItem { Header = "Show Bookmarks folder", ToolTip = "Open the folder where the shortcuts are kept, in a new tab" };
        show.Click += (_, _) =>
        {
            try { System.IO.Directory.CreateDirectory(BookmarkStore.Folder); } catch { /* shown as not found */ }
            VM.OpenNewTab(BookmarkStore.Folder, activate: true);
        };
        menu.Items.Add(show);

        menu.IsOpen = true;
    }

    // ── Open in Windows Explorer ──────────────────────────────────────────────

    /// <summary>
    /// Shows <paramref name="path"/> in Windows' own File Explorer: a folder is opened, a file is shown selected in its folder
    /// (<c>explorer /select,</c>). Nothing happens for a path that is not on the disk (inside a compressed file).
    /// </summary>
    private void OpenInWindowsExplorer(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;

        bool isFile   = System.IO.File.Exists(path);
        bool isFolder = !isFile && System.IO.Directory.Exists(path);
        if (!isFile && !isFolder) return;

        // The arguments are one text: a path with spaces is quoted, a drive's root ("D:\") never is (its closing backslash would
        // escape the quote).
        string arg = path.Contains(' ') ? $"\"{path}\"" : path;
        try
        {
            // Maximized (the user's wish; a setting for it may come later).
            Process.Start(new ProcessStartInfo("explorer.exe", isFile ? $"/select,{arg}" : arg)
            {
                UseShellExecute = true,
                WindowStyle     = ProcessWindowStyle.Maximized,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Windows Explorer could not be opened:\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void TreeCtxExplorer_Click(object sender, RoutedEventArgs e) => OpenInWindowsExplorer(_treeMenuNode?.FullPath);

    /// <summary>From the list's menu: the selected item (one), else the folder shown.</summary>
    private string? ListExplorerTarget()
    {
        if (VM.InArchive) return null;
        if (_menuMode != ListMenuMode.Empty && FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel item) return item.FullPath;
        return VM.HasFolder ? VM.CurrentPath : null;
    }

    private void CtxExplorer_Click(object sender, RoutedEventArgs e) => OpenInWindowsExplorer(ListExplorerTarget());

    // ── File Info Viewer (sibling app) ───────────────────────────────────────

    /// <summary>
    /// Shows <paramref name="item"/> (only when the sibling app is found and <paramref name="show"/> says the click was on one file,
    /// never a folder) with the program's own icon.
    /// </summary>
    private static void ShowFileInfoItem(MenuItem item, bool show)
    {
        var exe = show ? FileInfoViewerLauncher.FindExe() : null;
        item.Visibility = show ? Visibility.Visible : Visibility.Collapsed;   // shown also when the program is missing: the click says where to get it
        if (exe != null && item.Icon == null && FileInfoViewerLauncher.GetIcon(exe) is { } icon)
            item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
    }

    private void CtxFileInfo_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItems.Count != 1 || FileListView.SelectedItem is not FileItemViewModel { IsDirectory: false } item) return;
        var path = FolderTabViewModel.RealPathOf(item);   // a file inside an archive is unpacked to the temp folder first
        if (path != null) FileInfoViewerLauncher.Open(path);
    }

    // ── Convert Audio Files (sibling app) ────────────────────────────────────

    /// <summary>
    /// Shows the sibling-app items that fit the selection (and the separator above the group). Shown also when the program is
    /// missing: the click says where to get it.
    /// </summary>
    private void ShowSiblingItems(IReadOnlyCollection<string> names)
    {
        var entries = new (SiblingApp App, MenuItem Item)[]
        {
            (SiblingApp.ConvertAudio, ListConvertAudioItem),
            (SiblingApp.AudioToVideo, ListAudioToVideoItem),
            (SiblingApp.MergeMedia, ListMergeMediaItem),
            (SiblingApp.SplitMedia, ListSplitMediaItem),
        };
        bool any = false;
        foreach (var (app, item) in entries)
        {
            bool show = names.Count > 0 && app.Accepts(names);
            item.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            any |= show;
            var exe = show ? app.FindExe() : null;
            if (exe != null && item.Icon == null && app.GetIcon(exe) is { } icon)
                item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
        }
        ListSiblingsSeparator.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenSibling(SiblingApp app)
    {
        var paths = FileListView.SelectedItems.OfType<FileItemViewModel>()
            .Where(i => !i.IsDirectory).Select(FolderTabViewModel.RealPathOf)   // a file inside an archive is unpacked to the temp folder first
            .Where(p => p != null).Cast<string>().ToList();
        if (paths.Count > 0) app.Open(paths);
    }

    private void CtxConvertAudio_Click(object sender, RoutedEventArgs e) => OpenSibling(SiblingApp.ConvertAudio);
    private void CtxAudioToVideo_Click(object sender, RoutedEventArgs e) => OpenSibling(SiblingApp.AudioToVideo);
    private void CtxMergeMedia_Click(object sender, RoutedEventArgs e) => OpenSibling(SiblingApp.MergeMedia);
    private void CtxSplitMedia_Click(object sender, RoutedEventArgs e) => OpenSibling(SiblingApp.SplitMedia);

    private void TreeCtxFileInfo_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode is { } node && System.IO.File.Exists(node.FullPath)) FileInfoViewerLauncher.Open(node.FullPath);
    }

    // ── Send to VirusTotal ───────────────────────────────────────────────────
    /// <summary>The caption of every message box and window of Send to VirusTotal.</summary>
    private const string VirusTotalCaption = "Send to VirusTotal";

    /// <summary>Shows the item and the separator above it (a group of its own) for one file, with VirusTotal's icon.</summary>
    private static void ShowVirusTotalItem(Separator separator, MenuItem item, bool show)
    {
        var v = show ? Visibility.Visible : Visibility.Collapsed;
        separator.Visibility = v;
        item.Visibility = v;
        if (show && item.Icon == null && VirusTotal.Icon is { } icon)
            item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
    }

    private async void CtxVirusTotal_Click(object sender, RoutedEventArgs e)
    {
        if (FileListView.SelectedItems.Count != 1 || FileListView.SelectedItem is not FileItemViewModel { IsDirectory: false } item) return;
        var path = FolderTabViewModel.RealPathOf(item);   // a file inside an archive is unpacked to the temp folder first
        if (path != null) await SendToVirusTotalAsync(path);
    }

    private async void TreeCtxVirusTotal_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode is { } node && System.IO.File.Exists(node.FullPath)) await SendToVirusTotalAsync(node.FullPath);
    }

    /// <summary>
    /// Works out the SHA-256 of the file in the background (a wait cursor; for a big file a window with Cancel) and opens
    /// VirusTotal's page for it. Nothing is uploaded.
    /// </summary>
    private async Task SendToVirusTotalAsync(string path, Window? owner = null)
    {
        owner ??= this;   // the window the messages belong to (the question before a program starts passes its own)
        try
        {
            long size = new System.IO.FileInfo(path).Length;
            string? hash;
            if (size > 50L * 1024 * 1024)
            {
                hash = WaitWindow.Run(owner, VirusTotalCaption, "Working out the SHA-256 of the file...", System.IO.Path.GetFileName(path),
                                      ct => VirusTotal.Sha256Async(path, ct), VirusTotal.Icon);
                if (hash == null) return;   // canceled
            }
            else
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try { hash = await Task.Run(() => VirusTotal.Sha256Async(path, CancellationToken.None)); }
                finally { Mouse.OverrideCursor = null; }
            }
            var key = VirusTotal.GetApiKey();
            if (key == null) OpenVirusTotalPage(hash);   // no key: only the page of the hash
            else await CheckOnVirusTotalAsync(path, hash, key, owner);
        }
        catch (VirusTotalException ex)
        {
            MessageBox.Show(owner, ex.Message, VirusTotalCaption, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.None, VirusTotal.Icon);
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, $"The file could not be sent to VirusTotal.\n\n{ex.Message}", VirusTotalCaption, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.None, VirusTotal.Icon);
        }
    }

    private static void OpenVirusTotalPage(string hash)
    {
        try { Process.Start(new ProcessStartInfo { FileName = VirusTotal.PageFor(hash), UseShellExecute = true }); }
        catch { }
    }

    private sealed record VirusTotalOutcome(VirusTotalReport? Report, string? Error);

    /// <summary>
    /// With an API key: asks VirusTotal about the hash. Known: the result is shown. Unknown: only after the user says yes the file is
    /// uploaded (a window with Cancel while it is sent and scanned) and then the result is shown.
    /// </summary>
    private async Task CheckOnVirusTotalAsync(string path, string hash, string key, Window owner)
    {
        string name = System.IO.Path.GetFileName(path);

        VirusTotalReport? report;
        Mouse.OverrideCursor = Cursors.Wait;
        try { report = await VirusTotal.LookupAsync(hash, key, CancellationToken.None); }
        finally { Mouse.OverrideCursor = null; }

        if (report == null)
        {
            long size = new System.IO.FileInfo(path).Length;
            if (size > VirusTotal.UploadLimit)
            {
                MessageBox.Show(owner, $"VirusTotal does not know \"{name}\" yet, and the file is too big to upload (VirusTotal takes 650 MB at the most). " +
                                      "Its page for the file will open in your browser.", VirusTotalCaption, MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.None, VirusTotal.Icon);
                OpenVirusTotalPage(hash);
                return;
            }

            var answer = MessageBox.Show(owner,
                $"VirusTotal does not know \"{name}\" yet ({DriveRow.FormatSize(size)}).\n\n" +
                "Do you want to upload it, so that it is scanned?\n\n" +
                "Anything you upload becomes visible to VirusTotal's partners and customers. Do not upload private files.",
                VirusTotalCaption, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes, VirusTotal.Icon);
            if (answer != MessageBoxResult.Yes) return;

            var outcome = WaitWindow.Run(owner, VirusTotalCaption, "Uploading the file to VirusTotal and waiting for the scan...", name, async ct =>
            {
                try
                {
                    var id = await VirusTotal.UploadAsync(path, key, ct);
                    return new VirusTotalOutcome(await VirusTotal.WaitForAnalysisAsync(id, key, ct), null);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { return new VirusTotalOutcome(null, ex.Message); }
            }, VirusTotal.Icon);
            if (outcome == null) return;   // canceled
            if (outcome.Error != null)
            {
                MessageBox.Show(owner, outcome.Error, VirusTotalCaption, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.None, VirusTotal.Icon);
                return;
            }
            report = outcome.Report!;
        }

        ShowVirusTotalReport(name, hash, report, owner);
    }

    private void ShowVirusTotalReport(string name, string hash, VirusTotalReport r, Window owner)
    {
        bool flagged = r.Malicious > 0 || r.Suspicious > 0;
        string verdict = flagged
            ? $"{r.Malicious} of {r.Total} scanners flagged this file as malicious, and {r.Suspicious} as suspicious."
            : $"None of the {r.Total} scanners flagged this file. That is no guarantee that it is safe.";
        string when = r.Scanned is { } t ? $"\n\nScanned: {t:yyyy-MM-dd HH:mm}" : "";

        var open = MessageBox.Show(owner, $"{name}\n\n{verdict}{when}\n\nDo you want to open the full report on VirusTotal?",
                                   VirusTotalCaption, MessageBoxButton.YesNo, flagged ? MessageBoxImage.Warning : MessageBoxImage.Information, MessageBoxResult.Yes, VirusTotal.Icon);
        if (open == MessageBoxResult.Yes) OpenVirusTotalPage(hash);
    }

    // ── Open in Terminal / PowerShell / Command Prompt ───────────────────────

    /// <summary>
    /// Shows the terminal items of a menu that are switched on in Settings and installed, with the program's icon; all hidden (and
    /// the separator above them) when <paramref name="folder"/> is null (not a folder on the disk).
    /// </summary>
    private static void ShowTerminalItems(Separator separator, (MenuItem Item, TerminalKind Kind, bool On)[] items, string? folder)
    {
        bool any = false;
        foreach (var (item, kind, on) in items)
        {
            bool show = folder != null && on && TerminalLauncher.IsInstalled(kind);
            item.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) continue;

            any = true;
            if (item.Icon == null && TerminalLauncher.GetIcon(kind) is { } icon)
                item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
        }
        separator.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
    }

    private static (MenuItem, TerminalKind, bool)[] TerminalItems(MenuItem terminal, MenuItem powerShell, MenuItem command)
    {
        var s = AppSettingsStore.Current;
        return new[]
        {
            (terminal,   TerminalKind.WindowsTerminal, s.ShowOpenInTerminal),
            (powerShell, TerminalKind.PowerShell,      s.ShowOpenInPowerShell),
            (command,    TerminalKind.CommandPrompt,   s.ShowOpenInCommandPrompt),
        };
    }

    /// <summary>
    /// Opens the terminal the menu item stands for. As the administrator (Windows asks first) when the item was right-clicked, or
    /// clicked with Shift held: no extra question and no extra items in the menu.
    /// </summary>
    private void OpenTerminal(object sender, string? folder, bool admin = false)
    {
        if (folder == null || sender is not MenuItem { Tag: string tag } || !Enum.TryParse<TerminalKind>(tag, out var kind)) return;

        try { TerminalLauncher.Open(kind, folder, admin); }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == TerminalLauncher.UserDeclined)
        {
            // The user said no to Windows' question: nothing to say.
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot open it in \"{folder}\":\n{ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void TreeCtxTerminal_Click(object sender, RoutedEventArgs e) =>
        OpenTerminal(sender, _treeMenuNode?.FullPath, admin: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));

    /// <summary>A right-click on a menu item (WPF does nothing with it by itself): the administrator's version, and the menu closes.</summary>
    private void TreeCtxTerminal_RightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var folder = _treeMenuNode?.FullPath;
        if (sender is MenuItem { Parent: ContextMenu menu }) menu.IsOpen = false;
        OpenTerminal(sender, folder, admin: true);
    }

    /// <summary>The folder a terminal opens in from the list's menu: the selected folder, else the folder shown (on the disk only).</summary>
    private string? ListTerminalFolder()
    {
        if (VM.InArchive) return null;
        var path = _menuMode != ListMenuMode.Empty && FileListView.SelectedItems.Count == 1 && FileListView.SelectedItem is FileItemViewModel { IsDirectory: true } dir
            ? dir.FullPath
            : (VM.HasFolder ? VM.CurrentPath : null);
        return !string.IsNullOrEmpty(path) && System.IO.Directory.Exists(path) ? path : null;
    }

    private void CtxTerminal_Click(object sender, RoutedEventArgs e) =>
        OpenTerminal(sender, ListTerminalFolder(), admin: Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));

    private void CtxTerminal_RightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var folder = ListTerminalFolder();   // before the menu closes: the folder depends on what is selected
        if (sender is MenuItem { Parent: ContextMenu menu }) menu.IsOpen = false;
        OpenTerminal(sender, folder, admin: true);
    }

    private readonly HashSet<UIElement> _treeHiddenByChoice = new();   // items Settings > Menus hid last time (the tree menu does not reset every item)

    private void TreeContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        MenuChoices.Restore(_treeHiddenByChoice);
        if (_treeMenuNode == null) return;

        string path       = _treeMenuNode.FullPath;
        bool realFolder   = System.IO.Directory.Exists(path);
        ShowTerminalItems(TreeTerminalSeparator, TerminalItems(TreeTerminalItem, TreePowerShellItem, TreeCommandItem), realFolder ? path : null);
        bool canChange    = CanChangeFolder(path);   // a drive cannot be cut, deleted or renamed
        bool fileNode     = (_treeMenuNode.IsArchive || _treeMenuNode.IsPlaylist) && System.IO.File.Exists(path);   // a packed file or playlist of the tree is a file: its menu works as a file's
        // Only for a file node of the tree (a packed file or a playlist) that lies on the disk, never a folder.
        ShowFileInfoItem(TreeFileInfoItem, (_treeMenuNode.IsArchive || _treeMenuNode.IsPlaylist) && System.IO.File.Exists(path));
        ShowVirusTotalItem(TreeVirusTotalSeparator, TreeVirusTotalItem, (_treeMenuNode.IsArchive || _treeMenuNode.IsPlaylist) && System.IO.File.Exists(path));

        // Read the SendTo folder each time, so new shortcuts show up at once (as in the list's menu). Not for a drive.
        FillSendToMenu(TreeSendToMenu, canChange || fileNode ? SendToHelper.GetEntries() : new(), TreeSendToItem_Click);

        var menu = (ContextMenu)sender;
        bool readOnly = realFolder && ReadOnlyVolume.Is(path);
        foreach (var mi in menu.Items.OfType<MenuItem>())
        {
            mi.IsEnabled = mi.Header switch
            {
                "Set as tree root"  => !(VM.HasTreeRoot && SharedState.Key(path).Equals(SharedState.Key(VM.TreeRootPath!), StringComparison.OrdinalIgnoreCase)),
                "Reset tree root"    => VM.HasTreeRoot,
                "Send to"    => canChange || fileNode,
                "Open in Windows Explorer" => realFolder || System.IO.File.Exists(path),   // a packed file is shown selected in its folder
                "Search for folders" => realFolder,
                "Add to Bookmarks" => realFolder || fileNode || WebFolder.IsWebPath(path),   // not inside a compressed file; a web folder becomes an Internet shortcut
                "Set tags..." => canChange,   // a folder on the disk, not a drive
                "Cut"        => canChange || fileNode,
                "Create shortcut..." => realFolder || fileNode,   // a drive too
                "Create playlist..." => realFolder,
                "Paste"      => realFolder && (FileClipboard.HasFiles() || ClipboardFile.Detect() == ClipboardFile.Kind.Image),
                "Delete"     => CanRenameOrDelete(path),
                "Rename..."  => CanRenameOrDelete(path),
                "New folder" => realFolder,
                "New text document..." => realFolder && !FolderTabViewModel.IsUnderBookmarks(path),
                "New file from clipboard" => realFolder && !FolderTabViewModel.IsUnderBookmarks(path) && ClipboardFile.Detect() != ClipboardFile.Kind.None,
                "Properties" => realFolder || System.IO.File.Exists(path),   // what is in an archive is not on the disk
                "More options" => realFolder || fileNode,
                _            => true
            };

            // The state is known for the current folder only: there the useless one is hidden.
            bool isCurrent = string.Equals(SharedState.Key(path), SharedState.Key(VM.CurrentPath), StringComparison.OrdinalIgnoreCase);
            if (mi.Header is "Mark as read")   mi.Visibility = isCurrent && VM.FolderStatusText == "Status: read"   ? Visibility.Collapsed : Visibility.Visible;
            if (mi.Header is "Mark as unread") mi.Visibility = isCurrent && VM.FolderStatusText == "Status: unread" ? Visibility.Collapsed : Visibility.Visible;

            // A read-only disc (an audio CD ...): what writes is hidden, not only disabled.
            if (mi.Header is string h && WriteItems.Contains(h))
                mi.Visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;
        }

        // Mirror to Folder: only for a folder of a web server.
        TreeMirrorItem.Visibility = WebFolder.IsWebPath(path) ? Visibility.Visible : Visibility.Collapsed;

        // Look Up Covers Online for This Folder: checked while the lookup is on for this folder (after the loop, which enables every item it does not know).
        PrepareCoversItem(TreeCoversOnlineItem, realFolder ? path : null);

        // Only a drive has it (after the loop, which enables every item it does not know).
        var driveRoot = DriveRootOf(path);
        TreeDriveDataItem.Visibility = driveRoot != null && realFolder ? Visibility.Visible : Visibility.Collapsed;
        if (driveRoot != null && realFolder) PrepareDriveDataItem(TreeDriveDataItem, driveRoot);
        TreeCleanUpItem.Visibility = driveRoot != null && realFolder ? Visibility.Visible : Visibility.Collapsed;
        TreeCleanUpSeparator.Visibility = TreeCleanUpItem.Visibility;
        if (driveRoot != null && realFolder) PrepareCleanUpItem(TreeCleanUpItem, driveRoot);
        TreeLookUpDiscItem.Visibility = driveRoot != null && CdDiscInfo.IsAudioCdFolder(driveRoot) ? Visibility.Visible : Visibility.Collapsed;   // an audio CD

        TreeEjectItem.Visibility = driveRoot != null && DriveEject.CanEject(driveRoot) ? Visibility.Visible : Visibility.Collapsed;   // a CD / DVD drive
        TreeEjectSeparator.Visibility = TreeEjectItem.Visibility;

        MenuChoices.Apply(menu, MenuChoices.Tree, AppSettingsStore.Current.HiddenTreeMenuItems, _treeHiddenByChoice);   // Settings > Menus
        TidySeparators(menu);   // hidden items leave no empty groups behind
    }

    private void TreeCtxEject_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null && DriveRootOf(_treeMenuNode.FullPath) is { } root) EjectDisc(root);
    }

    /// <summary>"Eject" of a CD / DVD drive. Done in the background; a refusal (the disc is in use) is told in a message.</summary>
    private async void EjectDisc(string root)
    {
        FlashTitle($"{BaseTitle} - Ejecting {root.Substring(0, 2)}...");
        // This program's own tabs on the disc hold it open (the folder watchers): they go to This PC first.
        foreach (var tab in VM.Tabs.ToList())
            if (!string.IsNullOrEmpty(tab.CurrentPath) && tab.CurrentPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) tab.ShowThisPc();
        await Task.Delay(300);

        string? problem = await Task.Run(() => DriveEject.Eject(root));
        if (problem == DriveEject.InUse)
        {
            var answer = MessageBox.Show(this, $"Another program is using the disc in drive {root.Substring(0, 2)}. Do you want to eject it anyway?",
                AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes) return;
            problem = await Task.Run(() => DriveEject.Eject(root, force: true));
        }
        if (problem != null)
        {
            LogFiles.AppendError("Eject failed: " + problem);
            MessageBox.Show(this, problem, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        VM.SyncDrivesNow();
    }

    private void TreeCtxLookUpDisc_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null && DriveRootOf(_treeMenuNode.FullPath) is { } root) LookUpDiscAgain(root);
    }

    private void FolderPictureLookUp_Click(object sender, RoutedEventArgs e)
    {
        if (System.IO.Path.GetPathRoot(VM.CurrentPath) is { Length: > 0 } root) LookUpDiscAgain(root);
    }

    /// <summary>
    /// "Look Up This Disc Again": asks MusicBrainz for the titles and the cover of the audio CD now. What is new replaces what is kept (the
    /// lists, the cover and the drive's name follow by themselves); the title bar says how it went.
    /// </summary>
    private async void LookUpDiscAgain(string root)
    {
        FlashTitle($"{BaseTitle} - Looking up the disc...");
        var result = await CdDiscInfo.LookUpAgainAsync(root);
        FlashTitle($"{BaseTitle} - " + result switch
        {
            CdDiscInfo.LookupResult.Changed   => "The disc information was updated",
            CdDiscInfo.LookupResult.Unchanged => "The disc information is up to date",
            CdDiscInfo.LookupResult.NotFound  => "MusicBrainz does not know this disc",
            _                                 => "Could not reach MusicBrainz",
        });
    }

    // ── Jump to Last Opened File (as in TeraTool's folder menu) ──────────────

    /// <summary>
    /// Goes to the folder (if it is not the one shown) and selects the file that was opened last in it: a file opened in this
    /// program (Enter, double-click, the picture viewer, the media player started from here). Says in the title bar when
    /// there is none, or when it is gone or hidden.
    /// </summary>
    private void JumpToLastOpened(string folder)
    {
        LibraryService.WaitForQueued(1000);   // a file opened a moment ago is written first
        var name = string.IsNullOrEmpty(folder) ? null : LibraryStore.GetLastOpened(folder);
        if (name == null)
        {
            FlashTitle($"{BaseTitle} - No file has been opened in this folder yet");
            return;
        }

        if (!string.Equals(SharedState.Key(folder), SharedState.Key(VM.CurrentPath), StringComparison.OrdinalIgnoreCase))
            VM.Navigate(folder);

        var item = VM.CurrentItems.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            FlashTitle($"{BaseTitle} - \"{name}\" is not in this folder any more, or it is hidden");
            return;
        }

        FileListView.SelectedItem = item;
        FileListView.ScrollIntoView(item);
        FileListView.Focus();
    }

    private void TreeCtxOpen_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) OpenTreeNode(_treeMenuNode);
    }

    /// <summary>
    /// Open (menu item and double-click) on a node of the tree. A playlist is a file: it plays in SweWolf Media Player (else in the program
    /// Windows has for it, no question). It is already shown as a folder when it is selected, so navigating there would look as if nothing happened.
    /// </summary>
    private void OpenTreeNode(TreeItemViewModel node)
    {
        var path = node.FullPath;
        if (node.IsPlaylist && System.IO.File.Exists(path))
        {
            if (MediaPlayerLauncher.Open(path, null) == LaunchResult.Started) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); return; }
            catch (Exception) { /* no program for it: show it as a folder instead */ }
        }
        VM.Navigate(path);
    }

    // ── The "N hidden items (click to show)" links: what they show must come into view ──────────────

    /// <summary>The link under the list: when the hidden items were just shown, the first of them is scrolled into view.</summary>
    private void ListHiddenLink_Click(object sender, RoutedEventArgs e)
    {
        // Hyperlink raises Click first and then runs its command, so look at the result after the command and the new list have been laid out.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var first = FileListView.Items.OfType<FileItemViewModel>().FirstOrDefault(i => i.IsHidden);
            if (first == null) return;   // hidden again, or none: hidden items are only in the list while they are shown
            FileListView.UpdateLayout();
            FileListView.ScrollIntoView(first);
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>The link under the tree: when the hidden folders were just shown, the first of them is scrolled into view.</summary>
    private void TreeHiddenLink_Click(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (NavigationTree.SelectedItem is not TreeItemViewModel current) return;
            var first = current.Children.FirstOrDefault(c => c.IsHidden);
            if (first == null) return;   // hidden again, or none
            NavigationTree.UpdateLayout();
            FindTreeContainer(NavigationTree, first)?.BringIntoView();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>The TreeViewItem of a node, looked for only through expanded nodes (what is not expanded has no container and is not on screen).</summary>
    private static TreeViewItem? FindTreeContainer(ItemsControl parent, TreeItemViewModel target)
    {
        foreach (var item in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container) continue;
            if (ReferenceEquals(item, target)) return container;
            if (container.IsExpanded && FindTreeContainer(container, target) is { } found) return found;
        }
        return null;
    }

    private void NavigationTree_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        DependencyObject? d = e.OriginalSource as DependencyObject;
        while (d != null && d is not TreeViewItem) d = d is Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        if (d is TreeViewItem { DataContext: TreeItemViewModel { IsPlaylist: true } node })
        {
            e.Handled = true;
            OpenTreeNode(node);
        }
    }

    private void TreeCtxOpenInNewTab_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.OpenNewTab(_treeMenuNode.FullPath, activate: false);
    }

    private void TreeCtxSetRoot_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) SetTreeRoot(_treeMenuNode.FullPath);
    }

    private void TreeCtxResetRoot_Click(object sender, RoutedEventArgs e) => VM.ResetTreeRoot();

    // The arrow next to the address bar: right-click for the root of the tree.
    private void GoMenu_Opened(object sender, RoutedEventArgs e)
    {
        GoResetRootMenuItem.IsEnabled = VM.HasTreeRoot;
        var typed = FolderTabViewModel.CleanTypedPath(AddressBar.Text);
        GoShowItemMenuItem.IsEnabled = typed.Length > 0 && (System.IO.File.Exists(typed) || System.IO.Directory.Exists(typed));
    }

    private void GoShowItem_Click(object sender, RoutedEventArgs e) => ShowItemFromAddress();

    private void GoSetRoot_Click(object sender, RoutedEventArgs e) => SetTreeRoot(AddressBar.Text);

    private void GoResetRoot_Click(object sender, RoutedEventArgs e) => VM.ResetTreeRoot();

    private void SetTreeRoot(string path)
    {
        if (!VM.SetTreeRoot(path))
            MessageBox.Show(this, $"The folder \"{path.Trim()}\" does not exist.", AppInfo.Name,
                MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void TreeCtxCut_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.PutFolderOnClipboard(_treeMenuNode.FullPath, cut: true);
    }

    private void TreeCtxCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.PutFolderOnClipboard(_treeMenuNode.FullPath, cut: false);
    }

    private void TreeCtxPaste_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode == null) return;
        if (FileClipboard.HasFiles()) VM.PasteInto(_treeMenuNode.FullPath);
        else VM.PasteFromKeyboard(_treeMenuNode.FullPath);   // a picture: "save it as a new PNG file?"
    }

    // ── Create Shortcut... ─────────────────────────────────────────────────────

    private void CtxMoveCopyTo_Click(object sender, RoutedEventArgs e) =>
        MoveCopyTo(FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList(), inArchive: VM.InArchive || VM.InPlaylist);

    /// <summary>Ctrl+M: Move/Copy to Folder for the selected folder when the tree has the focus, else for the selected items of the list.</summary>
    private void MoveCopyShortcut()
    {
        if (NavigationTree.IsKeyboardFocusWithin && NavigationTree.SelectedItem is TreeItemViewModel node)
        {
            _treeMenuNode = node;
            TreeCtxMoveCopyTo_Click(this, new RoutedEventArgs());
        }
        else if (FileListView.SelectedItems.Count > 0)
            CtxMoveCopyTo_Click(this, new RoutedEventArgs());
    }

    private void TreeCtxMoveCopyTo_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode == null) return;
        string path = _treeMenuNode.FullPath;
        bool isDrive = System.IO.Path.GetPathRoot(path)?.TrimEnd('\\', '/').Equals(path.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) == true;
        if (isDrive)
        {
            MessageBox.Show("A whole drive cannot be moved or copied.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        MoveCopyTo(new List<string> { path }, inArchive: !System.IO.Directory.Exists(path) && !System.IO.File.Exists(path));
    }

    /// <summary>
    /// Asks where to (a typed or browsed folder, or one from the user's list; Move is pre-selected) and then moves or copies the items there
    /// with the same code as Paste and drag and drop: progress window, questions about names that are taken, related files, the library follows.
    /// </summary>
    private async void MoveCopyTo(List<string> items, bool inArchive, string? suggestedFolder = null, bool relatedAlreadyAsked = false)
    {
        if (inArchive)
        {
            MessageBox.Show("Move/Copy to Folder does not work inside a compressed file or a playlist. Use Copy and Paste to unpack files.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        items = items.Where(p => System.IO.File.Exists(p) || System.IO.Directory.Exists(p)).ToList();
        if (items.Count == 0)
        {
            MessageBox.Show("Select the files or folders to move or copy first.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new MoveCopyToDialog(items, suggestedFolder: suggestedFolder) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        try { System.IO.Directory.CreateDirectory(dialog.FolderPath); }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot make the folder \"{dialog.FolderPath}\": {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // Audio CD tracks among the items are ripped there by RipDroppedTracks (a moment later, from the dispatcher): the box says whether to open the folder then.
        _openFolderAfterRip = dialog.OpenInNewTab;
        var result = await VM.DropFilesAsync(dialog.FolderPath, items, dialog.IsMove, relatedAlreadyAsked);
        _ = Dispatcher.BeginInvoke(new Action(() => _openFolderAfterRip = false), System.Windows.Threading.DispatcherPriority.ContextIdle);   // not for a later drag (nothing to wait for)

        // "Open This Folder in a New Tab When Finished": only when something was done and the user did not cancel.
        if (dialog.OpenInNewTab && result is { Canceled: false } && result.Done.Count > 0)
            ShowFolderInTab(dialog.FolderPath, result.Done.Select(d => d.To).ToList());
    }

    /// <summary>
    /// Shows <paramref name="folder"/> in a new tab (made active), or switches to the tab that already shows it, and selects the
    /// <paramref name="items"/> there (the top-level items in the folder: a moved folder is selected, not its files). A tab that comes to the
    /// front reads its folder again in the background, so the selection is tried again for a moment until the items are listed.
    /// </summary>
    private void ShowFolderInTab(string folder, List<string> items)
    {
        static bool Same(string? a, string? b) =>
            !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
            && string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

        var existing = VM.Tabs.FirstOrDefault(t => Same(t.CurrentPath, folder));
        if (existing != null) VM.ActiveTab = existing;
        else VM.OpenNewTab(folder, activate: true);

        // What stands out in the folder: the item itself, or for something deeper (a merged folder reports its files) the folder it is in.
        var top = items
            .Select(p => System.IO.Path.GetRelativePath(folder, p))
            .Where(r => !r.StartsWith("..", StringComparison.Ordinal) && !System.IO.Path.IsPathRooted(r))
            .Select(r => System.IO.Path.Combine(folder, r.Split('\\', '/')[0]))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (top.Count == 0) return;

        int attempts = 0;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            attempts++;
            var set = new HashSet<string>(top, StringComparer.OrdinalIgnoreCase);
            bool listed = VM.CurrentItems.Any(i => set.Contains(i.FullPath));
            if (listed || attempts >= 20)   // up to about 3 seconds
            {
                timer.Stop();
                if (listed) OnSelectPathsRequested(top);
            }
        };
        timer.Start();
    }

    /// <summary>
    /// Move/Copy to Folder from the picture viewer: the same window (it is owned by the viewer, which covers the screen) and the same transfer
    /// as <see cref="MoveCopyTo"/>, but it says what was done, so the viewer can go on to the next picture after a move.
    /// </summary>
    private async Task<PictureViewerWindow.MoveCopyOutcome?> MoveCopyForViewer(Window owner, string path, Func<bool, IReadOnlyList<string>?> sidesFor)
    {
        if (!System.IO.File.Exists(path)) return null;

        var dialog = new MoveCopyToDialog(new List<string> { path }, showOpenInTab: false) { Owner = owner };
        if (dialog.ShowDialog() != true) return null;

        try { System.IO.Directory.CreateDirectory(dialog.FolderPath); }
        catch (Exception ex)
        {
            MessageBox.Show(owner, $"Cannot make the folder \"{dialog.FolderPath}\": {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }

        var sides = sidesFor(dialog.IsMove);   // which files that belong to the picture go along (null: the user canceled)
        if (sides == null) return null;

        var items = new List<string> { path };
        items.AddRange(sides);
        var result = await VM.DropFilesAsync(dialog.FolderPath, items, dialog.IsMove);
        return result == null ? null : new PictureViewerWindow.MoveCopyOutcome(dialog.IsMove, dialog.FolderPath, result.Done);
    }

    private void CtxCreateShortcut_Click(object sender, RoutedEventArgs e) =>
        CreateShortcutsFor(FileListView.SelectedItems.OfType<FileItemViewModel>().Where(i => !i.IsInArchive).Select(i => i.FullPath).ToList());

    private void TreeCtxCreateShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) CreateShortcutsFor(new[] { _treeMenuNode.FullPath });
    }

    /// <summary>
    /// Asks in which folder (the folder shown is suggested; Windows' own Create Shortcut always uses the item's folder) and makes a shortcut
    /// to each item there. The ones that cannot be made are listed at the end. If the folder is the one shown, the list is read again and the
    /// new shortcuts are selected.
    /// </summary>
    private void CreateShortcutsFor(IReadOnlyList<string> targets)
    {
        targets = targets.Where(t => System.IO.File.Exists(t) || System.IO.Directory.Exists(t)).ToList();
        if (targets.Count == 0) return;

        string NameOf(string t) => System.IO.Path.GetFileName(t.TrimEnd(System.IO.Path.DirectorySeparatorChar)) is { Length: > 0 } n ? n : t;
        var what = targets.Count == 1 ? $"\"{NameOf(targets[0])}\"" : $"these {targets.Count} items";
        var suggested = VM.HasFolder && !VM.InArchive && System.IO.Directory.Exists(VM.CurrentPath)
            ? VM.CurrentPath
            : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        // A workspace or session file gets its own question: a shortcut that opens it in this program, or a plain one.
        var specs = ChooseShortcutSpecs(targets, ref what);
        if (specs == null) return;

        MakeShortcuts(specs, what, suggested);
    }

    /// <summary>Asks in which folder, then makes the shortcuts with the questions about an existing one and about no permission (see <see cref="ShortcutMaker.CreateAll(IReadOnlyList{ShortcutSpec}, string, string, Func{string, bool}, Func{string, bool})"/>).</summary>
    private void MakeShortcuts(IReadOnlyList<ShortcutSpec> specs, string what, string suggested)
    {
        var folder = CreateShortcutToDialog.Ask(this, what, suggested);
        if (folder == null) return;
        CreateShortcutsIn(specs, folder);
    }

    /// <summary>Makes the shortcuts in <paramref name="folder"/> (overwrite and no-permission questions as for "Create Shortcut..."), selects them if that folder is shown.</summary>
    private void CreateShortcutsIn(IReadOnlyList<ShortcutSpec> specs, string folder)
    {
        var result = ShortcutMaker.CreateAll(specs, folder, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            confirmOverwrite: lnk => MessageBox.Show(this,
                $"A shortcut with this name already exists in this folder:\n\n{System.IO.Path.GetFileName(lnk)}\n\nDo you want to overwrite it?",
                "Create shortcut", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK,
            useDesktop: inFolder => MessageBox.Show(this,
                $"You do not have permission to make a shortcut in this folder:\n\n{inFolder}\n\nDo you want to make it on the Desktop instead?",
                "Create shortcut", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes);
        var made = result.Made;
        var errors = result.Errors;

        if (errors.Count > 0)
            MessageBox.Show(this, "These shortcuts could not be made:\n\n" + string.Join("\n", errors.Take(8)) + (errors.Count > 8 ? $"\n... and {errors.Count - 8} more." : ""),
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);

        if (made.Count == 0) return;

        // The folder shown: the new shortcuts appear and are selected (the folder watcher would show them a moment later anyway).
        if (VM.HasFolder && !VM.InArchive && made.Any(m => string.Equals(System.IO.Path.GetDirectoryName(m)?.TrimEnd('\\'), VM.CurrentPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
        {
            VM.RefreshCommand.Execute(null);
            ReselectInList(made);
        }
        FlashTitle($"{BaseTitle} - {(made.Count == 1 ? "Shortcut made" : $"{made.Count} shortcuts made")}");
    }

    // ── Create shortcut to workspace / Session ────────────────────────────────

    /// <summary>The item shows only when there is a workspace (opened or saved in this run) and says which.</summary>
    private void WorkspaceRoot_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender) return;   // the submenus below open too
        var file = _lastWorkspaceFile;
        bool has = file != null && System.IO.File.Exists(file);
        WorkspaceShortcutItem.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        if (has) WorkspaceShortcutItem.Header = $"Create shortcut to workspace \"{System.IO.Path.GetFileNameWithoutExtension(file!).Replace("_", "__")}\"...";
        FillSavedList(WorkspaceRootMenu, StoreKind.Workspace, null);
    }

    /// <summary>The item shows only while a session is on.</summary>
    private void SessionRoot_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource != sender) return;
        var file = VM.Session.FilePath;
        bool has = VM.Session.IsActive && file != null && System.IO.File.Exists(file);
        SessionShortcutItem.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        if (has) SessionShortcutItem.Header = $"Create shortcut to session \"{(VM.Session.Name ?? "").Replace("_", "__")}\"...";
        FillSavedList(SessionRootMenu, StoreKind.Session, VM.Session.IsActive ? VM.Session.Name : null);
    }

    private void WorkspaceShortcut_Click(object sender, RoutedEventArgs e) => ShortcutToTabSet(_lastWorkspaceFile, "Workspace");

    private void SessionShortcut_Click(object sender, RoutedEventArgs e) => ShortcutToTabSet(VM.Session.FilePath, "Session");

    /// <summary>
    /// A shortcut that starts this program with the workspace or session file as its argument (the program opens such a file given on the
    /// command line: a session goes on being saved into it). Named "Name (Workspace)" / "Name (Session)", suggested on the Desktop.
    /// </summary>
    private void ShortcutToTabSet(string? file, string kind)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(file) || !System.IO.File.Exists(file))
        {
            MessageBox.Show(this, $"The {kind.ToLowerInvariant()} file was not found.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var name = System.IO.Path.GetFileNameWithoutExtension(file);
        var spec = TabSetShortcutSpec(file, kind == "Workspace" ? StoreKind.Workspace : StoreKind.Session)!;
        MakeShortcuts(new[] { spec }, $"the {kind.ToLowerInvariant()} \"{name}\"", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
    }

    private void TreeCtxCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.CopyPathsAsText(new[] { _treeMenuNode.FullPath });
    }

    private void TreeCtxDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.DeleteFolder(_treeMenuNode.FullPath);
    }

    private void TreeCtxRename_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) RenameTreeFolder(_treeMenuNode);
    }

    /// <summary>True for a folder of the disk that may be renamed or deleted: not a drive, and nothing in an archive.</summary>
    private static bool CanRenameOrDelete(string path) =>
        CanChangeFolder(path) || PlaylistFile.IsPlaylist(path) || IsArchiveFileOnDisk(path);   // a playlist or a zip of the tree is a file: it can be renamed and deleted too

    /// <summary>A packed file itself (D:\Photos\Trip.zip), not something inside it.</summary>
    private static bool IsArchiveFileOnDisk(string path) =>
        ArchiveSupport.IsArchiveName(path) && System.IO.File.Exists(path);

    private static bool CanChangeFolder(string path) =>
        System.IO.Directory.Exists(path)
        && !string.Equals(System.IO.Path.GetPathRoot(path), path, StringComparison.OrdinalIgnoreCase);

    private void RenameTreeFolder(TreeItemViewModel node)
    {
        bool archive  = IsArchiveFileOnDisk(node.FullPath);
        bool playlist = PlaylistFile.IsPlaylist(node.FullPath) || archive;   // a file: the extension has its own box
        var dlg = new InputDialog(archive ? "Rename compressed file" : playlist ? "Rename playlist" : "Rename folder", "Enter new name:", node.Name,
            name => FolderTabViewModel.CheckNewName(node.FullPath, name), caseButtons: !playlist, keepExtension: playlist, extensionReadOnly: playlist, currentName: node.Name) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.InputText))
            VM.RenameFolder(node.FullPath, dlg.InputText);
    }

    /// <summary>F2 in the tree renames the selected folder; in the list it renames the selected item (what has the focus decides).</summary>
    private void NavigationTree_KeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+R / Ctrl+E in the tree rate the selected folder (in the list: the selected files).
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.R or Key.E)
        {
            if (NavigationTree.SelectedItem is TreeItemViewModel { FullPath.Length: > 0 } rated)
                RateFolder(rated.FullPath, rating: e.Key == Key.R);
            e.Handled = true;
            return;
        }

        // Delete and Ctrl+Shift+C in the tree, as in the tree's menu (the menu shows these keys).
        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            // A bookmark of the tree stands for the folder it points to: Delete removes the bookmark, never that folder.
            if (NavigationTree.SelectedItem is TreeItemViewModel { Bookmark: { } bookmark })
                RemoveBookmark(bookmark);
            else if (NavigationTree.SelectedItem is TreeItemViewModel { IsBookmarksRoot: true })
            { /* the Bookmarks node itself stays */ }
            else if (NavigationTree.SelectedItem is TreeItemViewModel { FullPath.Length: > 0 } doomed && CanRenameOrDelete(doomed.FullPath))
                VM.DeleteFolder(doomed.FullPath);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.C && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (NavigationTree.SelectedItem is TreeItemViewModel { FullPath.Length: > 0 } pathNode)
                VM.CopyPathsAsText(new[] { pathNode.FullPath });
            e.Handled = true;
            return;
        }

        // Ctrl+C / Ctrl+X / Ctrl+V in the tree work on the selected folder, as the tree's menu does (Cut: not a drive or anything
        // in an archive; Paste: into the folder, if it is a real folder and the clipboard holds files).
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.C or Key.X or Key.V)
        {
            if (NavigationTree.SelectedItem is TreeItemViewModel { FullPath.Length: > 0 } selected)
            {
                if (e.Key == Key.C) VM.PutFolderOnClipboard(selected.FullPath, cut: false);
                else if (e.Key == Key.X && CanChangeFolder(selected.FullPath)) VM.PutFolderOnClipboard(selected.FullPath, cut: true);
                else if (e.Key == Key.V) VM.PasteFromKeyboard(selected.FullPath);   // says why when there is nothing to paste or nowhere to paste it
            }
            else if (e.Key == Key.V) VM.PasteFromKeyboard("");   // This PC, Quick Access: no folder: the message says so
            e.Handled = true;
            return;
        }

        if (e.Key != Key.F2) return;

        if (NavigationTree.SelectedItem is TreeItemViewModel { FullPath.Length: > 0 } node && CanRenameOrDelete(node.FullPath))
            RenameTreeFolder(node);

        e.Handled = true;
    }

    private void TreeCtxNewFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) VM.CreateFolderIn(_treeMenuNode.FullPath);
    }

    private void TreeCtxProperties_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode == null) return;

        try
        {
            PropertiesHelper.Show(new[] { _treeMenuNode.FullPath }, OnPropertiesChanged);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot show properties: {ex.Message}", AppInfo.Name,
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ── A picture dragged in from a web browser ──────────────────────────────

    /// <summary>The folder a picture can be dropped in: a real folder of the disk (not This PC, not inside a compressed file).</summary>
    private static bool CanSaveIn(string? folder) =>
        !string.IsNullOrEmpty(folder) && System.IO.Directory.Exists(folder) && !ArchiveSupport.IsInside(folder);

    /// <summary>The existing files of a file drop (from Explorer, another program or this one), else null.</summary>
    private static List<string>? DroppedFiles(IDataObject data)
    {
        try
        {
            if (!data.GetDataPresent(DataFormats.FileDrop) || data.GetData(DataFormats.FileDrop) is not string[] paths) return null;
            var list = paths.Where(p => System.IO.File.Exists(p) || System.IO.Directory.Exists(p)).ToList();
            return list.Count > 0 ? list : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// What a file drop does, as in Explorer: Ctrl copies, Shift moves, otherwise a move on the same drive and a copy to another.
    /// Whatever the source does not allow is changed to the other one; None for a move to the folder the files are in already.
    /// </summary>
    private DragDropEffects FileDropEffect(DragEventArgs e, string folder, List<string> files)
    {
        if (AppSettingsStore.Current.DisableInternalDragDrop) return DragDropEffects.None;   // Settings > Drag and Drop
        if (VM.ActiveTab.IsBookmarksFolder(folder))
        {
            // The Bookmarks folder only holds bookmarks: files and folders dropped there become bookmarks (nothing is copied or moved).
            // Whatever comes from the Bookmarks folder itself is not handled. The link cursor tells that a link is made.
            if (files.Any(f => VM.ActiveTab.IsBookmarksFolder(f))) return DragDropEffects.None;
            return (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link
                 : (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
        }

        // Right button: the menu (Copy Here, Move Here, Create Shortcut Here) decides at the drop; show a copy cursor meanwhile.
        _rightDrag = (e.KeyStates & DragDropKeyStates.RightMouseButton) != 0 || (_rightDrag && e.KeyStates == DragDropKeyStates.None);
        if (_rightDrag)
            return (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy
                 : (e.AllowedEffects & DragDropEffects.Move) != 0 ? DragDropEffects.Move
                 : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.None;

        bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
        bool shift = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0;
        bool sameDrive = string.Equals(System.IO.Path.GetPathRoot(files[0]), System.IO.Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase);
        var effect = ctrl ? DragDropEffects.Copy : shift ? DragDropEffects.Move : sameDrive ? DragDropEffects.Move : DragDropEffects.Copy;

        if ((e.AllowedEffects & effect) == 0)
            effect = effect == DragDropEffects.Move ? DragDropEffects.Copy : DragDropEffects.Move;
        if ((e.AllowedEffects & effect) == 0) return DragDropEffects.None;

        if (effect == DragDropEffects.Move)
        {
            var target = folder.TrimEnd('\\', '/');
            bool allThere = files.All(f => string.Equals(System.IO.Path.GetDirectoryName(f.TrimEnd('\\', '/'))?.TrimEnd('\\', '/'), target, StringComparison.OrdinalIgnoreCase));
            if (allThere) return DragDropEffects.None;   // moving where they are already: nothing to do
        }
        return effect;
    }

    /// <summary>The folder a drop on the list goes to: a folder row under the mouse, else the folder shown.</summary>
    private string? ListDropFolder(DragEventArgs e)
    {
        if (FindItemUnder<FileItemViewModel>(e.OriginalSource) is { IsDirectory: true, IsInArchive: false } row && CanSaveIn(row.FullPath))
            return row.FullPath;
        var shown = VM.ActiveTab.FolderPath;
        return CanSaveIn(shown) ? shown : null;
    }

    // ── Files dropped on a program: it is started with them as arguments, as in Windows Explorer ──

    private static readonly HashSet<string> DropProgramExtensions = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".com", ".bat", ".cmd", ".scr" };

    /// <summary>The program row under the mouse that can take the dropped files (a real file on the disk, not dropped on itself), else null.</summary>
    private string? DropProgramUnder(DragEventArgs e, List<string>? files)
    {
        if (files == null || AppSettingsStore.Current.DisableInternalDragDrop) return null;   // Settings > Drag and Drop turns every file drop off
        if (FindItemUnder<FileItemViewModel>(e.OriginalSource) is not { IsDirectory: false, IsInArchive: false } row) return null;
        if (!DropProgramExtensions.Contains(System.IO.Path.GetExtension(row.FullPath)) || !System.IO.File.Exists(row.FullPath)) return null;
        if (files.Any(f => string.Equals(f, row.FullPath, StringComparison.OrdinalIgnoreCase))) return null;
        return row.FullPath;
    }

    /// <summary>Copy (or Link) is shown, never Move: a Move would make the sender delete the files it dropped.</summary>
    private static DragDropEffects DropProgramEffect(DragEventArgs e) =>
        (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy
        : (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.None;

    /// <summary>
    /// One argument in the form both a program and a batch file read back correctly: in quotes, a folder without its trailing backslash (it would
    /// escape the closing quote), and a drive root (<c>D:\</c>, which has no spaces) not in quotes.
    /// </summary>
    private static string QuoteArgument(string path)
    {
        var p = path.Length > 3 ? path.TrimEnd('\\') : path;
        return p.EndsWith('\\') ? p : "\"" + p + "\"";
    }

    private void RunProgramWithFiles(string program, List<string> files)
    {
        if (!Views.StartProgramDialog.Confirm(program, null, files.Count)) return;   // the question about the program (Settings > Security)
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = program,
                Arguments = string.Join(" ", files.Select(QuoteArgument)),
                WorkingDirectory = System.IO.Path.GetDirectoryName(program) ?? "",
                UseShellExecute = true,   // Windows asks for the administrator itself when the program needs it
            });
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { /* the user said no to the administrator question */ }
        catch (Exception ex)
        {
            MessageBox.Show($"Cannot start \"{System.IO.Path.GetFileName(program)}\": {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void FileListView_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DropProgramUnder(e, DroppedFiles(e.Data)) != null) { e.Effects = DropProgramEffect(e); return; }
        var folder = ListDropFolder(e);
        if (folder == null) { e.Effects = DragDropEffects.None; return; }
        if (DroppedFiles(e.Data) == null && !DroppedImage.CanAccept(e.Data)) FileZillaDrop.Log("DragOver (not accepted)", e.Data, folder);
        if (DroppedImage.CanAccept(e.Data)) { e.Effects = VM.ActiveTab.IsBookmarksFolder(folder) ? DragDropEffects.None : DragDropEffects.Copy; return; }
        e.Effects = DroppedFiles(e.Data) is { } files ? FileDropEffect(e, folder, files) : DragDropEffects.None;
    }

    private bool _rightDrag;   // the drag over us is made with the right mouse button (the key state may be gone when Drop comes)

    private void FileListView_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var dropped = DroppedFiles(e.Data);
        if (DropProgramUnder(e, dropped) is { } program && dropped != null)
        {
            _rightDrag = false;
            e.Effects = DropProgramEffect(e);
            // The sender (Explorer ...) waits until Drop returns: the program starts afterwards.
            Dispatcher.BeginInvoke(new Action(() => RunProgramWithFiles(program, dropped)), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }
        var folder = ListDropFolder(e);
        if (folder != null) HandleDrop(e, folder);
    }

    /// <summary>
    /// The menu of a drop with the right mouse button, as in Explorer: Copy Here, Move Here, Create Shortcut Here, Cancel. The bold
    /// one is what a drop with the left button would have done (a move on the same drive, else a copy).
    /// </summary>
    private void ShowDropMenu(string folder, List<string> files, DragDropEffects allowed)
    {
        bool sameDrive = string.Equals(System.IO.Path.GetPathRoot(files[0]), System.IO.Path.GetPathRoot(folder), StringComparison.OrdinalIgnoreCase);
        var target = folder.TrimEnd('\\', '/');
        bool allThere = files.All(f => string.Equals(System.IO.Path.GetDirectoryName(f.TrimEnd('\\', '/'))?.TrimEnd('\\', '/'), target, StringComparison.OrdinalIgnoreCase));
        bool canMove = (allowed & DragDropEffects.Move) != 0 && !allThere;
        bool canCopy = (allowed & DragDropEffects.Copy) != 0;
        bool canLink = (allowed & DragDropEffects.Link) != 0;
        bool moveIsDefault = sameDrive && canMove;

        MenuItem Item(string header, bool enabled, bool bold, Action action)
        {
            var mi = new MenuItem { Header = header, IsEnabled = enabled, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };
            mi.Click += (_, _) => action();
            return mi;
        }

        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint, PlacementTarget = this };
        menu.Items.Add(Item("_Copy here", canCopy, !moveIsDefault && canCopy, () => VM.DropFiles(folder, files, move: false)));
        menu.Items.Add(Item("_Move here", canMove, moveIsDefault, () => VM.DropFiles(folder, files, move: true)));
        menu.Items.Add(Item("Create _shortcut here", canLink, false,
            () => CreateShortcutsIn(files.Select(f => new ShortcutSpec(f)).ToList(), folder)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Cancel", true, false, () => { }));

        // The drag came from another program (Explorer is in front): a menu in a window that is not active closes at once, so take the
        // front first and open the menu when that is done.
        try
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Dispatcher.BeginInvoke(new Action(() => menu.IsOpen = true), System.Windows.Threading.DispatcherPriority.Input);
        }
        catch (Exception ex) { LogFiles.AppendError($"Drop menu: {ex}"); }
    }

    /// <summary>A browser's picture becomes a file; files are copied or moved like a paste (after the drop has returned to the sender).</summary>
    private void HandleDrop(DragEventArgs e, string folder)
    {
        if (DroppedImage.CanAccept(e.Data))
        {
            if (!VM.ActiveTab.IsBookmarksFolder(folder)) SavePicture(e, folder);   // no picture files in the Bookmarks folder
            return;
        }

        var files = DroppedFiles(e.Data);
        FileZillaDrop.Log("Drop", e.Data, folder);
        if (files == null) return;
        var effect = FileDropEffect(e, folder, files);

        if (FileZillaDrop.IsDummy(e.Data, files) && !VM.ActiveTab.IsBookmarksFolder(folder) && !AppSettingsStore.Current.DisableInternalDragDrop)
        {
            // From FileZilla's server list: only a dummy folder; one shell copy of it tells FileZilla where to download to.
            _rightDrag = false;
            e.Effects = DragDropEffects.Copy;
            var dummies = files;
            Dispatcher.BeginInvoke(new Action(() => FileZillaDrop.Copy(dummies, folder)), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }

        if (VM.ActiveTab.IsBookmarksFolder(folder))
        {
            // Dropped in the Bookmarks folder (either mouse button): bookmarks are made, after the drop has returned to the sender.
            _rightDrag = false;
            e.Effects = effect;
            if (effect == DragDropEffects.None) return;
            Dispatcher.BeginInvoke(new Action(() => BookmarkPaths(files, folder, move: false)), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }

        if (_rightDrag)
        {
            // Dropped with the right button, as in Explorer: a menu asks what to do. Nothing is done by the sender (effect None).
            _rightDrag = false;
            e.Effects = DragDropEffects.None;
            if (effect == DragDropEffects.None) return;
            var allowed = e.AllowedEffects;
            Dispatcher.BeginInvoke(new Action(() => ShowDropMenu(folder, files, allowed)), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }
        e.Effects = effect;
        if (effect == DragDropEffects.None) return;

        // The sender (Explorer ...) waits until Drop returns: dialogs and the transfer start afterwards.
        bool move = effect == DragDropEffects.Move;
        Dispatcher.BeginInvoke(new Action(() => VM.DropFiles(folder, files, move)), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>The folder of the tree under the mouse, if it can take a picture.</summary>
    private string? TreeFolderUnder(DragEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element != null && element is not TreeViewItem)
            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);

        var path = ((element as TreeViewItem)?.DataContext as TreeItemViewModel)?.FullPath;
        return CanSaveIn(path) ? path : null;
    }

    private void NavigationTree_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var folder = TreeFolderUnder(e);
        if (folder == null) { e.Effects = DragDropEffects.None; return; }
        if (DroppedImage.CanAccept(e.Data)) { e.Effects = VM.ActiveTab.IsBookmarksFolder(folder) ? DragDropEffects.None : DragDropEffects.Copy; return; }
        e.Effects = DroppedFiles(e.Data) is { } files ? FileDropEffect(e, folder, files) : DragDropEffects.None;
    }

    private void NavigationTree_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var folder = TreeFolderUnder(e);
        if (folder != null) HandleDrop(e, folder);
    }

    /// <summary>
    /// Takes the picture out of the drop (now: the data is only valid in the handler), then saves it in <paramref name="folder"/>
    /// (a download may take a moment). A new file is selected when its folder is the one shown.
    /// </summary>
    private async void SavePicture(DragEventArgs e, string folder)
    {
        DroppedImage.Payload? payload;
        try { payload = DroppedImage.Read(e.Data); }
        catch { payload = null; }
        if (payload == null) return;

        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var saved = await DroppedImage.SaveAsync(payload, folder);

            bool shown = string.Equals(SharedState.Key(folder), SharedState.Key(VM.ActiveTab.FolderPath), StringComparison.OrdinalIgnoreCase);
            if (shown)
            {
                VM.RefreshCommand.Execute(null);
                SelectInList(saved);
                FileListView.Focus();
            }
            FlashTitle($"{BaseTitle} - Saved {System.IO.Path.GetFileName(saved)}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    // ── The Windows menu ("More Options") ─────────────────────────────────────

    private void CtxMoreOptions_Click(object sender, RoutedEventArgs e) => ShowWindowsMenu();

    private void TreeCtxMoreOptions_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) ShowWindowsMenuForFolder(_treeMenuNode.FullPath);
    }

    /// <summary>The Windows menu of the selected items of the list, or of the shown folder when nothing is selected.</summary>
    private void ShowWindowsMenu()
    {
        if (VM.InArchive) return;   // not on the disk: Windows has no menu for it

        // On the empty part of the list (or with nothing selected) the menu is the folder's, as in Explorer.
        var paths = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();
        if (paths.Count > 0 && !_contextOverEmpty)
            ShellContextMenu.ShowFor(paths, AfterWindowsMenu);
        else if (System.IO.Directory.Exists(VM.CurrentPath))
            ShellContextMenu.ShowForBackground(VM.CurrentPath, AfterWindowsMenu);
    }

    private void ShowWindowsMenuForFolder(string folder)
    {
        if (System.IO.Directory.Exists(folder) || System.IO.File.Exists(folder))
            ShellContextMenu.ShowFor(new[] { folder }, AfterWindowsMenu);
    }

    private bool _refreshOnActivate;

    /// <summary>
    /// The chosen command may have made, changed or removed files (7-Zip, Create shortcut, PowerRename ...), some of them a moment later
    /// in another program: the folder is read again now and once more when the window comes back to the front.
    /// </summary>
    private void AfterWindowsMenu(string? error)
    {
        if (error != null)
            MessageBox.Show(this, $"The Windows menu could not be used: {error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);

        _refreshOnActivate = true;
        RefreshKeepingSelection();
    }

    private void RefreshKeepingSelection()
    {
        var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().Select(i => i.FullPath).ToList();
        VM.RefreshCommand.Execute(null);
        ReselectInList(selected);
    }

    // ── Rename all selected music and video files with smart rename, and undo ─────────────────

    private async void CtxSmartRenameAll_Click(object sender, RoutedEventArgs e) => await SmartRenameSelectionAsync();

    private async Task SmartRenameSelectionAsync()
    {
        var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().ToList();
        var renamed  = await VM.ActiveTab.SmartRenameSelectedAsync(selected);
        if (renamed.Count > 0) ReselectInList(renamed);   // the renamed files stay selected
    }

    /// <summary>
    /// F2, the menu's Rename and the info line's Rename button. One item: the Rename box. Several items (2026-12-06, the user: a single
    /// rename of several selected files only renamed the first): the multiple rename window with a name pattern and an extension pattern
    /// (<see cref="MultiRenameDialog"/>), which for music and video files also has "Use smart names" (the smart rename of the selection).
    /// All files or all folders (a folder has no extension); a mix gets a message, never a silent rename of just some items.
    /// </summary>
    private async void RenameSelectionFromList()
    {
        var selected = FileListView.SelectedItems.OfType<FileItemViewModel>().ToList();
        if (selected.Count == 0) return;
        if (selected.Count == 1) { ShowRenameDialog(selected[0]); return; }

        // Files or folders, never both (2026-12-07, the user: a folder has no extension, a mixed list would be confusing).
        bool anyFolder = selected.Any(i => i.IsDirectory), anyFile = selected.Any(i => !i.IsDirectory);
        if (anyFolder && anyFile)
        {
            MessageBox.Show(this,
                "The selection has both files and folders. Select only files or only folders to rename them together.",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (selected.Any(i => i.IsInArchive)) return;   // packed files are read-only

        var files = selected;
        bool foldersOnly = anyFolder;
        bool offerSmart = !foldersOnly && files.Any(i => SmartName.Applies(i.Name));
        var dlg = MultiRenameDialog.Ask(this, files, 0, offerSmart, foldersOnly);
        switch (dlg.Outcome)
        {
            case MultiRenameOutcome.Smart:
                await SmartRenameSelectionAsync();
                break;
            case MultiRenameOutcome.Rename:
                var renamed = await VM.ActiveTab.RenameManyAsync(dlg.Renames);
                if (renamed.Count > 0) ReselectInList(renamed);   // the renamed files stay selected
                break;
        }
    }

    /// <summary>The Undo button next to "File 3/4" (and Ctrl+Z): takes back the last file operation, see Helpers/FileUndo.cs.</summary>
    private async void UndoLast_Click(object sender, RoutedEventArgs e) => await VM.ActiveTab.RunUndoAsync();

    // ── Ctrl+V in the Bookmarks folder ────────────────────────────────────────

    /// <summary>
    /// A paste in the Bookmarks folder or one of its groups: a path (or files and folders) on the clipboard becomes a bookmark at
    /// once; a web address becomes an Internet shortcut after the page's title and icon were fetched (15 seconds at the most) and the
    /// name was confirmed; anything else is refused with an explanation. Nothing is ever copied into the Bookmarks folder.
    /// </summary>
    private void PasteIntoBookmarks(string folder)
    {
        var input = BookmarkPaste.Read();
        switch (input.Kind)
        {
            case BookmarkPaste.Kind.Paths:
                BookmarkPaths(input.Paths, folder, input.Cut);
                break;
            case BookmarkPaste.Kind.WebAddress:
                BookmarkWebAddress(input.Url!, folder);
                break;
            default:
                MessageBox.Show(this, BookmarkPaste.RefusedText, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                break;
        }
    }

    /// <summary>
    /// Files and folders that were pasted or dropped into the Bookmarks folder (or a group) become bookmarks; a shortcut file (.lnk, .url) is
    /// copied as it is, because a bookmark of a shortcut would be no use.
    /// </summary>
    private void BookmarkPaths(IReadOnlyList<string> paths, string folder, bool move)
    {
        var shortcuts = paths.Where(BookmarkPaste.IsShortcutFile).ToList();
        var others    = paths.Where(p => !shortcuts.Contains(p)).ToList();
        if (shortcuts.Count > 0) CopyShortcutsIntoBookmarks(shortcuts, folder, move);
        if (others.Count > 0)    AddBookmarks(others, folder);
    }

    /// <summary>
    /// Shortcut files pasted into the Bookmarks folder (or a group) are the bookmarks themselves: they are copied (a cut moves them), a
    /// name that is taken gets (2), (3), nothing is ever replaced.
    /// </summary>
    private void CopyShortcutsIntoBookmarks(List<string> shortcuts, string folder, bool move)
    {
        var done = new List<string>();
        var problems = new List<string>();

        foreach (var source in shortcuts)
        {
            try
            {
                var target = BookmarkStore.UniquePath(folder, System.IO.Path.GetFileNameWithoutExtension(source), System.IO.Path.GetExtension(source));
                if (move) System.IO.File.Move(source, target);
                else      System.IO.File.Copy(source, target, overwrite: false);
                done.Add(target);
            }
            catch (Exception ex)
            {
                problems.Add($"{System.IO.Path.GetFileName(source)}: {ex.Message}");
            }
        }

        if (done.Count > 0)
        {
            if (move) FileClipboard.Clear();   // as after any cut and paste
            VM.RefreshFolder(folder);
            OnSelectPathRequested(done[^1]);
            FlashTitle(done.Count == 1
                ? $"{BaseTitle} - Shortcut copied: {System.IO.Path.GetFileNameWithoutExtension(done[0])}"
                : $"{BaseTitle} - {done.Count} shortcuts copied");
        }

        if (problems.Count > 0)
            MessageBox.Show(this, "These shortcuts could not be copied:\n\n" + string.Join("\n", problems), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void BookmarkWebAddress(string url, string folder, bool webFolder = false)
    {
        if (BookmarkStore.FindUrlBookmark(url, folder) is { } existing)
        {
            // A message box, not only the title bar: a paste that seems to do nothing looks like a fault.
            MessageBox.Show(this, $"This web address is bookmarked in this folder already, as \"{System.IO.Path.GetFileNameWithoutExtension(existing)}\".",
                            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // The page's title and icon: the window says what is going on, and Cancel (or 15 seconds) goes on without them.
        var info = WaitWindow.Run(this, AppInfo.Name, "Getting the title and icon of the web page...", url,
                                  ct => WebPageInfoReader.ReadAsync(url, 15, ct));

        // The suggested name, made different from a bookmark of that name that is there already.
        var suggested = BookmarkStore.SuggestUrlName(url, info?.Title);
        var name = suggested;
        for (int i = 2; System.IO.File.Exists(System.IO.Path.Combine(folder, name + ".url")); i++) name = $"{suggested} ({i})";

        var dlg = new InputDialog("New bookmark", "Enter a name for the bookmark:", name, typed =>
        {
            var clean = BookmarkStore.CleanName(typed);
            if (clean.Length == 0) return "Type a name.";
            return System.IO.File.Exists(System.IO.Path.Combine(folder, clean + ".url"))
                ? $"There is a bookmark named \"{clean}\" already. Choose a different name." : null;
        }, hint: url) { Owner = this, Width = 570 };   // 50 % wider than the usual 380: the title of a page is often long
        if (dlg.ShowDialog() != true) return;

        var path = BookmarkStore.AddUrl(url, dlg.InputText, info?.IconIco, folder, out var error, webFolder);
        if (path == null)
        {
            MessageBox.Show(this, $"The bookmark could not be made:\n{error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        VM.RefreshFolder(folder);
        OnSelectPathRequested(path);
        FlashTitle($"{BaseTitle} - Bookmark added: {System.IO.Path.GetFileNameWithoutExtension(path)}");
    }

    // ── New File from Clipboard ───────────────────────────────────────────────

    /// <summary>
    /// Makes a file of the clipboard's text (.txt) or picture (.png) in <paramref name="folder"/> at once, with a name that has the date
    /// and time, then asks for the name. OK renames it if the name was changed; Cancel sends the file to the Recycle Bin.
    /// </summary>
    private async void NewFileFromClipboard(string folder)
    {
        if (!CanSaveIn(folder)) return;
        if (FolderTabViewModel.IsUnderBookmarks(folder))   // the Bookmarks folder only holds bookmarks
        {
            MessageBox.Show(this, BookmarkPaste.RefusedText, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var path = ClipboardFile.Create(folder, out var error, out var accessDenied, out var content, out var suggested);
        if (path == null && accessDenied && content != null && suggested != null)
        {
            await NewFileFromClipboardAsAdministrator(folder, suggested, content);
            return;
        }
        if (path == null)
        {
            MessageBox.Show(this, $"Cannot create the file: {error}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var name = System.IO.Path.GetFileName(path);
        string Real(string typed) => ShellExtensions.RestoreExtension(name, typed);   // a hidden extension is put back, as in Rename

        var shown = ShellExtensions.DisplayName(name);
        var dlg = new InputDialog("New file from clipboard", "Enter a name for the new file:", shown,
            typed => FolderTabViewModel.CheckNewName(path, Real(typed)),
            keepExtension: shown == name) { Owner = this };

        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.InputText))
        {
            var finalPath = System.IO.Path.Combine(folder, Real(dlg.InputText).Trim());
            try
            {
                if (!string.Equals(finalPath, path, StringComparison.Ordinal))
                    System.IO.File.Move(path, finalPath);
                path = finalPath;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Cannot rename the file: {ex.Message}\n\nIt keeps the name {name}.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            FileUndo.Set(CreatedUndo.ForNewFile(path));   // Undo removes it again while it is unchanged
            VM.RefreshFolder(folder);
            OnSelectPathRequested(path);   // the new file is selected (when its folder is the one shown)
        }
        else
        {
            // Cancel: the file goes to the Recycle Bin again (nothing of the user's was in it).
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) { LogFiles.AppendError($"New file from clipboard: could not recycle {path}: {ex.Message}"); }
            VM.RefreshFolder(folder);
        }
    }

    /// <summary>
    /// The folder is protected (Program Files ...): the name is asked for first (nothing exists yet, so Cancel leaves nothing behind and
    /// there is only one permission prompt), then the elevated helper writes the clipboard's content under that name.
    /// </summary>
    private async Task NewFileFromClipboardAsAdministrator(string folder, string suggestedPath, byte[] content)
    {
        LogFiles.AppendWarning($"Creating \"{suggestedPath}\" failed: access denied (administrator permission is needed)");
        var name = System.IO.Path.GetFileName(suggestedPath);
        string Real(string typed) => ShellExtensions.RestoreExtension(name, typed);

        var shown = ShellExtensions.DisplayName(name);
        var dummy = System.IO.Path.Combine(folder, "\0");   // CheckNewName compares with an existing item: there is none yet
        var dlg = new InputDialog("New file from clipboard", "Enter a name for the new file:", shown,
            typed => FolderTabViewModel.CheckNewName(dummy, Real(typed)),
            keepExtension: shown == name) { Owner = this };
        if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.InputText)) return;

        var path = System.IO.Path.Combine(folder, Real(dlg.InputText).Trim());
        if (!await FolderTabViewModel.CreateFileAsAdministratorAsync(path, content)) return;

        FileUndo.Set(null);   // taking it back would need the administrator too
        VM.RefreshFolder(folder);
        OnSelectPathRequested(path);
    }

    // ── New Text Document ─────────────────────────────────────────────────────

    /// <summary>
    /// Asks for a name (suggested: New Text Document.txt, numbered when taken) and makes an empty text file in <paramref name="folder"/>.
    /// Nothing is made until OK; Cancel makes no file.
    /// </summary>
    private async void NewTextDocument(string folder)
    {
        if (!CanSaveIn(folder)) return;
        if (FolderTabViewModel.IsUnderBookmarks(folder))   // the Bookmarks folder only holds bookmarks
        {
            MessageBox.Show(this, BookmarkPaste.RefusedText, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        const string baseName = "New text document";
        var name = baseName + ".txt";
        for (int n = 2; System.IO.File.Exists(System.IO.Path.Combine(folder, name)) || System.IO.Directory.Exists(System.IO.Path.Combine(folder, name)); n++)
            name = $"{baseName} ({n}).txt";

        string Real(string typed) => ShellExtensions.RestoreExtension(name, typed);   // a hidden extension is put back, as in Rename

        var shown = ShellExtensions.DisplayName(name);
        var dummy = System.IO.Path.Combine(folder, "\0");   // CheckNewName compares with an existing item: there is none yet
        var dlg = new InputDialog("New text document", "Enter a name for the new file:", shown,
            typed => FolderTabViewModel.CheckNewName(dummy, Real(typed)),
            keepExtension: shown == name) { Owner = this };
        if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.InputText)) return;

        var path = System.IO.Path.Combine(folder, Real(dlg.InputText).Trim());
        bool usedAdministrator = false;
        try
        {
            using (new System.IO.FileStream(path, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write, System.IO.FileShare.None)) { }
        }
        catch (UnauthorizedAccessException ex)
        {
            // A protected folder (Program Files ...): the elevated helper makes it.
            LogFiles.AppendWarning($"Creating \"{path}\" failed: {ex.Message} (administrator permission is needed)");
            if (!await FolderTabViewModel.CreateAsAdministratorAsync(path, isDirectory: false)) return;
            usedAdministrator = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot create the file: {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        FileUndo.Set(usedAdministrator ? null : CreatedUndo.ForNewFile(path));   // Undo removes it again while it is still empty
        VM.RefreshFolder(folder);
        OnSelectPathRequested(path);   // the new file is selected (when its folder is the one shown)
    }

    private void CtxNewTextDocument_Click(object sender, RoutedEventArgs e) => NewTextDocument(ListMenuFolder());

    private void TreeCtxNewTextDocument_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) NewTextDocument(_treeMenuNode.FullPath);
    }

    private void CtxNewFileFromClipboard_Click(object sender, RoutedEventArgs e) => NewFileFromClipboard(ListMenuFolder());

    private void TreeCtxNewFileFromClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null) NewFileFromClipboard(_treeMenuNode.FullPath);
    }

    // ── Rename dialog ─────────────────────────────────────────────────────────

    /// <summary>Asks for a new name. The title says what it is for: a new folder (just made, with a default name), a folder or a file.</summary>
    private void ShowRenameDialog(FileItemViewModel item, bool isNew = false)
    {
        var (title, prompt) = isNew        ? ("New folder",    "Enter a name for the new folder:")
                            : item.IsDirectory ? ("Rename folder", "Enter new name:")
                            :                    ("Rename file",   "Enter new name:");
        // A file whose extension is not shown is renamed without it: the extension is put back (as Explorer does).
        string Real(string typed) => item.IsDirectory ? typed : ShellExtensions.RestoreExtension(item.Name, typed);
        // Smart name: only for a music or video file on the disk (not new, not in an archive), and only when it has a better name.
        var smartApplies = !isNew && !item.IsDirectory && !item.IsInArchive && SmartName.Applies(item.Name);
        var smart = smartApplies ? ShellExtensions.DisplayName(SmartName.Suggest(item.FullPath) ?? item.Name) : null;   // no better name: the present one; without a hidden extension, as the box
        var dlg = new InputDialog(title, prompt, item.DisplayName,
            name => FolderTabViewModel.CheckNewName(item.FullPath, Real(name)),
            caseButtons: !isNew, keepExtension: !item.IsDirectory && item.DisplayName == item.Name, smartName: smart, smartApplies: smartApplies, currentName: isNew ? null : item.Name) { Owner = this };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.InputText))
        {
            VM.RenameItem(item, Real(dlg.InputText));

            // A video renamed with Use Smart Name: offer to move it to its place in the Videos folder (if the setting is on).
            if (dlg.SmartNameChecked && !item.IsDirectory)
            {
                var newPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(item.FullPath)!, Real(dlg.InputText).Trim());
                bool samePath = string.Equals(newPath, item.FullPath, StringComparison.OrdinalIgnoreCase);   // already named so: just the move
                if (System.IO.File.Exists(newPath) && (samePath || !System.IO.File.Exists(item.FullPath)))   // the rename did happen
                {
                    // The ordinary Move/Copy to Folder box, with the suggested folder filled in and Move chosen.
                    var suggested = VM.SmartMoveSuggestion(newPath);
                    // The rename just asked whether the files that belong to the video follow; the move does not ask that again.
                    if (suggested != null) MoveCopyTo(new List<string> { newPath }, inArchive: false, suggestedFolder: suggested, relatedAlreadyAsked: true);
                }
            }
        }
        else if (isNew)
            VM.ActiveTab.FolderCreationCanceled = true;   // Cancel: the new folder is removed again if it is still empty
    }
}
