using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

// "Show information" (right-click menu, key I): a column on the right of the viewer with what the Explorer's info pane shows for the picture:
// name, type, size in pixels, size, dates, rating and expectation, the position, prompt / negative prompt / seed of an AI picture, and the three
// strings of the Mark of the Web (Zone ID, Host URL, Referrer URL). The picture fits into the room that is left (the column is a column of the
// window's grid, not a layer on the picture) and the edge between them can be dragged; the width is remembered. Off in every new run (the same
// rule as Show host URL); while it is on, the Host URL in the corner is not shown (the column has it).
public partial class PictureViewerWindow
{
    private int _infoVersion;

    private bool InfoOn => InfoScroll.Visibility == Visibility.Visible;

    private sealed record InfoData(List<(string Label, string Value)> Rows, AiInfo? Ai, WebOrigin? Web, GpsPosition? Gps);

    /// <summary>Information mode always starts off (called once, when the window loads).</summary>
    private void InitInfo()
    {
        InfoColumn.Width = new GridLength(0);
        InfoMenuItem.IsChecked = false;
    }

    private void MenuInfo_Click(object sender, RoutedEventArgs e) => SetInfo(InfoMenuItem.IsChecked);

    private void SetInfo(bool on)
    {
        InfoMenuItem.IsChecked = on;
        double width = Math.Clamp(AppSettingsStore.Current.ViewerInfoWidth, 220, Math.Max(220, ActualWidth / 2));
        InfoColumn.Width = new GridLength(on ? width : 0);
        InfoScroll.Visibility = InfoSplitter.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) UpdateInfo();
        else { _infoVersion++; InfoPanel.Children.Clear(); }
        UpdateHostUrl();   // the corner address gives way to the column, and comes back when it is turned off
        HostUrlMenuItem.IsEnabled = !on;
    }

    private void InfoSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        AppSettingsStore.Current.ViewerInfoWidth = Math.Round(InfoColumn.ActualWidth);
        AppSettingsStore.Save(AppSettingsStore.Current);
    }

    /// <summary>Reads what is known about the current picture in the background and fills the column (a late answer for another picture is dropped).</summary>
    private async void UpdateInfo()
    {
        if (!InfoOn || _files.Count == 0 || _closed) return;
        int version = ++_infoVersion;
        string path = CurrentPath;
        int number = _index + 1, count = _files.Count;
        var marksOf = GetMarks;

        InfoData data;
        try { data = await Task.Run(() => Gather(path, marksOf)); }
        catch { return; }
        if (version != _infoVersion || _closed || !InfoOn) return;

        Render(System.IO.Path.GetFileName(path), $"File {number} of {count}", data);
    }

    private static InfoData Gather(string path, Func<string, LibraryStore.Marks>? marksOf)
    {
        bool onDisk = System.IO.File.Exists(path);   // false for a picture inside a packed file: only what the name says (and the packed file's web origin)
        var rows = new List<(string, string)>();
        void Row(string label, string? value) { if (!string.IsNullOrWhiteSpace(value)) rows.Add((label, value!)); }

        string name = System.IO.Path.GetFileName(path);
        Row("Type", IconHelper.GetTypeNameForName(name));

        AudioTags? tags = null;
        System.IO.FileInfo? info = null;
        if (onDisk)
        {
            try { info = new System.IO.FileInfo(path); } catch { }
            if (AudioTagReader.HasMediaInfo(path)) { try { tags = AudioTagReader.Read(path); } catch { } }
        }
        if (tags is { Width: > 0, Height: > 0 }) Row("Dimensions", $"{tags.Width} x {tags.Height}");
        if (info != null) Row("Size", DriveRow.FormatSize(info.Length));
        if (tags?.DateTaken is { } taken) Row("Date taken", Converters.DateTimeConverter.Format(taken));
        if (info != null) Row("Date modified", Converters.DateTimeConverter.Format(info.LastWriteTime));

        try
        {
            var marks = marksOf != null ? marksOf(path) : LibraryStore.GetMark(path);
            Row("Rating", RatingRules.Format(marks.Rating));
            Row("Expectation", RatingRules.Format(marks.Expectation));
        }
        catch { }

        GpsPosition? gps = onDisk ? GpsReader.Read(path) : null;
        AiInfo? ai = onDisk && AiInfoReader.CanHave(path) ? AiInfoReader.Read(path) : null;
        if (ai is { IsEmpty: true }) ai = null;
        var web = MainWindow.ReadWebOrigin(path, wantArchive: !onDisk);
        return new InfoData(rows, ai, web, gps);
    }

    // ── The look: always dark, like the viewer ──────────────────────────────

    private static readonly Brush TextBrush  = new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6));
    private static readonly Brush LabelBrush = new SolidColorBrush(Color.FromRgb(0x95, 0x95, 0x95));

    private void Render(string title, string position, InfoData data)
    {
        InfoPanel.Children.Clear();

        InfoPanel.Children.Add(Label(position, top: 0));
        InfoPanel.Children.Add(Value(title, FontWeights.SemiBold, 15, margin: new Thickness(0, 2, 0, 8)));

        foreach (var (label, value) in data.Rows)
        {
            InfoPanel.Children.Add(Label(label));
            InfoPanel.Children.Add(Value(value));
        }

        if (data.Gps is { } gps)
        {
            InfoPanel.Children.Add(Label("GPS coordinates"));
            var box = Value(gps.Text);
            box.ToolTip = "Double-click to show the place on Google Maps. Right-click for other maps.";
            box.MouseDoubleClick += (_, _) => OpenHostUrl(gps.MapsUrl, null);
            box.ContextMenuOpening += (_, _) => box.ContextMenu = MapMenu(gps);
            InfoPanel.Children.Add(box);
        }

        if (data.Ai is { } ai)
        {
            Section();
            AddText(ai.PromptLabel, ai.Prompt);
            AddText("Negative prompt", ai.Negative);
            AddText("Seed", ai.Seed);
        }

        if (data.Web is { } web)
        {
            Section();
            AddText("Zone ID", web.ZoneText);
            AddUrl("Host URL", web.HostUrl);
            AddUrl("Referrer URL", web.ReferrerUrl);
        }

        InfoScroll.ScrollToTop();
    }

    private void Section() => InfoPanel.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(0x38, 0x38, 0x38)), Margin = new Thickness(0, 10, 0, 2) });

    private void AddText(string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        InfoPanel.Children.Add(Label(label));
        InfoPanel.Children.Add(Value(value));
    }

    /// <summary>A web address: double-click opens it in the default browser, right-click lists the installed browsers and Copy (as the Host URL in the corner).</summary>
    private void AddUrl(string label, string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        InfoPanel.Children.Add(Label(label));
        var box = Value(url);
        if (WebBrowsers.IsWebAddress(url))
        {
            box.ToolTip = "Double-click to open the address in the default browser. Right-click for the browsers.";
            box.MouseDoubleClick += (_, _) => OpenHostUrl(url, null);
            box.ContextMenuOpening += (_, _) =>
                box.ContextMenu = WebUrlMenu.Build(url, OpenHostUrl, text => { try { Clipboard.SetText(text); } catch { } }, "A double-click does the same", null);
        }
        InfoPanel.Children.Add(box);
    }

    private ContextMenu MapMenu(GpsPosition gps)
    {
        var menu = new ContextMenu();
        foreach (var (header, site) in new[] { ("Show on Google Maps", "google"), ("OpenStreetMap", "osm"), ("Bing Maps", "bing"), ("Waze", "waze"),
                                               ("Apple Maps", "apple"), ("HERE WeGo", "here"), ("MapQuest", "mapquest") })
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => OpenHostUrl(gps.UrlFor(site), null);
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var copy = new MenuItem { Header = "Copy coordinates" };
        copy.Click += (_, _) => { try { Clipboard.SetText(gps.Text); } catch { } };
        menu.Items.Add(copy);
        return menu;
    }

    private static TextBlock Label(string text, double top = 8) =>
        new() { Text = text, FontSize = 11, Foreground = LabelBrush, Margin = new Thickness(0, top, 0, 0) };

    /// <summary>A read-only text box without a frame: wrapped like text, but the user can select and copy from it.</summary>
    private static TextBox Value(string text, FontWeight? weight = null, double size = 13, Thickness? margin = null) =>
        new()
        {
            Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Foreground = TextBrush, FontSize = size, FontWeight = weight ?? FontWeights.Normal, Padding = new Thickness(0), Margin = margin ?? new Thickness(0, 1, 0, 0),
            Focusable = true, IsTabStop = false, SelectionBrush = new SolidColorBrush(Color.FromRgb(0x2B, 0x6C, 0xB0)),
        };
}
