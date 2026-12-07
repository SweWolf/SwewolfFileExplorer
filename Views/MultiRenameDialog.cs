using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.ViewModels;

namespace SwewolfFileExplorer.Views;

/// <summary>What the user chose in the multiple rename window.</summary>
public enum MultiRenameOutcome { Cancel, Rename, Smart }

/// <summary>
/// Rename for several selected files (F2, Rename... and the Rename button with more than one file selected; 2026-12-06, asked by the user).
/// Two patterns, one for the name and one for the extension, as in the single Rename box (see <see cref="RenameMask"/> for the language, and the optional find / replace and letter case under them:
/// <c>*</c> keeps the rest, <c>?</c> keeps one character, anything else is written as it is). Both start as <c>*</c> (nothing changes). A list
/// shows the current and the new name of every file while the user types; OK is only possible when at least one name changes and no name
/// is wrong (not allowed, taken, or given to two files): the whole operation is held back, never half of it. When music or video files are
/// selected a button "Use smart names" closes the window with <see cref="MultiRenameOutcome.Smart"/>, and the caller runs the smart rename
/// (Artist - Title, Title (Year)) of the selection. Built in code. Folders are not renamed here: the caller says how many were left out.
/// </summary>
public sealed class MultiRenameDialog : Window
{
    /// <summary>One line of the list. Plain properties: the rows are made again at every change.</summary>
    internal sealed class Row
    {
        public string Old { get; init; } = "";
        public string New { get; init; } = "";
        public string Note { get; init; } = "";
        public bool Problem { get; init; }
        public bool Unchanged { get; init; }
    }

    private static readonly Brush RedBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE0, 0x5A, 0x5A)));

    private readonly List<FileItemViewModel> _items;
    private readonly int _skippedFolders;
    private readonly bool _folders;   // the items are folders: no extension box
    private readonly Dictionary<string, HashSet<string>> _dirNames = new(StringComparer.OrdinalIgnoreCase);

    private readonly TextBox _nameBox = new() { Text = "*", Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBox _extBox  = new() { Text = "*", Width = 110, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBox _findBox    = new() { Width = 150, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBox _replaceBox = new() { Width = 150, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly CheckBox _matchCase = new() { Content = "Match case", Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _caseBox   = new() { MinWidth = 140, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListView _list   = new() { Margin = new Thickness(0, 12, 0, 0) };
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MinHeight = 20 };
    private readonly Button _ok;
    private readonly GridViewColumn _oldColumn, _newColumn, _noteColumn;

    private List<RenameMask.Entry> _plan = new();

    /// <summary>How the window was closed.</summary>
    public MultiRenameOutcome Outcome { get; private set; } = MultiRenameOutcome.Cancel;

    /// <summary>The files that get a new name (only after <see cref="MultiRenameOutcome.Rename"/>).</summary>
    public List<(FileItemViewModel Item, string NewName)> Renames { get; private set; } = new();

    public MultiRenameDialog(IReadOnlyList<FileItemViewModel> files, int skippedFolders, bool offerSmart, bool folders = false)
    {
        _items = files.ToList();
        _skippedFolders = skippedFolders;
        _folders = folders;

        Title = $"Rename {_items.Count} {(folders ? "folders" : "files")}";
        FontSize = 14;
        Width = 820;
        Height = 690;
        MinWidth = 640;
        MinHeight = 550;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UseLayoutRounding = true;

        var grid = new Grid { Margin = new Thickness(24, 20, 24, 20) };
        for (int i = 0; i < 7; i++)
            grid.RowDefinitions.Add(new RowDefinition { Height = i == 4 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

        var prompt = new TextBlock { Text = "Enter new name:", Margin = new Thickness(0, 0, 0, 6) };
        Grid.SetRow(prompt, 0);
        grid.Children.Add(prompt);

        var maskRow = new Grid();
        maskRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        maskRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        maskRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var dot = new TextBlock { Text = ".", FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 6, 8) };
        Grid.SetColumn(dot, 1);
        Grid.SetColumn(_extBox, 2);
        maskRow.Children.Add(_nameBox);
        if (!folders)
        {
            maskRow.Children.Add(dot);
            maskRow.Children.Add(_extBox);
        }
        Grid.SetRow(maskRow, 1);
        grid.Children.Add(maskRow);
        _nameBox.ToolTip = "The new name without its extension. * keeps the rest of the old name, ? keeps one character, anything else is written as it is.";
        _extBox.ToolTip  = "The new extension, without the dot. * keeps the old one, md gives every file the extension .md. Empty removes the extensions.";
        TextBoxMenu.Attach(_nameBox);
        TextBoxMenu.Attach(_extBox);

        // One short explanation: the patterns would be a puzzle without it.
        var hint = new TextBlock
        {
            Text = "* keeps the rest of the name and ? keeps one character. *_test adds _test at the end, ??? keeps the first three characters." +
                   (folders ? "" : "\nIn the extension box, md gives every file the extension .md, and * keeps the old extensions."),
            Opacity = 0.7,
            FontSize = 12.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
        };
        Grid.SetRow(hint, 2);
        grid.Children.Add(hint);

        // Find and replace in the old name, and the letter case of the new one (both optional).
        var optionsRow = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };   // two rows that never wrap into each other: Replace, then Letter case
        var replaceRow = new StackPanel { Orientation = Orientation.Horizontal };
        var caseRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        optionsRow.Children.Add(replaceRow);
        optionsRow.Children.Add(caseRow);
        TextBlock Label(string t, double left) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(left, 0, 6, 0) };
        replaceRow.Children.Add(Label("Replace", 0));
        replaceRow.Children.Add(_findBox);
        replaceRow.Children.Add(Label("with", 8));
        replaceRow.Children.Add(_replaceBox);
        replaceRow.Children.Add(_matchCase);
        caseRow.Children.Add(Label("Letter case", 0));
        foreach (var c in new[] { "Keep", "UPPER CASE", "lower case", "Proper Case", "Title Case" }) _caseBox.Items.Add(c);
        _caseBox.SelectedIndex = 0;
        caseRow.Children.Add(_caseBox);
        _findBox.ToolTip = "Text to look for in the old names" + (folders ? "" : " (the extension is not searched)") + ". Empty means no replacing. Capitals are ignored unless Match case is checked.";
        _replaceBox.ToolTip = "What to put instead. Empty removes the found text.";
        _caseBox.ToolTip = "Changes the letters of the new names (not the extensions). Proper Case capitalizes every word; Title Case leaves small words such as a, the and of in lower case.";
        TextBoxMenu.Attach(_findBox);
        TextBoxMenu.Attach(_replaceBox);
        Grid.SetRow(optionsRow, 3);
        grid.Children.Add(optionsRow);

        // The list: current name, new name, what is wrong.
        var view = new GridView();
        _oldColumn  = Column("Current name", nameof(Row.Old), 280);
        _newColumn  = Column("New name", nameof(Row.New), 280);
        _noteColumn = Column("", nameof(Row.Note), 220);
        view.Columns.Add(_oldColumn);
        view.Columns.Add(_newColumn);
        view.Columns.Add(_noteColumn);
        _list.View = view;
        var baseStyle = Application.Current?.TryFindResource(GridView.GridViewItemContainerStyleKey) as Style;   // the Fluent rows are 40 px high: our list rows are lower
        var rowStyle = new Style(typeof(ListViewItem), baseStyle);
        rowStyle.Setters.Add(new Setter(MinHeightProperty, 24.0));
        rowStyle.Setters.Add(new Setter(PaddingProperty, new Thickness(4, 1, 4, 1)));
        _list.ItemContainerStyle = rowStyle;
        Grid.SetRow(_list, 4);
        grid.Children.Add(_list);
        _list.SizeChanged += (_, _) => FitColumns();

        Grid.SetRow(_status, 5);
        grid.Children.Add(_status);

        // Buttons: "Use smart names" (only with music or video files selected) on the left, OK and Cancel on the right.
        var buttonRow = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _ok = new Button { Content = "OK", MinWidth = 96, Padding = new Thickness(16, 6, 16, 6), IsDefault = true };
        _ok.SetResourceReference(Control.BorderBrushProperty, SystemColors.AccentColorBrushKey);   // the default button shows it, as in the other dialogs
        _ok.BorderThickness = new Thickness(2);
        var cancel = new Button { Content = "Cancel", MinWidth = 96, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        buttons.Children.Add(_ok);
        buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, Dock.Right);
        buttonRow.Children.Add(buttons);

        if (offerSmart)
        {
            var smart = new Button
            {
                Content = "Use smart names",
                Padding = new Thickness(16, 6, 16, 6),
                HorizontalAlignment = HorizontalAlignment.Left,
                ToolTip = "Gives the music and video files in the selection the names Artist - Title or Title (Year), from their tags and file names. It asks before it renames.",
            };
            smart.Click += (_, _) => { Outcome = MultiRenameOutcome.Smart; DialogResult = true; };
            buttonRow.Children.Add(smart);
        }
        Grid.SetRow(buttonRow, 6);
        grid.Children.Add(buttonRow);
        Content = grid;

        _nameBox.TextChanged += (_, _) => Refresh();
        _extBox.TextChanged  += (_, _) => Refresh();
        _findBox.TextChanged += (_, _) => Refresh();
        _replaceBox.TextChanged += (_, _) => Refresh();
        _matchCase.Click += (_, _) => Refresh();
        _caseBox.SelectionChanged += (_, _) => Refresh();
        _ok.Click += (_, _) => Accept();
        Loaded += (_, _) => { _nameBox.Focus(); _nameBox.SelectAll(); FitColumns(); };
        Refresh();
    }

    /// <summary>Asks; <see cref="Outcome"/> says what the user chose.</summary>
    public static MultiRenameDialog Ask(Window? owner, IReadOnlyList<FileItemViewModel> files, int skippedFolders, bool offerSmart, bool folders = false)
    {
        var dlg = new MultiRenameDialog(files, skippedFolders, offerSmart, folders) { Owner = owner is { IsVisible: true } ? owner : null };
        if (dlg.Owner == null) dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dlg.ShowDialog();
        return dlg;
    }

    private static Brush Frozen(SolidColorBrush brush) { brush.Freeze(); return brush; }

    private static GridViewColumn Column(string header, string path, double width)
    {
        var text = new FrameworkElementFactory(typeof(TextBlock)) { Name = "tb" };
        text.SetBinding(TextBlock.TextProperty, new Binding(path));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        var template = new DataTemplate { VisualTree = text };

        var problem = new DataTrigger { Binding = new Binding(nameof(Row.Problem)), Value = true };
        problem.Setters.Add(new Setter(TextBlock.ForegroundProperty, RedBrush, "tb"));
        template.Triggers.Add(problem);
        var unchanged = new DataTrigger { Binding = new Binding(nameof(Row.Unchanged)), Value = true };
        unchanged.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5, "tb"));
        template.Triggers.Add(unchanged);

        return new GridViewColumn { Header = header, Width = width, CellTemplate = template };
    }

    // The two name columns share what the note column leaves (a GridView has no star widths).
    private void FitColumns()
    {
        double room = _list.ActualWidth - _noteColumn.ActualWidth - SystemParameters.VerticalScrollBarWidth - 12;
        if (room < 200) return;
        _oldColumn.Width = _newColumn.Width = Math.Floor(room / 2);
    }

    // Is the path taken? Each folder is listed once (a slow drive must not be asked at every key).
    private bool Exists(string target)
    {
        var dir = Path.GetDirectoryName(target);
        if (dir == null) return false;
        if (!_dirNames.TryGetValue(dir, out var names))
        {
            names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try { foreach (var entry in Directory.EnumerateFileSystemEntries(dir)) names.Add(Path.GetFileName(entry)); }
            catch { /* unreadable: nothing is known to be taken here; the rename checks again */ }
            _dirNames[dir] = names;
        }
        return names.Contains(Path.GetFileName(target));
    }

    private void Refresh()
    {
        _plan = RenameMask.Plan(_items.Select(i => i.FullPath).ToList(), _nameBox.Text, _extBox.Text, Exists,
            new RenameMask.Options(_findBox.Text, _replaceBox.Text, _matchCase.IsChecked == true, (RenameMask.CaseMode)Math.Max(0, _caseBox.SelectedIndex)), _folders);

        int changes  = _plan.Count(e => e.Changed && e.Problem == null);
        int problems = _plan.Count(e => e.Problem != null);
        int same     = _plan.Count - changes - problems;

        _list.ItemsSource = _plan.Select(e => new Row
        {
            Old = e.OldName,
            New = e.NewName,
            Note = e.Problem ?? "",
            Problem = e.Problem != null,
            Unchanged = !e.Changed && e.Problem == null,
        }).ToList();

        string text;
        if (problems > 0)
            text = $"{problems} {(problems == 1 ? (_folders ? "folder cannot" : "file cannot") : (_folders ? "folders cannot" : "files cannot"))} be renamed as typed (the red lines). Nothing is renamed until that is fixed.";
        else if (changes == 0)
            text = _folders ? "No folder gets a new name yet." : "No file gets a new name yet.";
        else
            text = $"{changes} {(changes == 1 ? (_folders ? "folder gets" : "file gets") : (_folders ? "folders get" : "files get"))} a new name." +
                   (same > 0 ? $" {same} {(same == 1 ? "stays" : "stay")} as {(same == 1 ? "it is" : "they are")}." : "");
        if (_skippedFolders > 0)
            text += $" The {(_skippedFolders == 1 ? "selected folder is" : $"{_skippedFolders} selected folders are")} not renamed here.";

        _status.Text = text;
        if (problems > 0) _status.Foreground = RedBrush; else _status.ClearValue(TextBlock.ForegroundProperty);
        _ok.IsEnabled = changes > 0 && problems == 0;
    }

    private void Accept()
    {
        if (!_ok.IsEnabled) return;
        var byPath = _items.ToDictionary(i => i.FullPath, StringComparer.OrdinalIgnoreCase);
        Renames = _plan.Where(e => e.Changed && e.Problem == null).Select(e => (byPath[e.Path], e.NewName)).ToList();
        Outcome = MultiRenameOutcome.Rename;
        DialogResult = true;
    }
}
