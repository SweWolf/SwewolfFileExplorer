using System.IO;
using System.Windows;
using SwewolfFileExplorer.Helpers;
using SwewolfFileExplorer.ViewModels;
using SwewolfFileExplorer.Views;

namespace SwewolfFileExplorer;

/// <summary>
/// "Mirror to Folder...": in the right-click menus of the list and the tree, for a web folder (see <see cref="WebFolder"/>). The questions are
/// <see cref="MirrorWindow"/>, the work is <see cref="WebMirror"/> with the usual progress window and Cancel; afterwards one message says
/// how it went and offers to open the target folder in a new tab. Plan: C:\Users\uffew\.claude\plans\let-s-start-planning-one-giggly-wadler.md.
/// </summary>
public partial class MainWindow
{
    private bool _mirroring;

    /// <summary>The web folder the list's menu would mirror: the folder row clicked, else the folder shown (empty area). Null = nothing to mirror.</summary>
    private string? ListMirrorSource()
    {
        if (_menuMode == ListMenuMode.FolderRow && FileListView.SelectedItem is FileItemViewModel { IsDirectory: true } row && WebFolder.IsWebPath(row.FullPath))
            return row.FullPath;
        if (_menuMode == ListMenuMode.Empty && VM.HasFolder && WebFolder.IsWebPath(VM.CurrentPath))
            return VM.CurrentPath;
        return null;
    }

    private void CtxMirror_Click(object sender, RoutedEventArgs e)
    {
        if (ListMirrorSource() is { } source) _ = MirrorAsync(source);
    }

    private void TreeCtxMirror_Click(object sender, RoutedEventArgs e)
    {
        if (_treeMenuNode != null && WebFolder.IsWebPath(_treeMenuNode.FullPath)) _ = MirrorAsync(_treeMenuNode.FullPath);
    }

    private async Task MirrorAsync(string source)
    {
        if (_mirroring)
        {
            MessageBox.Show(this, "A mirror is running already. Wait until it is finished, or cancel it.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = MirrorWindow.Ask(this, WebFolder.Normalize(source));
        if (dialog == null) return;

        try { Directory.CreateDirectory(dialog.FolderPath); }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot make the folder \"{dialog.FolderPath}\": {ex.Message}", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var options = new MirrorOptions
        {
            Source = WebFolder.Normalize(source), Target = dialog.FolderPath, Subfolders = dialog.Subfolders,
            Existing = dialog.Existing, Since = dialog.Since,
        };

        _mirroring = true;
        MirrorResult? mirror = null;
        try
        {
            var target = Path.GetFileName(dialog.FolderPath.TrimEnd('\\', '/'));
            if (string.IsNullOrEmpty(target)) target = dialog.FolderPath;
            await FolderTabViewModel.RunWithProgressAsync(async (progress, token) =>
            {
                mirror = await WebMirror.RunAsync(options, progress, token);
                return new TransferResult(mirror.Downloaded.Select(p => (options.Source, p)).ToList(), mirror.Failed, mirror.Canceled, mirror.Planned);
            }, "Mirroring", "", dialog.FolderPath, heading: $"Mirroring '{WebFolder.NameOf(options.Source)}' to '{target}'");
        }
        finally { _mirroring = false; }

        if (mirror == null) return;
        FileUndo.Clear();   // nothing here can be undone with Ctrl+Z
        if (!mirror.Canceled && mirror.Failed.Count == 0) WebMirror.MarkFinished(options.Source);
        if (dialog.Sound) WebMirror.PlayDoneSound();

        bool problems = mirror.Failed.Count > 0;
        if (mirror.Canceled && mirror.Downloaded.Count == 0)
        {
            FlashTitle($"{BaseTitle} - Mirror canceled");
            return;
        }
        var answer = MessageBox.Show(this, WebMirror.ReportText(mirror, dialog.FolderPath, askToOpen: true), AppInfo.Name, MessageBoxButton.YesNo,
                                     problems ? MessageBoxImage.Warning : MessageBoxImage.Information, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        if (mirror.Downloaded.Count > 0) ShowFolderInTab(dialog.FolderPath, mirror.Downloaded);
        else VM.OpenNewTab(dialog.FolderPath, activate: true);
    }
}
