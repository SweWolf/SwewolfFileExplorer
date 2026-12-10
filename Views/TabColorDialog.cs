using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// "Select color for this tab...": twelve ready colors and a box for any #RRGGBB, with a preview of the tab (text in black or white,
/// whichever contrasts: <see cref="TabColors"/>). Built in code.
/// </summary>
public sealed class TabColorDialog : Window
{
    private readonly TextBox _hex = new() { Width = 110, Padding = new Thickness(6, 4, 6, 4), MaxLength = 7, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly Border _preview = new() { CornerRadius = new CornerRadius(6, 6, 0, 0), Padding = new Thickness(14, 6, 14, 7), MinWidth = 160, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _previewText = new() { FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _problem = new() { Foreground = Brushes.IndianRed, MinHeight = 20, Margin = new Thickness(0, 4, 0, 0) };
    private readonly List<(Border Swatch, Color Color)> _swatches = new();

    private string? _result;
    private readonly Brush? _textOn;   // set: the color is a text color, previewed on this background (the Custom style)

    public TabColorDialog(string? current, string tabTitle, string windowTitle = "Tab color", string heading = "Choose a color for this tab:", Brush? textOn = null)
    {
        _textOn = textOn;
        Title = windowTitle;
        FontSize = 14;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        UseLayoutRounding = true;

        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = heading, Margin = new Thickness(0, 0, 0, 10) });

        var grid = new UniformGrid { Columns = 10 };
        foreach (var hex in TabColors.Palette)
        {
            var color = TabColors.Parse(hex)!.Value;
            var swatch = new Border
            {
                Width = 40, Height = 30, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(4),
                Background = TabColors.Brush(color), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent,
                Cursor = Cursors.Hand, ToolTip = hex,
            };
            swatch.PreviewMouseLeftButtonDown += (_, e) =>
            {
                _hex.Text = hex;
                if (e.ClickCount >= 2) { e.Handled = true; Accept(); }   // a double-click is also OK
            };
            _swatches.Add((swatch, color));
            grid.Children.Add(swatch);
        }
        panel.Children.Add(grid);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(new TextBlock { Text = "Or type a color (#RRGGBB):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        row.Children.Add(_hex);
        var browse = new Button
        {
            Content = "Show color", Padding = new Thickness(14, 4, 14, 4), Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Show the Windows color window, with the full palette. There you can pick any color, or type its red, green and blue values. Some of the ready colors above are in its custom squares.",
        };
        browse.Click += (_, _) =>
        {
            var start = TabColors.Parse(_hex.Text) ?? Colors.DodgerBlue;
            if (ColorPicker.Pick(this, start) is { } picked) _hex.Text = TabColors.ToHex(picked);
        };
        row.Children.Add(browse);
        panel.Children.Add(row);
        panel.Children.Add(_problem);

        _previewText.Text = tabTitle;
        _preview.Child = _previewText;
        panel.Children.Add(new TextBlock { Text = "Preview:", Margin = new Thickness(0, 6, 0, 4), Opacity = 0.7 });
        panel.Children.Add(_preview);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var ok = new Button { Content = "OK", MinWidth = 96, Padding = new Thickness(16, 6, 16, 6), IsDefault = true };
        ok.SetResourceReference(Control.BorderBrushProperty, SystemColors.AccentColorBrushKey);   // the default button shows it, as in the other dialogs
        ok.BorderThickness = new Thickness(2);
        var cancel = new Button { Content = "Cancel", MinWidth = 96, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        Content = panel;

        _hex.TextChanged += (_, _) => UpdatePreview();
        ok.Click += (_, _) => Accept();
        Loaded += (_, _) => { _hex.Focus(); _hex.SelectAll(); };

        _hex.Text = TabColors.Parse(current) is { } cur ? TabColors.ToHex(cur) : TabColors.DefaultChoice;
        UpdatePreview();
    }

    private void Accept()
    {
        if (TabColors.Parse(_hex.Text) is not { } c) { _problem.Text = "Type a color as #RRGGBB, for example #1565C0."; _hex.Focus(); return; }
        _result = TabColors.ToHex(c);
        DialogResult = true;
    }

    private void UpdatePreview()
    {
        _problem.Text = "";
        var color = TabColors.Parse(_hex.Text);
        foreach (var (swatch, c) in _swatches)
        {
            bool on = color is { } x && x == c;
            swatch.BorderBrush = on ? (Brush)FindResource(SystemColors.AccentColorBrushKey) : Brushes.Transparent;
        }
        if (color is not { } col)
        {
            _preview.Background = Brushes.Transparent;
            _previewText.Foreground = (Brush)FindResource(SystemColors.ControlTextBrushKey);
            return;
        }
        if (_textOn != null) { _preview.Background = _textOn; _previewText.Foreground = TabColors.Brush(col); return; }
        _preview.Background = TabColors.Brush(col);
        _previewText.Foreground = TabColors.Brush(TabColors.TextFor(col));
    }

    /// <summary>Asks; returns the chosen color as "#RRGGBB", or null if the user canceled.</summary>
    public static string? Ask(Window? owner, string? current, string tabTitle, string windowTitle = "Tab color", string heading = "Choose a color for this tab:", Brush? textOn = null)
    {
        var dlg = new TabColorDialog(current, tabTitle, windowTitle, heading, textOn) { Owner = owner is { IsVisible: true } ? owner : null };
        if (dlg.Owner == null) dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dlg.ShowDialog() == true ? dlg._result : null;
    }
}
