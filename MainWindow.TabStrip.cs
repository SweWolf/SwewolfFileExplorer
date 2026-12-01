using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SwewolfFileExplorer.Views;

namespace SwewolfFileExplorer;

/// <summary>
/// The tab strip when there are many tabs (2026-12-01): the tabs shrink to a minimum width (<see cref="TabStripPanel"/>), and when they still
/// do not fit the strip scrolls (mouse wheel, the arrows at its ends) and a list of all the tabs is offered. The arrows and the list only show
/// while the tabs overflow. The tab that becomes the active one is always scrolled into view.
/// </summary>
public partial class MainWindow
{
    private TabStripPanel? _tabPanel;

    private void TabStrip_Loaded(object sender, RoutedEventArgs e)
    {
        if (_tabPanel != null) return;
        _tabPanel = FindChild<TabStripPanel>(TabStrip);
        if (_tabPanel == null) return;
        _tabPanel.StateChanged += (_, _) => FitTabStrip();
        FitTabStrip();
    }

    private void TabArea_SizeChanged(object sender, SizeChangedEventArgs e) => FitTabStrip();

    /// <summary>Works out whether the tabs overflow, shows or hides the arrows and the list button, and gives the strip the room that is left.</summary>
    private void FitTabStrip()
    {
        if (_tabPanel == null || TabArea.ActualWidth <= 0) return;

        double Wide(FrameworkElement b)
        {
            bool was = b.Visibility == Visibility.Collapsed;
            if (was) b.Visibility = Visibility.Visible;
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double w = b.DesiredSize.Width + b.Margin.Left + b.Margin.Right;
            if (was) b.Visibility = Visibility.Collapsed;
            return w;
        }

        double plus = Wide(NewTabButton);
        double extras = Wide(TabScrollLeft) + Wide(TabScrollRight) + Wide(TabListButton);
        const double chrome = 6;   // the list box's own border and padding

        // Overflow is decided against the room WITHOUT the arrows, so showing them cannot make it flip back and forth.
        bool overflow = _tabPanel.MinTotal > TabArea.ActualWidth - plus - chrome;

        var vis = overflow ? Visibility.Visible : Visibility.Collapsed;
        if (TabScrollLeft.Visibility != vis)  TabScrollLeft.Visibility = vis;
        if (TabScrollRight.Visibility != vis) TabScrollRight.Visibility = vis;
        if (TabListButton.Visibility != vis)  TabListButton.Visibility = vis;
        TabScrollLeft.IsEnabled  = _tabPanel.CanScrollLeft;
        TabScrollRight.IsEnabled = _tabPanel.CanScrollRight;

        double room = Math.Max(60, TabArea.ActualWidth - plus - (overflow ? extras : 0) - chrome);
        if (Math.Abs(TabStrip.MaxWidth - room) > 0.5 || double.IsInfinity(TabStrip.MaxWidth)) TabStrip.MaxWidth = room;
    }

    private void TabScroll_Click(object sender, RoutedEventArgs e)
    {
        if (_tabPanel == null || sender is not Button { Tag: string dir }) return;
        _tabPanel.ScrollBy(int.Parse(dir) * 200);
    }

    private void TabStrip_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_tabPanel is not { IsOverflowing: true }) return;
        _tabPanel.ScrollBy(-e.Delta);   // wheel down = to the right, as in a browser's tab strip
        e.Handled = true;
    }

    /// <summary>Another tab became the active one (also a new one): scroll it into view once its container exists.</summary>
    private void TabStrip_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_tabPanel == null || TabStrip.SelectedItem == null) return;
            if (TabStrip.ItemContainerGenerator.ContainerFromItem(TabStrip.SelectedItem) is UIElement box)
            {
                _tabPanel.UpdateLayout();
                _tabPanel.EnsureVisible(box);
            }
        });
    }

    /// <summary>The list of all tabs (only shown when they overflow): the active one is checked, a click makes a tab the active one.</summary>
    private void TabList_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = TabListButton,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            // A menu takes its font from its PlacementTarget, and the list button has the icon font (Segoe Fluent Icons): the names came out as boxes.
            FontFamily = FontFamily,
            FontSize = FontSize,
        };
        foreach (var tab in VM.Tabs)
        {
            var t = tab;
            var item = new MenuItem
            {
                Header = t.Title.Replace("_", "__"),   // an underscore would be taken as an access key
                IsCheckable = false,
                IsChecked = t == VM.ActiveTab,
                ToolTip = t.CurrentPath,
            };
            item.Click += (_, _) => VM.ActiveTab = t;
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
