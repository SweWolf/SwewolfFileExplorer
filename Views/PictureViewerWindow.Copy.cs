using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwewolfFileExplorer.Views;

// "Copy Picture" in the right-click menu (Ctrl+C): the picture as it is shown (an unsaved turn included) goes to the clipboard as a picture, so it
// can be pasted into Paint, Word, a chat ... The PNG form is added too, so transparency stays. When the picture is an unturned file on the disk the
// file itself is on the clipboard as well (as a copy): pasting into a folder (here or in Windows Explorer) then gives the file. A picture inside a
// compressed file only goes as a picture. An animated GIF goes as its first frame (and as the file).
public partial class PictureViewerWindow
{
    private void MenuCopy_Click(object sender, RoutedEventArgs e) => CopyPicture();

    private void CopyPicture()
    {
        if (_picture == null || _closed || _files.Count == 0) return;

        try
        {
            BitmapSource bitmap = _picture.Image;
            int turns = ((_quarterTurns % 4) + 4) % 4;
            if (turns != 0)
            {
                var turned = new TransformedBitmap(bitmap, new RotateTransform(90 * turns));
                turned.Freeze();
                bitmap = turned;
            }

            var data = new DataObject();
            data.SetImage(bitmap);

            var png = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            encoder.Save(png);
            data.SetData("PNG", png);

            string path = CurrentPath;
            if (turns == 0 && !IsPlaylist && File.Exists(path))
            {
                data.SetFileDropList(new StringCollection { path });
                data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(1)));   // 1 = copy, never a cut
            }

            Clipboard.SetDataObject(data, true);
            ShowOverlay("Picture copied");
        }
        catch (Exception ex)
        {
            ShowOverlay("The picture could not be copied:\n" + ex.Message);
        }
    }
}
