using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer;

/// <summary>
/// Using the program with a game controller (Helpers/Gamepad.cs). The buttons press the keys a keyboard user would, so
/// they also work in menus, dialogs and the picture viewer. What this file adds is for the main window: the focus is put
/// in the list or the tree where the arrow keys are of use, and a few buttons mean something of their own there.
/// </summary>
public partial class MainWindow
{
    private Gamepad? _gamepad;

    private void StartGamepad()
    {
        _gamepad = new Gamepad(() => AppSettingsStore.Current.UseGamepad, GamepadPressed);
        Closed += (_, _) => _gamepad.Stop();
    }

    private void GamepadPressed(GamepadButton button)
    {
        // The main window itself, with no menu open: elsewhere (a dialog, a menu, the viewer) the buttons are plain keys.
        bool inWindow = IsActive && Keyboard.FocusedElement is not (MenuItem or System.Windows.Controls.ContextMenu);

        switch (button)
        {
            case GamepadButton.Up: GamepadArrow(Key.Up, inWindow); break;
            case GamepadButton.Down: GamepadArrow(Key.Down, inWindow); break;
            case GamepadButton.Left: GamepadArrow(Key.Left, inWindow); break;
            case GamepadButton.Right: GamepadArrow(Key.Right, inWindow); break;
            case GamepadButton.LeftShoulder: GamepadArrow(Key.PageUp, inWindow); break;
            case GamepadButton.RightShoulder: GamepadArrow(Key.PageDown, inWindow); break;

            case GamepadButton.A:
                // In the tree Enter does nothing: A goes on to the files of the folder, or opens the node when there are none.
                if (inWindow && NavigationTree.IsKeyboardFocusWithin)
                {
                    if (!FocusListItem()) Gamepad.Tap(Key.Right);
                }
                else if (!(inWindow && NothingChosen() && FocusContent())) Gamepad.Tap(Key.Enter);
                break;

            case GamepadButton.B:
                // Up one folder, unless there is something to close first.
                if (inWindow && FilterBar.Visibility != Visibility.Visible && !VM.InSearch
                    && !AddressBar.IsKeyboardFocusWithin && !FilterBox.IsKeyboardFocusWithin)
                {
                    if (VM.UpCommand.CanExecute(null)) VM.UpCommand.Execute(null);
                }
                else Gamepad.Tap(Key.Escape);
                break;

            case GamepadButton.X:
                if (inWindow && NothingChosen()) FocusContent();
                Gamepad.Tap(Key.Apps);   // the right-click menu
                break;

            case GamepadButton.Y:
                if (inWindow)
                {
                    // Between the folder tree and the files.
                    if (!NavigationTree.IsKeyboardFocusWithin) { if (!FocusTreeItem()) FocusListItem(); }
                    else FocusListItem();
                }
                else if (!IsActive) Gamepad.Tap(Key.Tab);   // a dialog: the next button or box
                break;

            case GamepadButton.View:
                if (inWindow && VM.BackCommand.CanExecute(null)) VM.BackCommand.Execute(null);
                break;
        }
    }

    private void GamepadArrow(Key key, bool inWindow)
    {
        if (inWindow && NothingChosen())
        {
            // A file that is highlighted already only lacks the focus (the viewer was just closed): the press moves on from it.
            // With nothing highlighted (just started, another folder was opened) the first press only shows where one is.
            bool highlighted = DrivesListView.IsVisible ? DrivesListView.SelectedItem != null : FileListView.SelectedItem != null;
            if (FocusContent() && !highlighted) return;
        }
        Gamepad.Tap(key);
    }

    /// <summary>The focus is nowhere the arrow keys are of use: on nothing, the window, a list with no item in focus, or
    /// something no longer shown (a drive that was opened keeps the focus although the drive list is gone).</summary>
    private bool NothingChosen() =>
        Keyboard.FocusedElement is null or Window || Keyboard.FocusedElement == FileListView
        || Keyboard.FocusedElement == DrivesListView || Keyboard.FocusedElement == NavigationTree
        || Keyboard.FocusedElement is UIElement { IsVisible: false };

    private bool FocusContent() => FocusListItem() || FocusTreeItem();

    /// <summary>Puts the focus on the chosen (else the first) file, or drive on This PC. False when there is none.</summary>
    private bool FocusListItem()
    {
        ListView list = DrivesListView.IsVisible ? DrivesListView : FileListView;
        if (!list.IsVisible || list.Items.Count == 0) return false;

        if (list.SelectedIndex < 0) list.SelectedIndex = 0;
        list.ScrollIntoView(list.SelectedItem);
        list.UpdateLayout();
        return list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListViewItem item && item.Focus();
    }

    /// <summary>Puts the focus on the tree's selected folder, or its first. False when the tree is hidden.</summary>
    private bool FocusTreeItem()
    {
        if (!NavigationTree.IsVisible) return false;
        var item = FindTreeItem(NavigationTree, selected: true) ?? FindTreeItem(NavigationTree, selected: false);
        if (item == null) return false;
        item.BringIntoView();
        return item.Focus();
    }

    private static TreeViewItem? FindTreeItem(DependencyObject parent, bool selected)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TreeViewItem item && (!selected || item.IsSelected)) return item;
            if (FindTreeItem(child, selected) is { } found) return found;
        }
        return null;
    }
}
