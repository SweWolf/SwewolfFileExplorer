using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using SwewolfFileExplorer.Commands;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.ViewModels;

/// <summary>
/// The window's view model: the list of tabs and the active one. What the window binds to
/// (CurrentPath, CurrentItems, TreeItems, the commands, ...) is the active tab's.
/// </summary>
public class MainViewModel : INotifyPropertyChanged
{
    private readonly SharedState _shared = new();

    /// <summary>What all tabs share (tree sort orders, hidden folders shown in the tree).</summary>
    public SharedState Shared => _shared;
    private FolderTabViewModel _activeTab;

    public ObservableCollection<FolderTabViewModel> Tabs { get; } = new();

    /// <summary>Remembers the open tabs all the time, when a session is started or opened.</summary>
    public SessionRecorder Session { get; }

    public MainViewModel()
    {
        _fullTree = _shared.Settings.StartWithFullTree;   // the switch above the tree starts as Tools > Settings says
        // The icons start at the size that goes with the saved font sizes, before any tab makes its first icon.
        IconHelper.ListIconSize = IconHelper.IconSizeForFont(_shared.Settings.ListFontSize);
        IconHelper.TreeIconSize = IconHelper.IconSizeForFont(_shared.Settings.TreeFontSize);

        UserRefreshCommand = new RelayCommand(_ => UserRefresh());
        Session = new SessionRecorder(this);
        Tabs.CollectionChanged += (_, _) => Session.TouchStructure();

        _activeTab = AddTab(null);   // starts on This PC
        _activeTab.SetActive(true);

        // A new tab starts on the default node, This PC (a setting for that may come later), not in the folder of the active tab.
        NewTabCommand      = new RelayCommand(_ => OpenNewTab("", activate: true));
        NewWindowCommand   = new RelayCommand(_ => OpenNewWindow());
        CloseTabCommand    = new RelayCommand(p => CloseTab(p as FolderTabViewModel ?? ActiveTab));
        NextTabCommand     = new RelayCommand(_ => SwitchTab(+1), _ => Tabs.Count > 1);
        PreviousTabCommand = new RelayCommand(_ => SwitchTab(-1), _ => Tabs.Count > 1);
        ReopenTabCommand   = new RelayCommand(_ => ReopenTab(),   _ => _closedTabs.Count > 0);
        ToggleTreeCommand  = new RelayCommand(_ => ShowTree = !ShowTree);
        HideFolderPictureCommand = new RelayCommand(_ => ShowFolderPicture = false);
        ShowFolderPictureCommand = new RelayCommand(_ => ShowFolderPicture = true);

        // Undo of the last file operation: one slot for the whole program (Helpers/FileUndo.cs). Ctrl+Z and the button next to "File 3/4".
        UndoCommand = new RelayCommand(_ => _ = ActiveTab.RunUndoAsync(), _ => FileUndo.Current != null && !FileUndo.Busy);
        FileUndo.Changed += () =>
        {
            OnPropertyChanged(nameof(HasUndo));
            OnPropertyChanged(nameof(UndoText));
            OnPropertyChanged(nameof(UndoTip));
            UndoCommand.RaiseCanExecuteChanged();
        };

        FolderTabViewModel.DrivesRefreshRequested += SyncDrivesNow;
        StartDriveWatch();
    }

    // ── Drives that come and go (USB sticks, VeraCrypt volumes ...) ──────────

    private System.Windows.Threading.DispatcherTimer? _driveTimer;
    private string _driveLetters = string.Join("", Directory.GetLogicalDrives());
    private int _driveRetries;
    private bool _driveReading;

    /// <summary>
    /// Looks every 2 seconds at the list of drive letters (a cheap call that touches no disk); when it changed, and for a few rounds after
    /// that while a drive is not ready yet (a volume still being mounted), the drives are read in the background and every tab's This PC
    /// is brought in line. F5 and the window coming to the front do it at once.
    /// </summary>
    private void StartDriveWatch()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        _driveTimer = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromSeconds(2), System.Windows.Threading.DispatcherPriority.Background,
                                                                   (_, _) => DriveTimerTick(), dispatcher);
        _driveTimer.Start();
    }

    private void DriveTimerTick()
    {
        string letters;
        try { letters = string.Join("", Directory.GetLogicalDrives()); } catch { return; }
        if (letters != _driveLetters) { _driveLetters = letters; _driveRetries = 6; SyncDrivesNow(); }
        else if (_driveRetries > 0) { _driveRetries--; SyncDrivesNow(); }
    }

    /// <summary>Reads the drives in the background and brings the This PC node of every tab in line with them.</summary>
    public void SyncDrivesNow()
    {
        if (_driveReading) return;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        _driveReading = true;

        _ = Task.Run(() =>
        {
            (List<FolderTabViewModel.DriveEntry> Drives, bool AnyNotReady) read;
            try { read = FolderTabViewModel.ReadDrives(); }
            catch { dispatcher.InvokeAsync(() => _driveReading = false); return; }

            dispatcher.InvokeAsync(() =>
            {
                _driveReading = false;
                foreach (var tab in Tabs) tab.SyncDrives(read.Drives);
                if (!read.AnyNotReady) _driveRetries = 0;   // everything is ready: nothing to wait for
            });
        });
    }

    public RelayCommand HideFolderPictureCommand { get; }
    public RelayCommand ShowFolderPictureCommand { get; }

    /// <summary>The picture of the folder under the tree is shown (saved in the settings; the "x" on it hides it).</summary>
    public bool ShowFolderPicture
    {
        get => _shared.Settings.ShowFolderPicture;
        set
        {
            if (_shared.Settings.ShowFolderPicture == value) return;
            _shared.Settings.ShowFolderPicture = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowFolderInfoRow));
        }
    }

    /// <summary>The line under the tree with the status: there while it has a text, and while the picture is hidden (the button that brings it back is in it).</summary>
    public bool ShowFolderInfoRow => !string.IsNullOrEmpty(FolderStatusLine) || !ShowFolderPicture;

    /// <summary>"Status: Unread / Partly Read / Read", or "Empty Folder".</summary>
    public string FolderStatusLine => _activeTab.FolderStatusLine;

    /// <summary>This PC is shown: the window shows the drives list (its own grid) instead of the file list.</summary>
    public bool IsThisPcShown => _activeTab.IsThisPcShown;
    public ObservableCollection<DriveRow> DriveRows => _activeTab.DriveRows;

    /// <summary>The panel under the info line is shown (saved in the settings; the "x" at its far right hides it, a button at the right end of the info line shows it again).</summary>
    public bool ShowInfoPanel
    {
        get => _shared.Settings.ShowInfoPanel;
        set
        {
            if (_shared.Settings.ShowInfoPanel == value) return;
            _shared.Settings.ShowInfoPanel = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
        }
    }

    public RelayCommand ToggleTreeCommand { get; }

    // ── Tabs ─────────────────────────────────────────────────────────────────

    public RelayCommand NewTabCommand      { get; }
    public RelayCommand NewWindowCommand   { get; }

    /// <summary>Ctrl+N: always a new window of the program, whatever "When the Program Is Started Again" says.
    /// The new process is told so through SWEWOLF_START_AGAIN=0 (no hand-over to a running window).</summary>
    private static void OpenNewWindow() => StartNewWindow(null);

    /// <summary>Starts a new process of the program (never handed over to a running window); <paramref name="moveTabFile"/> is a tab for it to show.</summary>
    private static bool StartNewWindow(string? moveTabFile)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) ?? "" };
            psi.Environment["SWEWOLF_START_AGAIN"] = "0";
            if (moveTabFile != null) { psi.ArgumentList.Add(MovedTab.Switch); psi.ArgumentList.Add(moveTabFile); }
            return System.Diagnostics.Process.Start(psi) != null;
        }
        catch (Exception ex) { LogFiles.AppendError("Could not open a new window: " + ex.Message); return false; }
    }

    /// <summary>
    /// "Move tab to new window": the tab's state (folder, tree root, name, selected file) goes to a new window of the program and the tab is
    /// closed here. The tab is closed first (a playlist with unsaved changes asks, and Cancel stops everything); if the new window cannot be
    /// started the tab is brought back. Not the only tab of the window (the window would be empty), not a search.
    /// </summary>
    public void MoveTabToNewWindow(FolderTabViewModel tab)
    {
        if (Tabs.Count < 2 || tab.InSearch || !Tabs.Contains(tab)) return;

        var state = tab.CaptureState();
        CloseTab(tab);
        if (Tabs.Contains(tab)) return;   // the user canceled the question about a playlist

        var file = MovedTab.Write(state);
        if (file != null && StartNewWindow(file)) return;

        if (file != null) { try { File.Delete(file); } catch { } }
        ReopenTabCommand.Execute(null);   // not moved: the tab comes back where it was
        MessageBox.Show("The new window could not be opened, so the tab stays in this window.", AppInfo.Name, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
    }
    public RelayCommand CloseTabCommand    { get; }
    public RelayCommand NextTabCommand     { get; }
    public RelayCommand PreviousTabCommand { get; }
    public RelayCommand ReopenTabCommand   { get; }

    // Closed tabs are kept whole (history, sort, tree), most recent last, so Ctrl+Shift+T can bring one back.
    private const int MaxClosedTabs = 20;
    private readonly List<(FolderTabViewModel Tab, int Index)> _closedTabs = new();

    /// <summary>Raised just before and after another tab becomes the active one.</summary>
    public event Action? ActiveTabChanging;
    public event Action? ActiveTabChanged;

    /// <summary>Raised when the last tab is closed: the window closes with it, as in Explorer.</summary>
    public event Action? LastTabClosed;

    public FolderTabViewModel ActiveTab
    {
        get => _activeTab;
        set
        {
            if (value == null || value == _activeTab) return;

            ActiveTabChanging?.Invoke();
            _activeTab.RememberSelectionForLeaving();   // the list is shared: its selection is gone once the other tab's items are shown
            _activeTab.SetActive(false);   // the folder of the tab we leave is no longer watched
            _activeTab = value;
            _activeTab.LoadIfDeferred();   // a tab restored from a workspace or session is filled the first time it is shown

            // Every binding (address bar, list, tree, commands) now reads the new tab.
            OnPropertyChanged(string.Empty);
            _activeTab.RaiseAllCanExecuteChanged();
            ActiveTabChanged?.Invoke();

            _activeTab.SetActive(true);           // watches its folder and brings its list up to date
            _activeTab.RestoreSelectionWhenShown();   // what was selected here when the tab was left
            _activeTab.RaisePendingSelection();   // a tab restored from a workspace or session selects its file now
            Session.TouchStructure();             // which tab is active is saved too
        }
    }

    private FolderTabViewModel AddTab(string? path)
    {
        var tab = new FolderTabViewModel(_shared, path);
        tab.HideParents = !_fullTree;
        tab.PropertyChanged += (s, e) =>
        {
            // Only what the active tab shows is of interest to the window.
            if (s == _activeTab) OnPropertyChanged(e.PropertyName);
            if (s == _activeTab && e.PropertyName == nameof(FolderTabViewModel.FolderStatusLine)) OnPropertyChanged(nameof(ShowFolderInfoRow));

            // A session follows every tab: the folder it shows (the title changes when a navigation succeeded) and its root.
            if (e.PropertyName is nameof(FolderTabViewModel.Title) or nameof(FolderTabViewModel.CustomTitle) or nameof(FolderTabViewModel.TabColor) or nameof(FolderTabViewModel.HasTreeRoot))
                Session.TouchStructure();
        };
        tab.SelectionRemembered += Session.TouchSelection;
        tab.SortChanged    += () => { if (tab == _activeTab) SortChanged?.Invoke(); };
        tab.FolderCreated  += item => { if (tab == _activeTab) FolderCreated?.Invoke(item); };
        tab.TagsLoaded += () => { if (tab == _activeTab) TagsLoaded?.Invoke(); };
        tab.ItemsChangedInPlace += () => { if (tab == _activeTab) ItemsChangedInPlace?.Invoke(); };
        tab.ItemsAdded += added => { if (tab == _activeTab) ItemsAdded?.Invoke(added); };
        tab.SelectPathRequested += path => { if (tab == _activeTab) SelectPathRequested?.Invoke(path); };
        tab.ViewOrder = () => ViewOrder?.Invoke() ?? new List<FileItemViewModel>();
        tab.SelectPathsRequested += paths => { if (tab == _activeTab) SelectPathsRequested?.Invoke(paths); };
        tab.SelectionRestoreRequested += paths => { if (tab == _activeTab) SelectionRestoreRequested?.Invoke(paths); };
        tab.ClipboardFileRequested += folder => { if (tab == _activeTab) ClipboardFileRequested?.Invoke(folder); };
        tab.BookmarksPasteRequested += folder => { if (tab == _activeTab) BookmarksPasteRequested?.Invoke(folder); };
        tab.RipRequested += (folder, tracks) => RipRequested?.Invoke(folder, tracks);
        // A disc image (.iso) that is not played: a new tab with the image as the root of its tree.
        tab.DiscImageBrowseRequested += path =>
        {
            OpenNewTab(path, activate: true);
            ActiveTab.SetTreeRoot(path);
        };
        tab.AddressPasteRequested += text => { if (tab == _activeTab) AddressPasteRequested?.Invoke(text); };
        tab.TypedFileRequested += path => { if (tab == _activeTab) TypedFileRequested?.Invoke(path); };
        // The tree sort order is shared: the other tabs' trees show the same folder in the same order.
        tab.TreeSortChanged += path => { foreach (var t in Tabs) t.ResortTree(path); };
        // Whether the tree shows the hidden folders of a folder is per tab (a new tab starts with them hidden).
        Tabs.Add(tab);
        return tab;
    }

    /// <summary>Opens <paramref name="path"/> in a new tab, furthest to the right (as browsers do; a setting may come later).</summary>
    public void OpenNewTab(string path, bool activate)
    {
        var tab = AddTab(string.IsNullOrWhiteSpace(path) ? null : path);   // no folder: a tab on This PC; AddTab puts it last
        if (activate) ActiveTab = tab;

        NextTabCommand.RaiseCanExecuteChanged();
        PreviousTabCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Starts a search in a new tab (the results stream in; the rest of the program stays free).</summary>
    public void OpenSearchTab(SwewolfFileExplorer.Helpers.SearchCriteria criteria)
    {
        OpenNewTab("", activate: true);
        ActiveTab.StartSearch(criteria);
    }

    /// <summary>Stops the walk of the search in the active tab (its results stay).</summary>
    public void CancelSearch() => _activeTab.CancelSearch();

    // ── Workspaces and sessions ──────────────────────────────────────────────

    /// <summary>
    /// True if the user has been clicking around: more than one tab, or a tab that was navigated or has a tree root.
    /// Then opening a workspace asks whether to close the tabs first; just after the start it does not ask.
    /// </summary>
    public bool HasUserActivity => Tabs.Count > 1 || Tabs.Any(t => t.HasHistory || t.HasTreeRoot);

    /// <summary>The open tabs as a workspace or session file saves them.</summary>
    public TabSetFile CaptureState() => new()
    {
        Tabs      = Tabs.Select(t => t.CaptureState()).ToList(),
        ActiveTab = Math.Max(0, Tabs.IndexOf(_activeTab)),
    };

    /// <summary>
    /// Opens the tabs of a workspace or session. With <paramref name="replace"/> the tabs that were open are closed
    /// (after the new ones are there, so the window never closes with its last tab); otherwise the new ones are added.
    /// A folder that is not there now gets a tab that says "currently unavailable".
    /// </summary>
    public void RestoreTabs(TabSetFile data, bool replace)
    {
        if (data.Tabs.Count == 0) return;

        var old   = Tabs.ToList();
        var added = new List<FolderTabViewModel>();
        int activeIndex = Math.Clamp(data.ActiveTab, 0, data.Tabs.Count - 1);
        for (int i = 0; i < data.Tabs.Count; i++)
        {
            var tab = AddTab(null);
            tab.Restore(data.Tabs[i], deferLoad: i != activeIndex);   // only the tab on screen is filled now; the others when first shown
            added.Add(tab);
        }

        ActiveTab = added[Math.Clamp(data.ActiveTab, 0, added.Count - 1)];
        if (replace)
        {
            foreach (var tab in old) Tabs.Remove(tab);
            _closedTabs.Clear();   // Ctrl+Shift+T brings back tabs of the old set: not what the user wants now
            ReopenTabCommand.RaiseCanExecuteChanged();
        }

        NextTabCommand.RaiseCanExecuteChanged();
        PreviousTabCommand.RaiseCanExecuteChanged();
    }

    private void CloseTab(FolderTabViewModel tab)
    {
        if (!tab.ConfirmLeavePlaylist()) return;   // a playlist with changes that are not saved
        if (Tabs.Count == 1)
        {
            LastTabClosed?.Invoke();
            return;
        }

        int index = Tabs.IndexOf(tab);
        if (index < 0) return;

        if (tab == _activeTab)
            ActiveTab = Tabs[index < Tabs.Count - 1 ? index + 1 : index - 1];

        Tabs.Remove(tab);
        tab.CancelSearch();   // a search that is still walking folders stops with its tab

        _closedTabs.Add((tab, index));
        if (_closedTabs.Count > MaxClosedTabs) _closedTabs.RemoveAt(0);

        NextTabCommand.RaiseCanExecuteChanged();
        PreviousTabCommand.RaiseCanExecuteChanged();
        ReopenTabCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Closes every tab except <paramref name="keep"/>, which becomes the active one (the tab's right-click menu).</summary>
    public void CloseOtherTabs(FolderTabViewModel keep) => CloseTabs(Tabs.Where(t => t != keep).ToList(), keep);

    /// <summary>Closes the tabs to the left of <paramref name="from"/>.</summary>
    public void CloseTabsToTheLeft(FolderTabViewModel from)
    {
        int i = Tabs.IndexOf(from);
        if (i > 0) CloseTabs(Tabs.Take(i).ToList(), from);
    }

    /// <summary>Closes the tabs to the right of <paramref name="from"/>.</summary>
    public void CloseTabsToTheRight(FolderTabViewModel from)
    {
        int i = Tabs.IndexOf(from);
        if (i >= 0 && i < Tabs.Count - 1) CloseTabs(Tabs.Skip(i + 1).ToList(), from);
    }

    // The tab that stays is made active when the active one is among those closed. The tabs go from the right, one by one, as if closed
    // by hand (Ctrl+Shift+T brings them back, the last closed first); a playlist with unsaved changes asks, and Cancel there stops the rest.
    private void CloseTabs(List<FolderTabViewModel> toClose, FolderTabViewModel stays)
    {
        if (toClose.Contains(_activeTab)) ActiveTab = stays;
        for (int i = toClose.Count - 1; i >= 0; i--)
        {
            CloseTab(toClose[i]);
            if (Tabs.Contains(toClose[i])) break;   // the user canceled the question about a playlist
        }
    }

    /// <summary>A new tab next to <paramref name="source"/> that shows the same folder (with its tree root and name), made active.</summary>
    public void DuplicateTab(FolderTabViewModel source)
    {
        int index = Tabs.IndexOf(source);
        if (index < 0) return;

        var copy = AddTab(null);
        copy.Restore(source.CaptureState());
        Tabs.Move(Tabs.IndexOf(copy), index + 1);
        ActiveTab = copy;

        NextTabCommand.RaiseCanExecuteChanged();
        PreviousTabCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Brings back the most recently closed tab, where it was, and makes it active.</summary>
    private void ReopenTab()
    {
        if (_closedTabs.Count == 0) return;

        var (tab, index) = _closedTabs[^1];
        _closedTabs.RemoveAt(_closedTabs.Count - 1);

        Tabs.Insert(Math.Min(index, Tabs.Count), tab);
        tab.RefreshCommand.Execute(null);   // the folder may have changed while the tab was closed
        ActiveTab = tab;

        NextTabCommand.RaiseCanExecuteChanged();
        PreviousTabCommand.RaiseCanExecuteChanged();
        ReopenTabCommand.RaiseCanExecuteChanged();
    }

    private void SwitchTab(int delta)
    {
        int i = (Tabs.IndexOf(_activeTab) + delta + Tabs.Count) % Tabs.Count;
        ActiveTab = Tabs[i];
    }

    // ── What the window binds to: the active tab ─────────────────────────────

    public string CurrentPath
    {
        get => _activeTab.CurrentPath;
        set => _activeTab.CurrentPath = value;
    }

    /// <summary>The text of the address bar (what is typed there); <see cref="CurrentPath"/> is the folder shown.</summary>
    public string AddressText
    {
        get => _activeTab.AddressText;
        set => _activeTab.AddressText = value;
    }

    public string StatusText => _activeTab.StatusText;
    public bool StatusIsError => _activeTab.StatusIsError;

    public ObservableCollection<FileItemViewModel> CurrentItems => _activeTab.CurrentItems;
    public ObservableCollection<TreeItemViewModel>  TreeItems    => _activeTab.TreeItems;

    public RelayCommand BackCommand            => _activeTab.BackCommand;
    public RelayCommand ForwardCommand         => _activeTab.ForwardCommand;
    public RelayCommand UpCommand              => _activeTab.UpCommand;
    public RelayCommand RefreshCommand         => _activeTab.RefreshCommand;
    public string BackTip                      => _activeTab.BackTip;
    public string ForwardTip                   => _activeTab.ForwardTip;
    public string UpTip                        => _activeTab.UpTip;
    public string RefreshTip                   => _activeTab.RefreshTip;
    public RelayCommand NavigateCommand        => _activeTab.NavigateCommand;
    public RelayCommand DeleteCommand          => _activeTab.DeleteCommand;
    public RelayCommand PermanentDeleteCommand => _activeTab.PermanentDeleteCommand;
    public RelayCommand NewFolderCommand       => _activeTab.NewFolderCommand;
    public RelayCommand CopyCommand            => _activeTab.CopyCommand;
    public RelayCommand CutCommand             => _activeTab.CutCommand;
    public RelayCommand PasteCommand           => _activeTab.PasteCommand;
    public RelayCommand PasteKeyCommand        => _activeTab.PasteKeyCommand;
    public bool HasFolder                      => _activeTab.HasFolder;
    public void PasteFromKeyboard(string? destination) => _activeTab.PasteFromKeyboard(destination);
    public RelayCommand ToggleHiddenCommand    => _activeTab.ToggleHiddenCommand;
    public RelayCommand CopyPathCommand        => _activeTab.CopyPathCommand;

    /// <summary>The folder shown is a packed file or in one: read-only.</summary>
    public bool   InArchive      => _activeTab.InArchive;

    /// <summary>The folder shown is an M3U playlist.</summary>
    public bool   InPlaylist     => _activeTab.InPlaylist;
    public bool   InSearch       => _activeTab.InSearch;          // the list holds search results
    public bool   SearchRunning  => _activeTab.SearchRunning;
    public string SearchStatus   => _activeTab.SearchStatus;

    /// <summary>The playlist shown has changes that are not saved.</summary>
    public bool   PlaylistDirty  => _activeTab.PlaylistDirty;

    public bool   HasHiddenItems => _activeTab.HasHiddenItems;
    public string HiddenText     => _activeTab.HiddenText;
    public bool   HasPackedItems   => _activeTab.HasPackedItems;
    public bool   HasPlaylistItems => _activeTab.HasPlaylistItems;
    public string PackedText       => _activeTab.PackedText;
    public string PlaylistText     => _activeTab.PlaylistText;
    public RelayCommand TogglePackedCommand    => _activeTab.TogglePackedCommand;
    public RelayCommand TogglePlaylistsCommand => _activeTab.TogglePlaylistsCommand;
    // Undo of the last file operation: one slot for the whole program (Helpers/FileUndo.cs), not one per tab.
    public bool   HasUndo  => FileUndo.Current != null;
    public string UndoText => FileUndo.Current?.Text ?? "";
    public string UndoTip  => FileUndo.Current?.Tip ?? "";
    public RelayCommand UndoCommand { get; }

    public System.Windows.Media.ImageSource? FolderPicture => _activeTab.FolderPicture;
    public bool   HasFolderPicture => _activeTab.HasFolderPicture;
    public string? GetFolderPictureFile() => _activeTab.GetFolderPictureFile();

    // The root of the tree of this tab (not remembered)
    public bool    HasTreeRoot  => _activeTab.HasTreeRoot;
    public string? TreeRootPath => _activeTab.RootPath;
    public bool SetTreeRoot(string? path) => _activeTab.SetTreeRoot(path);
    public void ResetTreeRoot()           => _activeTab.ResetTreeRoot();

    public RelayCommand ToggleTreeHiddenCommand => _activeTab.ToggleTreeHiddenCommand;
    public bool   HasTreeInfo          => _activeTab.HasTreeInfo;
    public string TreeCountsText       => _activeTab.TreeCountsText;
    public bool   HasTreeHiddenFolders => _activeTab.HasTreeHiddenFolders;
    public string TreeHiddenText       => _activeTab.TreeHiddenText;

    public void ReloadTags(IEnumerable<FileItemViewModel> items) => _activeTab.ReloadTags(items);

    // Rating and expectation (the library)
    public bool HasFolderMarks          => _activeTab.HasFolderMarks;
    public string FolderRatingText      => _activeTab.FolderRatingText;
    public string FolderExpectationText => _activeTab.FolderExpectationText;
    public SwewolfFileExplorer.Helpers.LibraryStore.Marks GetMarks(string path) => _activeTab.GetMarks(path);
    public void SetRating(IReadOnlyCollection<string> paths, int? value)         => _activeTab.SetRating(paths, value);
    public void SetExpectation(IReadOnlyCollection<string> paths, double? value) => _activeTab.SetExpectation(paths, value);

    public void RefreshFolderPicture() => _activeTab.RefreshFolderPicture();

    // Tags of the folder (its desktop.ini, read only)
    public string FolderTagsText       => _activeTab.FolderTagsText;
    public bool HasFolderTags          => _activeTab.HasFolderTags;

    // Read / unread (the library)
    public string FolderStatusText     => _activeTab.FolderStatusText;
    public void RefreshReadState()     => _activeTab.RefreshReadState();
    public void MarkRead(IEnumerable<FileItemViewModel> items, bool read) => _activeTab.MarkRead(items, read);
    public void MarkPathRead(string path)                                 => _activeTab.MarkPathRead(path);
    public void MarkFolderTree(string folder, bool read)                  => _activeTab.MarkFolderTree(folder, read);

    public SortColumn SortColumn    => _activeTab.SortColumn;
    public bool       SortAscending => _activeTab.SortAscending;

    /// <summary>The "Sort By" choice of the tree header: 0 Name, 1 Date Created, 2 Date Modified.</summary>
    public int TreeSortIndex
    {
        get => _activeTab.TreeSortIndex;
        set => _activeTab.TreeSortIndex = value;
    }

    /// <summary>The direction of the tree sort: 0 ascending, 1 descending.</summary>
    public int TreeSortDirectionIndex
    {
        get => _activeTab.TreeSortDirectionIndex;
        set => _activeTab.TreeSortDirectionIndex = value;
    }

    private bool _fullTree = true;

    /// <summary>
    /// The switch above the tree. On (pressed): the full tree, as always. Off: "hide parents" mode, where the tree starts at the folder you opened
    /// (Bookmarks and Quick Access stay). Applies to every tab; not saved (Tools > Settings > Folder tree says how it starts).
    /// </summary>
    public bool FullTree
    {
        get => _fullTree;
        set
        {
            if (_fullTree == value) return;
            _fullTree = value;
            foreach (var tab in Tabs) tab.HideParents = !value;
            OnPropertyChanged();
        }
    }

    private bool _showTree = true;

    /// <summary>Whether the navigation tree pane is shown (the "x" in its header hides it, F8 toggles it).</summary>
    public bool ShowTree
    {
        get => _showTree;
        set
        {
            if (_showTree == value) return;
            _showTree = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Show folders in the file list. Changing it reloads the lists of all tabs and is remembered.</summary>
    public bool ShowFolders
    {
        get => _shared.ShowFolders;
        set
        {
            if (_shared.ShowFolders == value) return;
            _shared.ShowFolders = value;
            AppSettingsStore.Save(_shared.Settings);

            foreach (var tab in Tabs) tab.Refresh();
            OnPropertyChanged();
        }
    }

    /// <summary>The right-click menu of the Folders button changed what the list leaves out: every tab reads its folder again.</summary>
    public void FolderListSettingChanged()
    {
        foreach (var tab in Tabs) tab.Refresh();
    }

    /// <summary>
    /// Show the extensions of known file types (.txt, .jpg ...) in the Name column: the toolbar's ".ext" button. The opposite of
    /// <see cref="AppSettings.HideKnownExtensions"/> (Windows' "Hide extensions for known file types"). Remembered; every tab follows at once.
    /// </summary>
    public bool ShowExtensions
    {
        get => !_shared.Settings.HideKnownExtensions;
        set
        {
            if (_shared.Settings.HideKnownExtensions == !value) return;
            _shared.Settings.HideKnownExtensions = !value;
            AppSettingsStore.Save(_shared.Settings);
            ExtensionSettingChanged();
        }
    }

    /// <summary>
    /// F5 and the Refresh button (not every refresh the program does by itself): the user's FileTypes.json is looked at first, and if it was
    /// edited the names and icons of every tab and the tree follow, then the folder is read again.
    /// </summary>
    public RelayCommand UserRefreshCommand { get; }

    private void UserRefresh()
    {
        if (ActiveTab.InSearch) { ActiveTab.RerunSearch(); return; }   // a search tab: F5 runs the same search again
        FileUndo.Clear();  // the user looks at the folder again: the Undo of the last file operation is over
        ThumbnailService.InvalidateFolder(CurrentPath, ActiveTab.CurrentItems);   // F5 also makes the tiles' pictures again
        if (FileTypeOverrides.ReloadIfChanged())
        {
            foreach (var tab in Tabs)
                foreach (var item in tab.CurrentItems)
                    if (!item.IsDirectory) item.TypeName = IconHelper.GetTypeNameForName(item.Name);
            FileTypeIconsChanged();
        }
        RefreshCommand.Execute(null);
    }

    /// <summary>The file type definitions changed (Settings): every item of every tab and every tree node gets its icon again.</summary>
    public void FileTypeIconsChanged()
    {
        foreach (var tab in Tabs)
        {
            foreach (var item in tab.CurrentItems) item.LoadIconAsync();
            tab.RefreshTreeIcons(IconHelper.TreeIconSize);
        }
    }

    /// <summary>Settings > Tracking data changed (or a drive now keeps its data elsewhere): every tab works out again which folders show unread files in the unread font.</summary>
    public void UnreadStyleRuleChanged()
    {
        foreach (var tab in Tabs) tab.ApplyUnreadStyleRule();
    }

    /// <summary>The names the lists show are worked out again in every tab (also after Settings changed the setting), and the button follows.</summary>
    public void ExtensionSettingChanged()
    {
        foreach (var tab in Tabs)
            foreach (var item in tab.CurrentItems)
            {
                item.RefreshDisplayName();
                if (!item.IsDirectory) item.TypeName = IconHelper.GetTypeNameForName(item.Name);   // the "registered type names" setting may have changed
            }
        foreach (var tab in Tabs) TreeItemViewModel.RelabelAll(tab.TreeItems);   // the tree's packed files and playlists follow the extension settings too
        OnPropertyChanged(nameof(ShowExtensions));
        DisplayNamesChanged?.Invoke();
    }

    /// <summary>The names shown in the Name column changed (extensions shown or hidden): the window filters and fits the columns again.</summary>
    public event Action? DisplayNamesChanged;

    /// <summary>The list shows icons (thumbnails) instead of the Details columns: the toolbar's Icons button. Remembered.</summary>
    public bool IsIconView
    {
        get => _shared.Settings.IconView;
        set
        {
            if (_shared.Settings.IconView == value) return;
            _shared.Settings.IconView = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
        }
    }

    /// <summary>The size of a thumbnail in the Icons view (device-independent pixels, 48 to 256). Remembered.</summary>
    public int IconViewSize
    {
        get => _shared.Settings.IconViewSize;
        set
        {
            value = Math.Max(AppSettings.MinIconViewSize, Math.Min(AppSettings.MaxIconViewSize, value));
            if (_shared.Settings.IconViewSize == value) return;
            _shared.Settings.IconViewSize = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconCellWidth));
            OnPropertyChanged(nameof(IconCellHeight));
        }
    }

    /// <summary>A tile of the Icons view: the picture with a margin, and room for two lines of the name (they follow the list's font size).</summary>
    public double IconCellWidth => IconViewSize + 28;
    public double IconCellHeight => IconViewSize + 18 + (ShowIconNames ? 2 * ListFontSize * 1.4 : 0);

    /// <summary>The Icons view shows the file name under each picture. Remembered.</summary>
    public bool ShowIconNames
    {
        get => _shared.Settings.ShowIconNames;
        set
        {
            if (_shared.Settings.ShowIconNames == value) return;
            _shared.Settings.ShowIconNames = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconCellHeight));
        }
    }

    public double ListFontSize
    {
        get => _shared.Settings.ListFontSize;
        set
        {
            value = ClampFontSize(value);
            if (_shared.Settings.ListFontSize == value) return;
            _shared.Settings.ListFontSize = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconCellHeight));

            // The icons follow the font: a new size gives every item of every tab its icon again (the kinds are kept per size, so this is quick).
            int size = IconHelper.IconSizeForFont(value);
            if (size == IconHelper.ListIconSize) return;
            IconHelper.ListIconSize = size;
            OnPropertyChanged(nameof(ListIconSize));
            foreach (var tab in Tabs)
                foreach (var item in tab.CurrentItems)
                    item.LoadIconAsync();
        }
    }

    public double TreeFontSize
    {
        get => _shared.Settings.TreeFontSize;
        set
        {
            value = ClampFontSize(value);
            if (_shared.Settings.TreeFontSize == value) return;
            _shared.Settings.TreeFontSize = value;
            AppSettingsStore.Save(_shared.Settings);
            OnPropertyChanged();

            int size = IconHelper.IconSizeForFont(value);
            if (size == IconHelper.TreeIconSize) return;
            IconHelper.TreeIconSize = size;
            OnPropertyChanged(nameof(TreeIconSize));
            foreach (var tab in Tabs) tab.RefreshTreeIcons(size);
        }
    }

    /// <summary>The size of the icons of the list and of the tree (device-independent pixels): they follow the font sizes.</summary>
    public int ListIconSize => IconHelper.ListIconSize;
    public int TreeIconSize => IconHelper.TreeIconSize;

    /// <summary>The font of the list, the drives list and the tree: the one chosen in Settings, else the theme's own.</summary>
    public System.Windows.Media.FontFamily ContentFontFamily
    {
        get
        {
            var name = AppearanceSafety.Active ? "" : _shared.Settings.FontFamily;
            if (!string.IsNullOrWhiteSpace(name))
            {
                try { return new System.Windows.Media.FontFamily(name); } catch { /* a font that is gone: the usual one */ }
            }
            return System.Windows.Application.Current?.TryFindResource("ContentControlThemeFontFamily") as System.Windows.Media.FontFamily
                   ?? System.Windows.SystemFonts.MessageFontFamily;
        }
    }

    /// <summary>The font was changed in Settings.</summary>
    public void FontFamilyChanged() => OnPropertyChanged(nameof(ContentFontFamily));

    private static double ClampFontSize(double size) => AppSettingsStore.ClampFontSize(size);

    public bool ConsumeProgrammaticTreeSelection(TreeItemViewModel node) =>
        _activeTab.ConsumeProgrammaticTreeSelection(node);

    public void SetSort(SortColumn column, bool ascending) => _activeTab.SetSort(column, ascending);

    /// <summary>Raised when the active tab's sort order changed.</summary>
    public event Action? SortChanged;

    /// <summary>Raised after the active tab created a new folder.</summary>
    public event Action<FileItemViewModel>? FolderCreated;
    public event Action<string>? SelectPathRequested;
    /// <summary>Set by the window: the items of the list as shown (sorted, filtered). Used to pick the item to select after a delete.</summary>
    public Func<List<FileItemViewModel>>? ViewOrder;
    public event Action<List<string>>? SelectPathsRequested;
    public event Action<List<string>>? SelectionRestoreRequested;
    public event Action<string>? ClipboardFileRequested;
    public event Action<string>? BookmarksPasteRequested;
    public event Action<string, List<string>>? RipRequested;
    public event Action<string>? AddressPasteRequested;
    public event Action<string>? TypedFileRequested;

    /// <summary>The tags of the music files in the list have been read.</summary>
    public event Action? TagsLoaded;

    /// <summary>The list was brought in line with the disk in place (a file changed size or date): the window sorts again.</summary>
    public event Action? ItemsChangedInPlace;
    public event Action<IReadOnlyList<FileItemViewModel>>? ItemsAdded;

    /// <summary>Tells whether a column that needs the tags of music files is in use; if so the active tab reads them.</summary>
    public void SetTagColumnsVisible(bool visible)
    {
        _shared.TagColumnsVisible = visible;
        _activeTab.EnsureTags();
    }

    /// <summary>The files on screen are read first by the background reading of lengths and tags.</summary>
    public void PrioritizeTags(IReadOnlyList<FileItemViewModel> visible) => _activeTab.PrioritizeTags(visible);

    public void Navigate(string? path, bool addToHistory = true) => _activeTab.Navigate(path, addToHistory);
    public string? SmartMoveSuggestion(string path)               => _activeTab.SmartMoveSuggestion(path);
    /// <summary>The Bookmarks folder changed (one was added, renamed or removed): every tab's tree reads it again.</summary>
    public void ReloadBookmarks() { foreach (var tab in Tabs) tab.ReloadBookmarks(); }

    /// <summary>Reads the Bookmarks folder again in the tabs where something in it changed since (also from Windows Explorer).</summary>
    public void ReloadBookmarksIfChanged() { foreach (var tab in Tabs) tab.ReloadBookmarksIfChanged(); }

    public void NavigateAsync(string? path)                       => _activeTab.NavigateAsync(path);   // a click in the tree: slow folders are read in the background
    public void ShowNoFolder(string? place = null)                => _activeTab.ShowNoFolder(place);

    /// <summary>
    /// Alt+Home: the active tab goes to the default folder. That is This PC for now (also where a new tab starts); a setting may change it
    /// later, and this is the one place to do it.
    /// </summary>
    public void GoToDefaultFolder() => _activeTab.ShowThisPc();
    public void OpenItem(FileItemViewModel item)                  => _activeTab.OpenItem(item);
    public void RenameItem(FileItemViewModel item, string name)   => _activeTab.RenameItem(item, name);

    // What the right-click menu of the tree does with a folder (the folder need not be the current one).
    public void CopyPathsAsText(IEnumerable<string> paths)        => _activeTab.CopyPathsAsText(paths);
    public void PutFolderOnClipboard(string path, bool cut)       => _activeTab.PutFolderOnClipboard(path, cut);
    public void PasteInto(string path)                            => _activeTab.PasteInto(path);
    /// <summary>Files dropped on the list or tree: copied or moved into <paramref name="folder"/> like a paste.</summary>
    public void DropFiles(string folder, List<string> files, bool move) => _activeTab.PasteInto(folder, files, move);

    /// <summary>The same, for a caller that wants to know what was done (null: nothing).</summary>
    public Task<Helpers.TransferResult?> DropFilesAsync(string folder, List<string> files, bool move, bool relatedAlreadyAsked = false) => _activeTab.PasteIntoAsync(folder, files, move, relatedAlreadyAsked);
    public void DeleteFolder(string path)                         => _activeTab.DeleteFolder(path);
    public void RenameFolder(string path, string name)            => _activeTab.RenameFolder(path, name);
    public void CreateFolderIn(string path)                       => _activeTab.CreateNewFolderIn(path);
    public void SetHiddenAttribute(List<string> paths, bool hide) => _activeTab.SetHiddenAttribute(paths, hide);
    public void RefreshFolder(string path)                        => _activeTab.RefreshFolder(path);
    public void UpdateSelectedItems(List<FileItemViewModel> items) => _activeTab.UpdateSelectedItems(items);

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
