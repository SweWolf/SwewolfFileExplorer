using System.Windows;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

public partial class SettingsWindow : Window
{
    private static readonly string[] Styles = { "Light", "Dark", "System", "Cyber Cyan", "Custom" };

    private string _customColor = "#0078D4";   // the Custom style's color while the window is open (saved with OK)

    private void StyleBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
        CustomStylePanel.Visibility = StyleBox.SelectedIndex == Array.IndexOf(Styles, "Custom") ? Visibility.Visible : Visibility.Collapsed;

    private void ShowCustomColor()
    {
        var c = TabColors.Parse(_customColor) ?? System.Windows.Media.Colors.DodgerBlue;
        CustomColorSwatch.Background = TabColors.Brush(c);
    }

    private void CustomColorButton_Click(object sender, RoutedEventArgs e)
    {
        var chosen = TabColorDialog.Ask(this, _customColor, "Sample text", "Custom style text color", "Choose the text color of the Custom style:",
            CustomBaseBox.SelectedIndex == 0 ? System.Windows.Media.Brushes.White : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x20, 0x20, 0x20)));
        if (chosen == null) return;
        _customColor = chosen;
        ShowCustomColor();
    }

    // "When the Program Is Started Again": the box lists Use the Running Window, Start a New Window, Ask; the saved values are
    // SingleInstance.ModeUseRunning (1), ModeNewWindow (0), ModeAsk (2), so the box's order is not the value (an old settings.json stays valid).
    private static int StartAgainIndex(int value) => value switch
    {
        SingleInstance.ModeNewWindow => 1,
        SingleInstance.ModeAsk       => 2,
        _                            => 0,   // use the running window, also for an unknown value
    };

    private static int StartAgainValue(int index) => index switch
    {
        1 => SingleInstance.ModeNewWindow,
        2 => SingleInstance.ModeAsk,
        _ => SingleInstance.ModeUseRunning,
    };

    private const string DefaultFontText = "Default";

    private static string DefaultFontLine() =>
        $"{DefaultFontText} ({(Application.Current?.TryFindResource("ContentControlThemeFontFamily") as System.Windows.Media.FontFamily ?? SystemFonts.MessageFontFamily).Source})";

    /// <summary>Every installed font, each written in itself so the list shows what the user will get. A symbol font (Wingdings ...) would show
    /// only symbols, so its name is written in the usual font and the font is shown in a sample after it.</summary>
    private void FillFontList()
    {
        var chosen = (FontBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag as string ?? "";
        var items = new List<System.Windows.Controls.ComboBoxItem> { new() { Content = DefaultFontLine(), Tag = "" } };
        foreach (var family in System.Windows.Media.Fonts.SystemFontFamilies.OrderBy(f => f.Source, StringComparer.CurrentCultureIgnoreCase))
        {
            // Only fonts that write letters: a symbol font (Wingdings ...) or an icon font (Segoe MDL2 Assets ...) means nothing here.
            bool letters;
            try
            {
                letters = new System.Windows.Media.Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var g)
                          && !g.Symbol && g.CharacterToGlyphMap.ContainsKey('A') && g.CharacterToGlyphMap.ContainsKey('a') && g.CharacterToGlyphMap.ContainsKey('e');
            }
            catch { letters = false; }
            if (!letters) continue;
            var item = new System.Windows.Controls.ComboBoxItem { Content = family.Source, Tag = family.Source, FontFamily = family };
            items.Add(item);
        }
        FontBox.Items.Clear();
        foreach (var item in items) FontBox.Items.Add(item);
        FontBox.SelectedIndex = 0;   // a saved font that is not installed any more stays on the default
        for (int i = 1; i < items.Count; i++)
            if (string.Equals((string)items[i].Tag, chosen, StringComparison.OrdinalIgnoreCase)) { FontBox.SelectedIndex = i; break; }
    }

    /// <summary>The same window opened from the picture viewer's menu: the Picture viewer tab is shown and the other tabs are greyed out.</summary>
    public SettingsWindow(bool pictureViewerOnly) : this()
    {
        if (!pictureViewerOnly) return;
        Title = "Picture viewer settings";
        SettingsTabs.SelectedItem = PictureViewerTab;
        foreach (var tab in SettingsTabs.Items.OfType<System.Windows.Controls.TabItem>())
            if (tab != PictureViewerTab) tab.IsEnabled = false;
    }

    /// <summary>Opened from the Play bar (right-click on Include subfolders): the General tab is shown, scrolled to the Play group.</summary>
    public void ShowPlayGroup()
    {
        SettingsTabs.SelectedIndex = 0;
        Loaded += (_, _) => PlayGroup.BringIntoView();
    }

    public SettingsWindow()
    {
        InitializeComponent();

        // Never taller than the screen: the tab pages scroll when they do not fit (a low-resolution screen). The window is also kept
        // inside the working area, as it is centered on its owner and a tall window could end up with its buttons below the screen.
        var work = SystemParameters.WorkArea;
        MaxHeight = work.Height - 24;
        Loaded += (_, _) =>
        {
            if (Top + ActualHeight > work.Bottom) Top = work.Bottom - ActualHeight;
            if (Top < work.Top) Top = work.Top;
        };

        // A tab can be taller than the one shown first: the window grows downwards, so it is moved up when its buttons would end below the screen.
        SizeChanged += (_, e) =>
        {
            if (!e.HeightChanged || !IsLoaded) return;
            if (Top + ActualHeight > work.Bottom) Top = Math.Max(work.Top, work.Bottom - ActualHeight);
        };

        var current = AppSettingsStore.Current;
        StyleBox.SelectedIndex = Math.Max(0, Array.IndexOf(Styles, current.Style));
        CustomBaseBox.SelectedIndex = current.CustomBase == "Light" ? 0 : 1;
        _customColor = current.CustomColor;
        ShowCustomColor();
        // The font list: the first line is the program's usual font. Only that and the chosen font are there at first; the whole list
        // (every font written in itself) is made once the window is up, as making it takes about a second.
        FontBox.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = DefaultFontLine(), Tag = "" });
        if (!string.IsNullOrWhiteSpace(current.FontFamily))
            FontBox.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = current.FontFamily, Tag = current.FontFamily });
        FontBox.SelectedIndex = FontBox.Items.Count - 1;
        Loaded += (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, FillFontList);
        UnreadBoldBox.IsChecked   = current.UnreadBold;
        UnreadItalicBox.IsChecked = current.UnreadItalic;
        UnreadFoldersBox.Text     = current.UnreadStyleFolders.Replace("\n", Environment.NewLine);
        UnreadStyleModeBox.SelectedIndex = Math.Clamp(current.UnreadStyleMode, 0, 2);   // also shows or greys the list
        HiddenExtensionsBox.Text  = current.HiddenExtensions;
        HiddenExtensionsInArchivesBox.Text = current.HiddenExtensionsInArchives;
        HideShellExtensionsBox.IsChecked   = current.HideShellExtensions;
        HideKnownExtensionsBox.IsChecked   = current.HideKnownExtensions;
        AlwaysShowTreeExtensionsBox.IsChecked = current.AlwaysShowExtensionsInTree;
        OwnFileTypesBox.IsChecked          = current.UseOwnFileTypeNames;
        TitleFromNfoBox.IsChecked          = current.TitleFromNfo;
        OwnFileIconsBox.IsEnabled          = FileTypeOverrides.IsWindows11;
        OwnFileIconsBox.IsChecked          = FileTypeOverrides.IsWindows11 && current.UseOwnFileTypeIcons;
        if (!FileTypeOverrides.IsWindows11) OwnFileIconsBox.ToolTip = "These icons are the ones of Windows 11, so this choice is only available there. On this Windows the icons are as Windows Explorer shows them.";
        RegisteredTypeNamesBox.IsChecked   = current.UseRegisteredTypeNames;
        SuggestMoveBox.IsChecked           = current.SuggestMoveAfterSmartRename;
        RightClickSelectsNodeBox.IsChecked = current.RightClickSelectsTreeNode;
        StartWithFullTreeBox.IsChecked = current.StartWithFullTree;
        DisableDragDropBox.IsChecked       = current.DisableInternalDragDrop;
        TabSuggestsFoldersBox.IsChecked    = current.TabSuggestsFolders;
        UseGamepadBox.IsChecked            = current.UseGamepad;
        ScrollToNewFilesBox.IsChecked      = current.ScrollToNewFiles;
        (current.PlayRandomPick == 1 ? PickFolderFirstBox : PickEqualBox).IsChecked = true;
        ShowFileButtonsBox.IsChecked       = current.ShowFileButtons;
        PreloadPlayerBox.IsChecked         = current.PreloadMediaPlayer;
        ViewerTransitionBox.SelectedIndex  = Math.Clamp(current.ViewerTransition, 0, 6);
        ViewerTransitionSecondsBox.Text    = Math.Clamp(current.ViewerTransitionSeconds, 0.1, 2).ToString("0.0#", System.Globalization.CultureInfo.CurrentCulture);
        ViewerTransitionSlideshowBox.IsChecked = current.ViewerTransitionSlideshowOnly;
        UpdateViewerTransitionEnabled();
        CheckUpdatesBox.IsChecked          = current.CheckForUpdatesOnStartup;
        StartAgainBox.SelectedIndex        = StartAgainIndex(current.WhenStartedAgain);
        (current.RoundedProgressBars ? RoundedBarsBox : SquareBarsBox).IsChecked = true;
        VirusTotalKeyBox.Password          = VirusTotal.GetApiKey() ?? "";
        TmdbKeyBox.Password                = Tmdb.GetApiKey() ?? "";
        LookUpCoversBox.IsChecked          = current.LookUpOnlineCovers;
        CoverInFolderRadio.IsChecked       = current.CoverInMusicFolder;
        CoverInAccountRadio.IsChecked      = !current.CoverInMusicFolder;
        CoverSinglesCombo.SelectedIndex    = Math.Clamp(current.CoverForSingles, 0, 2);
        FillCoverSources(current.CoverSourceOrder);
        DiscogsTokenBox.Password           = OnlineCovers.GetDiscogsToken() ?? "";
        LogInternetBox.IsChecked           = current.LogInternetCalls;
        LogWarningsBox.IsChecked           = current.LogWarnings;
        LogSearchesBox.IsChecked           = current.LogSearches;
        SearchExcludedBox.Text             = current.SearchExcludedFolders.Replace("\n", Environment.NewLine);
        MediaPlayerTab.Visibility          = MediaPlayerLauncher.FindPlayer() != null ? Visibility.Visible : Visibility.Collapsed;   // no player, no tab
        WarnHiddenNotSelectedBox.IsChecked = current.WarnHiddenNotSelected;
        AskBeforeAdminBox.IsChecked        = current.AskBeforeAdministrator;
        FillMenuChoices(ListMenuChoicesPanel, MenuChoices.List, current.HiddenListMenuItems);
        FillMenuChoices(TreeMenuChoicesPanel, MenuChoices.Tree, current.HiddenTreeMenuItems);
        AskBeforeProgramsBox.IsChecked     = current.AskBeforeStartingPrograms;
        AskInArchivesBox.IsChecked         = current.AskBeforeStartingProgramsInArchives;
        foreach (var (label, extensions) in ProgramTypes.Groups)
            ProgramKindsPanel.Children.Add(new System.Windows.Controls.CheckBox
            {
                Content = label, Margin = new Thickness(0, 2, 12, 2),
                ToolTip = "Counts as programs: " + string.Join(", ", extensions.Select(e => "." + e)),
            });
        ShowProgramTypes(current.ProgramExtensions);
        MakeExtensionsMenu();
        TerminalBox.IsChecked              = current.ShowOpenInTerminal;
        PowerShellBox.IsChecked            = current.ShowOpenInPowerShell;
        CommandPromptBox.IsChecked         = current.ShowOpenInCommandPrompt;

        // A program that is not installed is never offered in the menu, so its box cannot do anything.
        foreach (var (box, kind, name) in new[]
                 { (TerminalBox, TerminalKind.WindowsTerminal, "Windows Terminal"), (PowerShellBox, TerminalKind.PowerShell, "Windows PowerShell"),
                   (CommandPromptBox, TerminalKind.CommandPrompt, "The Command Prompt") })
        {
            if (TerminalLauncher.IsInstalled(kind)) continue;
            box.IsEnabled = false;
            box.ToolTip   = $"{name} is not installed on this computer, so it is not shown in the menu.";
        }
    }

    /// <summary>The eye button: a PasswordBox cannot show its text, so a plain TextBox takes its place and the text is passed across.</summary>
    private void VirusTotalKeyEye_Changed(object sender, RoutedEventArgs e)
    {
        bool show = VirusTotalKeyEye.IsChecked == true;
        if (show)
        {
            VirusTotalKeyText.Text = VirusTotalKeyBox.Password;
            VirusTotalKeyBox.Visibility = Visibility.Collapsed;
            VirusTotalKeyText.Visibility = Visibility.Visible;
            VirusTotalKeyText.Focus();
            VirusTotalKeyText.CaretIndex = VirusTotalKeyText.Text.Length;
        }
        else
        {
            VirusTotalKeyBox.Password = VirusTotalKeyText.Text;
            VirusTotalKeyText.Visibility = Visibility.Collapsed;
            VirusTotalKeyBox.Visibility = Visibility.Visible;
            VirusTotalKeyBox.Focus();
        }
        VirusTotalKeyEye.Content = show ? "" : "";   // eye / eye with a slash
        VirusTotalKeyEye.ToolTip = show ? "Hide the API key" : "Show the API key";
    }

    private void TmdbKeyEye_Changed(object sender, RoutedEventArgs e)
    {
        bool show = TmdbKeyEye.IsChecked == true;
        if (show)
        {
            TmdbKeyText.Text = TmdbKeyBox.Password;
            TmdbKeyBox.Visibility = Visibility.Collapsed;
            TmdbKeyText.Visibility = Visibility.Visible;
            TmdbKeyText.Focus();
            TmdbKeyText.CaretIndex = TmdbKeyText.Text.Length;
        }
        else
        {
            TmdbKeyBox.Password = TmdbKeyText.Text;
            TmdbKeyText.Visibility = Visibility.Collapsed;
            TmdbKeyBox.Visibility = Visibility.Visible;
            TmdbKeyBox.Focus();
        }
        TmdbKeyEye.Content = show ? "" : "";   // eye with a slash / eye
        TmdbKeyEye.ToolTip = show ? "Hide the API key" : "Show the API key";
    }

    private void DiscogsTokenEye_Changed(object sender, RoutedEventArgs e)
    {
        bool show = DiscogsTokenEye.IsChecked == true;
        if (show)
        {
            DiscogsTokenText.Text = DiscogsTokenBox.Password;
            DiscogsTokenBox.Visibility = Visibility.Collapsed;
            DiscogsTokenText.Visibility = Visibility.Visible;
            DiscogsTokenText.Focus();
            DiscogsTokenText.CaretIndex = DiscogsTokenText.Text.Length;
        }
        else
        {
            DiscogsTokenBox.Password = DiscogsTokenText.Text;
            DiscogsTokenText.Visibility = Visibility.Collapsed;
            DiscogsTokenBox.Visibility = Visibility.Visible;
            DiscogsTokenBox.Focus();
        }
        DiscogsTokenEye.Content = show ? "" : "";   // eye with a slash / eye
        DiscogsTokenEye.ToolTip = show ? "Hide the token" : "Show the token";
    }

    private void DiscogsTokenLink_Navigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = OnlineCovers.DiscogsTokenPage, UseShellExecute = true }); }
        catch { }
    }

    private static string CoverSourceName(string id) => id switch
    {
        "caa"     => "Cover Art Archive (through MusicBrainz)",
        "itunes"  => "iTunes (Apple)",
        "discogs" => "Discogs (needs your own token)",
        _         => id,
    };

    private void FillCoverSources(string order)
    {
        CoverSourcesList.Items.Clear();
        foreach (var id in OnlineCovers.ParseOrder(order))
            CoverSourcesList.Items.Add(new System.Windows.Controls.ListBoxItem { Content = CoverSourceName(id), Tag = id });
        CoverSourcesList.SelectedIndex = 0;
    }

    private void MoveCoverSource(int step)
    {
        int i = CoverSourcesList.SelectedIndex, j = i + step;
        if (i < 0 || j < 0 || j >= CoverSourcesList.Items.Count) return;
        var item = CoverSourcesList.Items[i];
        CoverSourcesList.Items.RemoveAt(i);
        CoverSourcesList.Items.Insert(j, item);
        CoverSourcesList.SelectedIndex = j;
        CoverSourcesList.Focus();
    }

    private void CoverSourceUp_Click(object sender, RoutedEventArgs e) => MoveCoverSource(-1);
    private void CoverSourceDown_Click(object sender, RoutedEventArgs e) => MoveCoverSource(1);

    /// <summary>The list of folders is used only with the second choice: the box is greyed otherwise (its text is kept).</summary>
    private void UnreadStyleModeBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        bool listUsed = UnreadStyleModeBox.SelectedIndex == UnreadStyle.ModeConfigured;
        UnreadFoldersBox.IsEnabled = listUsed;
        UnreadFoldersAddButton.IsEnabled = listUsed;
        UnreadFoldersLabel.Opacity = listUsed ? 1 : 0.5;
    }

    /// <summary>Add folder...: the folder picker; the chosen folder goes on a new line of the list.</summary>
    private void UnreadFoldersAdd_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder where unread files get a different font style" };
        if (dlg.ShowDialog(this) != true) return;
        var text = UnreadFoldersBox.Text.TrimEnd();
        UnreadFoldersBox.Text = (text.Length > 0 ? text + Environment.NewLine : "") + dlg.FolderName;
        UnreadFoldersBox.CaretIndex = UnreadFoldersBox.Text.Length;
    }

    /// <summary>Add Folder...: the folder picker; the chosen folder goes on a new line of the exclude list.</summary>
    private void SearchExcludedAdd_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Choose a folder to exclude from searches" };
        if (dlg.ShowDialog(this) != true) return;
        var text = SearchExcludedBox.Text.TrimEnd();
        SearchExcludedBox.Text = (text.Length > 0 ? text + Environment.NewLine : "") + dlg.FolderName;
        SearchExcludedBox.CaretIndex = SearchExcludedBox.Text.Length;
    }

    private void TmdbKeyLink_Navigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = Tmdb.KeyPage, UseShellExecute = true }); }
        catch { }
    }

    private void VirusTotalKeyLink_Navigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = VirusTotal.KeyPage, UseShellExecute = true }); }
        catch { }
    }

    /// <summary>Checks the kinds that a list contains and puts the rest in the "other" box.</summary>
    private void ShowProgramTypes(string list)
    {
        var (checks, other) = ProgramTypes.Split(list);
        var boxes = ProgramKindsPanel.Children.OfType<System.Windows.Controls.CheckBox>().ToList();
        for (int i = 0; i < boxes.Count; i++) boxes[i].IsChecked = checks[i];
        ProgramExtensionsBox.Text = other;
    }

    /// <summary>The usual text box menu plus Clear (made in code: a menu with handlers does not belong in a style).</summary>
    private void MakeExtensionsMenu()
    {
        var menu = new System.Windows.Controls.ContextMenu();
        foreach (var command in new System.Windows.Input.RoutedUICommand[] { System.Windows.Input.ApplicationCommands.Cut, System.Windows.Input.ApplicationCommands.Copy, System.Windows.Input.ApplicationCommands.Paste })
            menu.Items.Add(new System.Windows.Controls.MenuItem { Command = command, CommandTarget = ProgramExtensionsBox });
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(new System.Windows.Controls.MenuItem { Command = System.Windows.Input.ApplicationCommands.SelectAll, CommandTarget = ProgramExtensionsBox });
        var clear = new System.Windows.Controls.MenuItem { Header = "Clear" };
        clear.Click += (_, _) => { ProgramExtensionsBox.Clear(); ProgramExtensionsBox.Focus(); };
        menu.Items.Add(clear);
        ProgramExtensionsBox.ContextMenu = menu;
    }

    private const string ForgetCaption = "Security settings - ask again about all programs";

    private void ViewerTransitionBox_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => UpdateViewerTransitionEnabled();

    // With "None" the duration and the slide-show box mean nothing, so they are greyed.
    private void UpdateViewerTransitionEnabled()
    {
        if (ViewerTransitionSecondsBox == null || ViewerTransitionSlideshowBox == null) return;
        bool on = ViewerTransitionBox.SelectedIndex > 0;
        ViewerTransitionSecondsBox.IsEnabled = on;
        ViewerTransitionSlideshowBox.IsEnabled = on;
    }

    private void ForgetChoices_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "You will be asked about every program again, also the ones you told the program not to ask about." + Environment.NewLine + Environment.NewLine
                + "Do you want to continue?", ForgetCaption, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        LibraryService.Flush();   // a choice still waiting to be written must not come back
        var count = LibraryStore.ClearAllNoAskStart();
        MessageBox.Show(this, count == 0 ? "No program was set to start without a question."
                                         : count == 1 ? "1 program will be asked about again."
                                                      : $"{count} programs will be asked about again.",
                        ForgetCaption, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>One check box per choice; checked = shown (everything is shown unless turned off).</summary>
    private static void FillMenuChoices(System.Windows.Controls.Panel panel, MenuChoices.Choice[] choices, string? hiddenSetting)
    {
        var hidden = MenuChoices.Parse(hiddenSetting);
        foreach (var c in choices)
            panel.Children.Add(new System.Windows.Controls.CheckBox
            {
                Content = c.Key, Tag = c.Key, IsChecked = !hidden.Contains(c.Key),
                Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 4, 0, 0),
                ToolTip = "Show " + c.Key + " in the right-click menu",
            });
    }

    private static IEnumerable<string> UncheckedKeys(System.Windows.Controls.Panel panel) =>
        panel.Children.OfType<System.Windows.Controls.CheckBox>().Where(c => c.IsChecked != true).Select(c => (string)c.Tag);

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        var key = (VirusTotalKeyEye.IsChecked == true ? VirusTotalKeyText.Text : VirusTotalKeyBox.Password).Trim();
        if (key.Length > 0 && !VirusTotal.IsValidKeyFormat(key))
        {
            MessageBox.Show(this, "A VirusTotal API key has 64 letters and digits. Copy it again from VirusTotal's website, or leave the box empty.",
                            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            (VirusTotalKeyEye.IsChecked == true ? (System.Windows.Controls.Control)VirusTotalKeyText : VirusTotalKeyBox).Focus();
            return;
        }

        var tmdbKey = (TmdbKeyEye.IsChecked == true ? TmdbKeyText.Text : TmdbKeyBox.Password).Trim();
        if (tmdbKey.Length > 0 && !Tmdb.IsValidKeyFormat(tmdbKey))
        {
            MessageBox.Show(this, "A TMDB API key has 32 letters and digits, and the API Read Access Token is a long text with two dots in it. Copy it again from your TMDB account, or leave the box empty.",
                            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            (TmdbKeyEye.IsChecked == true ? (System.Windows.Controls.Control)TmdbKeyText : TmdbKeyBox).Focus();
            return;
        }

        var discogsToken = (DiscogsTokenEye.IsChecked == true ? DiscogsTokenText.Text : DiscogsTokenBox.Password).Trim();
        if (discogsToken.Length > 0 && !OnlineCovers.IsValidTokenFormat(discogsToken))
        {
            MessageBox.Show(this, "A Discogs token is a text of letters and digits, at least 20 characters. Copy it again from your Discogs account, or leave the box empty.",
                            AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            (DiscogsTokenEye.IsChecked == true ? (System.Windows.Controls.Control)DiscogsTokenText : DiscogsTokenBox).Focus();
            return;
        }

        var settings = AppSettingsStore.Current;
        VirusTotal.SetApiKey(key);
        Tmdb.SetApiKey(tmdbKey);
        OnlineCovers.SetDiscogsToken(discogsToken);
        settings.LookUpOnlineCovers = LookUpCoversBox.IsChecked == true;
        settings.CoverInMusicFolder = CoverInFolderRadio.IsChecked == true;
        settings.CoverForSingles = Math.Max(0, CoverSinglesCombo.SelectedIndex);
        settings.CoverSourceOrder = string.Join(";", CoverSourcesList.Items.OfType<System.Windows.Controls.ListBoxItem>().Select(i => (string)i.Tag));
        settings.LogInternetCalls = LogInternetBox.IsChecked == true;
        settings.LogWarnings      = LogWarningsBox.IsChecked == true;
        settings.LogSearches      = LogSearchesBox.IsChecked == true;
        settings.SearchExcludedFolders = string.Join("\n", FileSearch.ParseExcluded(SearchExcludedBox.Text));   // tidied: no quotes, no doubles
        settings.Style = Styles[StyleBox.SelectedIndex];
        settings.CustomBase  = CustomBaseBox.SelectedIndex == 0 ? "Light" : "Dark";
        settings.CustomColor = _customColor;
        settings.FontFamily = (FontBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Tag as string ?? "";
        settings.UnreadBold   = UnreadBoldBox.IsChecked == true;
        settings.UnreadItalic = UnreadItalicBox.IsChecked == true;
        settings.UnreadStyleMode    = Math.Max(0, UnreadStyleModeBox.SelectedIndex);
        settings.UnreadStyleFolders = string.Join("\n", UnreadStyle.ParseFolders(UnreadFoldersBox.Text));   // tidied: full paths only, no quotes, no doubles
        settings.HiddenExtensions = string.Join(";", HiddenItems.Parse(HiddenExtensionsBox.Text));   // tidied: no dots or blanks
        settings.HiddenExtensionsInArchives = string.Join(";", HiddenItems.Parse(HiddenExtensionsInArchivesBox.Text));
        settings.HideShellExtensions = HideShellExtensionsBox.IsChecked == true;
        settings.HideKnownExtensions = HideKnownExtensionsBox.IsChecked == true;
        settings.AlwaysShowExtensionsInTree = AlwaysShowTreeExtensionsBox.IsChecked == true;
        settings.UseOwnFileTypeNames = OwnFileTypesBox.IsChecked == true;
        settings.TitleFromNfo = TitleFromNfoBox.IsChecked == true;
        if (FileTypeOverrides.IsWindows11) settings.UseOwnFileTypeIcons = OwnFileIconsBox.IsChecked == true;   // on Windows 10 the saved choice is left alone
        FileTypeOverrides.SetBuiltIn(settings.UseOwnFileTypeNames, settings.UseOwnFileTypeIcons);   // forgets the names and icons found so far
        settings.UseRegisteredTypeNames = RegisteredTypeNamesBox.IsChecked == true;
        IconHelper.UseRegisteredTypeNames = settings.UseRegisteredTypeNames;   // forgets the type names found so far
        settings.SuggestMoveAfterSmartRename = SuggestMoveBox.IsChecked == true;
        settings.RightClickSelectsTreeNode = RightClickSelectsNodeBox.IsChecked == true;
        settings.StartWithFullTree = StartWithFullTreeBox.IsChecked == true;
        settings.DisableInternalDragDrop = DisableDragDropBox.IsChecked == true;
        settings.TabSuggestsFolders = TabSuggestsFoldersBox.IsChecked == true;
        settings.UseGamepad = UseGamepadBox.IsChecked == true;
        settings.ScrollToNewFiles = ScrollToNewFilesBox.IsChecked == true;
        settings.PlayRandomPick   = PickFolderFirstBox.IsChecked == true ? 1 : 0;
        settings.ShowFileButtons = ShowFileButtonsBox.IsChecked == true;
        settings.PreloadMediaPlayer      = PreloadPlayerBox.IsChecked == true;
        settings.ViewerTransition        = Math.Max(0, ViewerTransitionBox.SelectedIndex);
        {
            string t = (ViewerTransitionSecondsBox.Text ?? "").Trim().Replace(',', '.');
            if (double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sec))
                settings.ViewerTransitionSeconds = Math.Clamp(sec, 0.1, 2);   // anything unreadable keeps the old value
        }
        settings.ViewerTransitionSlideshowOnly = ViewerTransitionSlideshowBox.IsChecked == true;
        settings.CheckForUpdatesOnStartup = CheckUpdatesBox.IsChecked == true;
        settings.WhenStartedAgain         = StartAgainValue(StartAgainBox.SelectedIndex);
        settings.RoundedProgressBars     = RoundedBarsBox.IsChecked == true;
        settings.WarnHiddenNotSelected   = WarnHiddenNotSelectedBox.IsChecked == true;
        settings.AskBeforeAdministrator    = AskBeforeAdminBox.IsChecked == true;
        settings.HiddenListMenuItems       = MenuChoices.Join(UncheckedKeys(ListMenuChoicesPanel));
        settings.HiddenTreeMenuItems       = MenuChoices.Join(UncheckedKeys(TreeMenuChoicesPanel));
        settings.AskBeforeStartingPrograms = AskBeforeProgramsBox.IsChecked == true;
        settings.AskBeforeStartingProgramsInArchives = AskInArchivesBox.IsChecked == true;
        settings.ProgramExtensions         = ProgramTypes.Join(ProgramKindsPanel.Children.OfType<System.Windows.Controls.CheckBox>().Select(c => c.IsChecked == true).ToList(),
                                                               ProgramExtensionsBox.Text);   // tidied: no dots or blanks
        settings.ShowOpenInTerminal      = TerminalBox.IsChecked == true;
        settings.ShowOpenInPowerShell    = PowerShellBox.IsChecked == true;
        settings.ShowOpenInCommandPrompt = CommandPromptBox.IsChecked == true;
        AppSettingsStore.Save(settings);

        ThemeService.Apply(settings.Style);
        UnreadStyle.Instance.Refresh();
        DialogResult = true;
    }
}
