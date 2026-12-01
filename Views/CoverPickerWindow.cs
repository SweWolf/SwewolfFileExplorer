using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// "Scrape for Pictures": the pictures the online sources have for a song or an album, shown as they arrive (<see cref="OnlineCovers.ScrapeAsync"/>
/// runs in the background). Each tile shows the picture, its title, which source found it and its size in pixels. A click chooses a tile,
/// a double-click or "Use This Picture" ends the window with it. Built in code.
/// </summary>
public sealed class CoverPickerWindow : Window
{
    private readonly WrapPanel _tiles = new() { Margin = new Thickness(8) };
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _use = new() { Content = "Use This Picture", Width = 150, IsEnabled = false, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
    private readonly CancellationTokenSource _cts = new();
    private Border? _selected;
    private int _count;

    /// <summary>The picture chosen (null when the window was closed without choosing).</summary>
    public byte[]? ChosenBytes { get; private set; }

    private CoverPickerWindow(string heading)
    {
        Title = "Scrape for Pictures - " + heading;
        Width = 960; Height = 680; MinWidth = 520; MinHeight = 400;
        FontSize = 13;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UseLayoutRounding = true;

        var close = new Button { Content = "Close", Width = 150 };
        close.Click += (_, _) => Close();
        _use.Click += (_, _) => Choose();

        var buttons = new DockPanel { Margin = new Thickness(12, 8, 12, 12), LastChildFill = true };
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(_use);
        right.Children.Add(close);
        DockPanel.SetDock(right, Dock.Right);
        buttons.Children.Add(right);
        buttons.Children.Add(_status);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _tiles };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(buttons, 1);
        grid.Children.Add(scroll);
        grid.Children.Add(buttons);
        Content = grid;

        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        Closed += (_, _) => _cts.Cancel();
    }

    private void AddCandidate(OnlineCovers.CoverCandidate c, ImageSource image)
    {
        _count++;
        var size = c.Width > 0 ? $"{c.Width} x {c.Height}" : "size unknown";
        var tile = new Border
        {
            Width = 196, Margin = new Thickness(4), Padding = new Thickness(6),
            BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent,
            Cursor = Cursors.Hand, Tag = c,
        };
        var panel = new StackPanel();
        panel.Children.Add(new Image { Source = image, Width = 180, Height = 180, Stretch = Stretch.Uniform });
        panel.Children.Add(new TextBlock { Text = c.Title, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxHeight = 36, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.Title });
        panel.Children.Add(new TextBlock { Text = $"{c.Source}  -  {c.Kind}", Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        panel.Children.Add(new TextBlock { Text = size, Opacity = 0.7, FontSize = 12 });
        tile.Child = panel;

        // Right-click: the picture in the regular picture viewer, maximized with its title bar (not full screen).
        var menu = new ContextMenu();
        var view = new MenuItem { Header = "View in Normal Size" };
        view.Click += (_, _) => ViewFullSize(c);
        menu.Items.Add(view);
        tile.ContextMenu = menu;
        tile.PreviewMouseRightButtonDown += (_, _) => Select(tile);
        tile.MouseLeftButtonDown += (_, e) =>
        {
            Select(tile);
            if (e.ClickCount >= 2) Choose();
        };
        _tiles.Children.Add(tile);
    }

    private void ViewFullSize(OnlineCovers.CoverCandidate c)
    {
        try
        {
            var b = c.Bytes;
            string ext = b.Length > 4 && b[0] == 0x89 && b[1] == 'P' ? ".png"
                       : b.Length > 3 && b[0] == 'G' && b[1] == 'I' ? ".gif"
                       : b.Length > 12 && b[0] == 'R' && b[8] == 'W' ? ".webp"
                       : ".jpg";
            var name = string.Concat(c.Title.Select(ch => System.IO.Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch)).Trim();
            if (name.Length == 0) name = "Picture";
            if (name.Length > 60) name = name[..60];
            var file = ArchiveSupport.SaveToTemp(name + " (" + c.Source + ")" + ext, b);
            new PictureViewerWindow(new[] { file }, file) { Owner = this, StartInWindow = true, StartNormalSize = true }.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Cannot show the picture: " + ex.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Select(Border tile)
    {
        if (_selected != null) _selected.BorderBrush = Brushes.Transparent;
        _selected = tile;
        tile.BorderBrush = (Brush)SystemColors.AccentColorBrush;
        _use.IsEnabled = true;
    }

    private void Choose()
    {
        if (_selected?.Tag is not OnlineCovers.CoverCandidate c) return;
        ChosenBytes = c.Bytes;
        DialogResult = true;
    }

    /// <summary>Opens the window, starts the search and waits for the user. Returns the picture chosen, or null.</summary>
    public static byte[]? Pick(Window owner, string heading, IReadOnlyList<OnlineCovers.AlbumQuery> queries, byte[]? current = null)
    {
        var window = new CoverPickerWindow(heading) { Owner = owner };
        window._status.Text = "Looking for pictures...";

        void Report(OnlineCovers.CoverCandidate c)
        {
            // Decoded here, on the background thread; the window only adds the finished tile.
            var image = ThumbnailLoader.LoadBytes(c.Bytes, 360);
            if (image == null) return;
            window.Dispatcher.BeginInvoke(() =>
            {
                window.AddCandidate(c, image);
                window._status.Text = $"{window._count} picture{(window._count == 1 ? "" : "s")} found so far...";
            });
        }

        void Status(string text) => window.Dispatcher.BeginInvoke(() =>
        {
            if (window._cts.IsCancellationRequested) return;
            window._status.Text = window._count == 0 ? text : $"{window._count} found so far. {text}";
        });

        // The picture the file has now comes first, so it can be compared with the new ones (and kept by closing the window).
        if (current != null && ThumbnailLoader.LoadBytes(current, 360) is { } now)
        {
            int w = 0, h = 0;
            try
            {
                var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(new System.IO.MemoryStream(current),
                    System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0];
                w = frame.PixelWidth; h = frame.PixelHeight;
            }
            catch { }
            window.AddCandidate(new OnlineCovers.CoverCandidate("Shown now", "The current picture", "Current", current, w, h), now);
            window._count--;   // not one of the pictures found
        }

        _ = Task.Run(async () =>
        {
            var failures = new List<string>();
            try { failures = await OnlineCovers.ScrapeAsync(queries, Report, Status, window._cts.Token); }
            catch (Exception ex) { LogFiles.AppendWarning("Cover scrape failed: " + ex.Message); }
            _ = window.Dispatcher.BeginInvoke(() =>
            {
                if (window._cts.IsCancellationRequested) return;
                var problem = failures.Count > 0 ? " " + string.Join("; ", failures) + ": try again in a minute." : "";
                window._status.Text = window._count == 0
                    ? "No pictures were found." + problem
                    : $"Done: {window._count} picture{(window._count == 1 ? "" : "s")} found. Click one, then Use This Picture." + problem;
            });
        });

        window.ShowDialog();
        return window.ChosenBytes;
    }
}
