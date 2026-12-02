using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace SwewolfFileExplorer.Helpers;

/// <summary>
/// The right-click menus of the Fluent theme are tall (a menu item is about 35 px high). Every item of a menu (not the items of the menu
/// bar itself) is made <see cref="ReducePerItem"/> pixel(s) lower: half a pixel is taken off at the top and at the bottom, as a negative
/// margin, so the theme's own style and template are left alone (a style of our own for <c>MenuItem</c> would replace them: the same
/// trap as for buttons, see "Dark mode" in CLAUDE.md). Menus made in code are covered too. Change the constant to change the spacing.
/// </summary>
public static class MenuSpacing
{
    /// <summary>How many pixels lower every menu item gets.</summary>
    public const double ReducePerItem = 4.0;

    private static readonly ConditionalWeakTable<MenuItem, object> Done = new();

    /// <summary>Call once at the start of the program.</summary>
    public static void Install()
    {
        // Loaded is not raised for the items of a menu that is only measured in a popup, so the menus are looked at when they open:
        // a right-click menu (its items) and a submenu of an item in such a menu (Send to ...).
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((s, _) =>
        {
            var menu = (ContextMenu)s;
            Apply(menu);
            // The icon column is measured after the menu is on screen.
            menu.Dispatcher.BeginInvoke(() => AlignSubmenuHeaders(menu), System.Windows.Threading.DispatcherPriority.Loaded);
        }));
        EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.SubmenuOpenedEvent, new RoutedEventHandler((s, e) =>
        {
            if (s is MenuItem owner && e.OriginalSource == owner && IsInContextMenu(owner)) Apply(owner);
        }));
    }

    private static bool IsInContextMenu(MenuItem item)
    {
        for (ItemsControl? parent = ItemsControl.ItemsControlFromItemContainer(item); parent != null; )
        {
            if (parent is ContextMenu) return true;
            parent = parent is MenuItem mi ? ItemsControl.ItemsControlFromItemContainer(mi) : null;
        }
        return false;
    }

    /// <summary>
    /// The Fluent theme gives the plain items of a menu a column for icons and check marks, shared by the items (as wide as the widest one), but an
    /// item that has a submenu ("Send to") does not take part: its text sits to the left of all the others (measured: 36 px against 62 px in a menu with
    /// icons). The text of such items is moved right by the difference. Worked out from the real positions each time the menu opens, so it is right
    /// whatever icons the menu has and when the theme's own template is changed.
    /// </summary>
    private static void AlignSubmenuHeaders(ContextMenu menu)
    {
        try
        {
            TextBlock? reference = null;
            foreach (var entry in menu.Items)
                if (entry is MenuItem { HasItems: false, IsVisible: true, Header: string h } plain && FindText(plain, h) is { } tb) { reference = tb; break; }
            if (reference == null) return;
            double referenceX = reference.TransformToAncestor(menu).Transform(new Point(0, 0)).X;

            foreach (var entry in menu.Items)
            {
                if (entry is not MenuItem { HasItems: true, IsVisible: true, Header: string h } sub || FindText(sub, h) is not { } text) continue;
                double delta = referenceX - text.TransformToAncestor(menu).Transform(new Point(0, 0)).X;
                if (Math.Abs(delta) < 0.5) continue;
                var m = text.Margin;
                text.Margin = new Thickness(Math.Max(0, m.Left + delta), m.Top, m.Right, m.Bottom);
            }
        }
        catch { /* a menu that is closing again: nothing to align */ }
    }

    private static TextBlock? FindText(System.Windows.DependencyObject parent, string text)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock tb && tb.Text == text) return tb;
            if (FindText(child, text) is { } found) return found;
        }
        return null;
    }

    private static void Apply(ItemsControl menu)
    {
        foreach (var entry in menu.Items)
        {
            if (entry is not MenuItem item || Done.TryGetValue(item, out _)) continue;   // a separator, or already done (menu opened again)
            Done.Add(item, new object());
            var m = item.Margin;
            item.Margin = new Thickness(m.Left, m.Top - ReducePerItem / 2, m.Right, m.Bottom - ReducePerItem / 2);
        }
    }
}
