using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// "Mirror to Folder...": the questions before a web folder is copied to a folder on a disk or a network share: the target folder, whether
/// the subfolders come too, only files modified since a date, what to do with a file that is there already (Overwrite / Overwrite and keep the
/// old one as "name (old 1)" / Skip) and a sound at the end. What was chosen is kept for the web address (<see cref="WebMirror.Remember"/>).
/// Built in code. The work is <see cref="WebMirror"/>.
/// </summary>
public sealed class MirrorWindow : Window
{
    private readonly string _source;
    private readonly MirrorChoice _choice;
    private readonly TextBox _folder = new() { MinWidth = 440, Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hint = new() { Opacity = 0.7, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MinHeight = 20 };
    private readonly CheckBox _subfolders = new() { Content = "Include Subfolders", Margin = new Thickness(0, 16, 0, 0) };
    private readonly CheckBox _sinceCheck = new() { Content = "Only Files Modified Since", Margin = new Thickness(0, 12, 0, 0) };
    private readonly DatePicker _sinceDate = new() { Width = 140, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _sinceTime = new() { Width = 64, Text = "00:00", Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly RadioButton _overwrite = new() { GroupName = "MirrorExisting", Content = "Overwrite", Margin = new Thickness(0, 0, 0, 4) };
    private readonly RadioButton _keepOld   = new() { GroupName = "MirrorExisting", Content = "Overwrite, but Keep the Old File as \"Name (old 1)\"", Margin = new Thickness(0, 0, 0, 4) };
    private readonly RadioButton _skip      = new() { GroupName = "MirrorExisting", Content = "Skip" };
    private readonly CheckBox _sound = new() { Content = "Play a Sound When Finished", Margin = new Thickness(0, 16, 0, 0) };

    public string FolderPath { get; private set; } = "";
    public bool Subfolders { get; private set; }
    public DateTime? Since { get; private set; }
    public MirrorExisting Existing { get; private set; }
    public bool Sound { get; private set; }

    public MirrorWindow(string source)
    {
        _source = source;
        _choice = WebMirror.ChoiceFor(source);
        Title = "Mirror to Folder";
        FontSize = 14;
        SizeToContent = SizeToContent.WidthAndHeight;
        MaxWidth = 900;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UseLayoutRounding = true;

        var panel = new StackPanel { Margin = new Thickness(24) };

        // The source (shown, not editable).
        panel.Children.Add(Label("Copy the Files of This Web Folder:", 0));
        panel.Children.Add(new TextBox { Text = source, IsReadOnly = true, Padding = new Thickness(6, 4, 6, 4), MinWidth = 440 });

        // Target folder.
        panel.Children.Add(Label("Target Folder (on a Drive or a Network Share):", 16));
        var row = new DockPanel();
        var browse = new Button { Content = "Browse...", Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(browse, Dock.Right);
        row.Children.Add(browse);
        row.Children.Add(_folder);
        panel.Children.Add(row);
        panel.Children.Add(_hint);

        panel.Children.Add(_subfolders);

        // Date.
        panel.Children.Add(_sinceCheck);
        var dateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 4, 0, 0) };
        dateRow.Children.Add(_sinceDate);
        dateRow.Children.Add(_sinceTime);
        Button? last = null;
        if (_choice.LastMirror is { } lastTime)
        {
            last = new Button { Content = "Since Last Mirror", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0),
                                ToolTip = $"The last mirror of this web folder finished {lastTime:g}." };
            last.Click += (_, _) => { _sinceCheck.IsChecked = true; _sinceDate.SelectedDate = lastTime.Date; _sinceTime.Text = lastTime.ToString("HH:mm"); };
            dateRow.Children.Add(last);
        }
        panel.Children.Add(dateRow);
        _sinceCheck.ToolTip = "Files whose date on the server is older are left out. A file that has no date on the server page is always copied.";
        _sinceCheck.Checked += (_, _) => { if (_sinceDate.SelectedDate == null) _sinceDate.SelectedDate = DateTime.Today; UpdateDateEnabled(); };
        _sinceCheck.Unchecked += (_, _) => UpdateDateEnabled();

        // Existing files.
        panel.Children.Add(Label("If a File Already Exists in the Target Folder and Differs:", 16));
        _overwrite.ToolTip = "The old file goes to the Recycle Bin when it can (otherwise it is deleted).";
        _keepOld.ToolTip = "The old file is renamed to \"Name (old 1)\" (then (old 2) and so on); the new file gets the name.";
        _skip.ToolTip = "The file in the target folder is left as it is.";
        panel.Children.Add(_overwrite);
        panel.Children.Add(_keepOld);
        panel.Children.Add(_skip);
        panel.Children.Add(new TextBlock { Text = "A file that is the same (same size, and not older than the server's) is never copied again.", Opacity = 0.7,
                                           TextWrapping = TextWrapping.Wrap, MaxWidth = 640, Margin = new Thickness(0, 6, 0, 0) });

        panel.Children.Add(_sound);

        // Buttons.
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var ok = new Button { Content = "Start Mirror", MinWidth = 115, Padding = new Thickness(16, 6, 16, 6), IsDefault = true };
        ok.SetResourceReference(Control.BorderBrushProperty, SystemColors.AccentColorBrushKey);
        ok.BorderThickness = new Thickness(2);
        var cancel = new Button { Content = "Cancel", MinWidth = 115, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;

        // Start values: what was chosen for this address.
        _folder.Text = _choice.Target;
        _subfolders.IsChecked = _choice.Subfolders;
        (_choice.Existing == (int)MirrorExisting.KeepOld ? _keepOld : _choice.Existing == (int)MirrorExisting.Skip ? _skip : _overwrite).IsChecked = true;
        _sound.IsChecked = _choice.Sound;
        UpdateDateEnabled();

        _folder.TextChanged += (_, _) => UpdateHint();
        browse.Click += (_, _) => Browse();
        ok.Click += (_, _) => Accept();
        Loaded += (_, _) => { (string.IsNullOrWhiteSpace(_folder.Text) ? _folder : (UIElement)ok).Focus(); UpdateHint(); };
    }

    /// <summary>Asks; returns the window when the user chose Start Mirror (null if canceled).</summary>
    public static MirrorWindow? Ask(Window? owner, string source)
    {
        var dlg = new MirrorWindow(source) { Owner = owner is { IsVisible: true } ? owner : null };
        if (dlg.Owner == null) dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dlg.ShowDialog() == true ? dlg : null;
    }

    private static TextBlock Label(string text, double top) => new() { Text = text, Margin = new Thickness(0, top, 0, 4) };

    private void UpdateDateEnabled()
    {
        bool on = _sinceCheck.IsChecked == true;
        _sinceDate.IsEnabled = on;
        _sinceTime.IsEnabled = on;
    }

    private void UpdateHint()
    {
        var text = CleanFolder(_folder.Text);
        _hint.Text = text.Length > 0 && Path.IsPathRooted(text) && !Directory.Exists(text) && !File.Exists(text)
            ? "This folder does not exist yet. It will be created." : "";
    }

    private void Browse()
    {
        string start = CleanFolder(_folder.Text);
        try { while (!string.IsNullOrEmpty(start) && !Directory.Exists(start)) start = Path.GetDirectoryName(start) ?? ""; }
        catch { start = ""; }
        var dlg = new OpenFolderDialog { Title = "Choose the folder to mirror to", InitialDirectory = start };
        if (dlg.ShowDialog(this) == true) _folder.Text = dlg.FolderName;
    }

    private void Accept()
    {
        var text = CleanFolder(_folder.Text);
        var problem = RipCdDialog.Check(text);   // the same checks: empty, not a full path, a file, a drive that is not there
        if (problem != null)
        {
            MessageBox.Show(this, problem.Replace("the folder for the music files", "the target folder").Replace("D:\\Music\\Ripped", "D:\\Mirror\\Site"), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            _folder.Focus();
            return;
        }

        DateTime? since = null;
        if (_sinceCheck.IsChecked == true)
        {
            if (_sinceDate.SelectedDate is not { } date)
            {
                MessageBox.Show(this, "Choose the date.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                _sinceDate.Focus();
                return;
            }
            if (!TimeSpan.TryParse(_sinceTime.Text.Trim(), out var time) || time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
            {
                MessageBox.Show(this, "Write the time like 14:30.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                _sinceTime.Focus();
                return;
            }
            since = date.Date + time;
        }

        FolderPath = Path.GetFullPath(text);
        Subfolders = _subfolders.IsChecked == true;
        Since = since;
        Existing = _keepOld.IsChecked == true ? MirrorExisting.KeepOld : _skip.IsChecked == true ? MirrorExisting.Skip : MirrorExisting.Overwrite;
        Sound = _sound.IsChecked == true;

        // Kept for this web address (the date is not: only when the last mirror finished, kept by the caller).
        WebMirror.Remember(_source, new MirrorChoice
        {
            Target = FolderPath, Subfolders = Subfolders, Existing = (int)Existing, Sound = Sound, LastMirror = _choice.LastMirror,
        });
        DialogResult = true;
    }

    private static string CleanFolder(string text) => ViewModels.FolderTabViewModel.CleanTypedPath(text);
}
