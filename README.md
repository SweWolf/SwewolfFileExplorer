# SweWolf File Explorer

A Windows file manager with tabs, a folder tree, bookmarks and a details pane. It copies, moves and deletes in the background with a progress window and **Cancel**, takes back your last file operation with **Ctrl+Z**, looks inside zip, RAR and 7z files like folders, and remembers what you have read, rated and tagged.

![SweWolf File Explorer showing a folder of videos with tabs, the folder tree and the details pane](Assets/Screenshot.png)

---

## Features

- **Tabs, workspaces and sessions**: open as many folders in tabs as you like (they shrink and then scroll, with a list of all tabs), give a tab a color of its own or move it to a new window, save the open tabs as a **workspace**, or let a **session** remember them all the time. Saved ones are listed in the **Workspace** and **Session** menus and managed in their own windows (rename, shortcut, move to a USB stick)
- **Folder tree** with **Bookmarks** (folders, files, web addresses; groups are sub-folders), the usual places, **This PC** with a list of your drives, and a tree root you can set to any folder
- **Fast and safe file work**: copy, move and delete run in the background with progress, **Cancel**, and a clear question when a name is taken (**Replace**, **Keep both**, **Keep both, rename old**, **Skip**). Identical files are not copied again. Files go to the Recycle Bin, and the question says when something cannot
- **Search** (**Ctrl+Shift+F**): find files and folders in any folders or all drives, by name (words, `OR`, `ext:jpg`, `*` and `?`, "phrases", approximate matching), type, date, size and hidden state. Results stream into a new tab, with a **Location** column and a list of folders to skip. **Content** finds words inside text files, Word, Excel and PowerPoint files, LibreOffice and OpenOffice files, RTF, PDF files and the prompts of AI pictures
- **Search for folders**: a small window that finds a folder by name, tag or date below the folder you are in, as you type, and jumps to it in the tree. The tree can also **hide parents** and show only the folder you work in and what is below it, and **Tab** in the address bar suggests folders, as in the Command Prompt
- **Icons view**: show the files as tiles with pictures, covers and video thumbnails (one size, **Ctrl + wheel** to change it; the file names under the pictures can be hidden)
- **Protected folders**: copy, delete, rename and create in a folder such as Program Files by continuing as the administrator, after Windows' own question
- **Undo** (**Ctrl+Z** or the button in the information line): delete, rename, move, copy and new folder or file, one step back. Nothing is overwritten or guessed
- **Drag and drop** to and from other programs, with the right-button menu (**Copy here**, **Move here**, **Create shortcut Here**). A file dropped on a program starts it, after a security question
- **Archives as folders**: zip, cbz, RAR, cbr, 7z, cab, tar and gz are read in place, also inside each other. 7-Zip is used for the formats that .NET cannot read. **Disc images**: `.iso` files can be browsed too, a video DVD image plays in the player, and **Mount disc image** makes Windows show an image as a drive
- **Audio CDs**: titles, artists and the cover come from MusicBrainz, and **Rip** saves the tracks as MP3, FLAC or M4A (checked by reading each track twice). **Eject** is in the drive's menu
- **Album covers from the internet**: a music file with no picture of its own gets its cover from the Cover Art Archive (MusicBrainz), iTunes or, with your own token, Discogs. It is shown as the folder picture and the preview, and can be saved as a hidden `Folder.jpg`. **Scrape for pictures...** lets you choose among all the pictures found, and a folder can be left out. This asks those web sites for the artist and album of your music files, and it can be turned off in **Tools > Settings > Scrapers**
- **File buttons**: **Cut**, **Copy**, **Paste**, **Rename** and **Delete** as small buttons in the information line, with **View clipboard contents...** and **Open Recycle Bin** on their right-click menus
- **Pictures**: a full-screen viewer with slide show, zoom, rotation that can be saved, next-folder browsing, a choice of transitions, and **Show information** (**I**) with the details, the prompt of AI pictures and where the picture came from. It shows JPEG, PNG, GIF and WebP (both animated), SVG, Photoshop (PSD, PSB), JPEG XL, HEIC (iPhone photos), AVIF and the previews inside NEF and DNG photos
- **Video and music** play in **SweWolf Media Player** when it is found (in the same folder as the Explorer, or in a sibling folder called `SwewolfMediaPlayer`). Otherwise Windows' own program is used. The **Play bar** plays a whole list (slide show, repeat, demo, intro or random order), and M3U playlists open like folders and can be edited. Tracks of an audio CD (`.cda`) play too
- **Details pane**: a preview, details of the file, the plot from a Kodi or Jellyfin `.nfo` file (which you can edit, view as a web page, or download from TMDB with your own free key), prompt and seed of AI pictures (ComfyUI, Automatic1111, Wan2GP), a map pin for pictures and videos with a position, and where a downloaded file came from
- **Read marks, ratings and tags**: unread files are shown in bold, you give files and folders a rating (1 to 10) and an expectation, folders can have tags. This is kept in SQLite files, and on a USB drive it travels with the drive
- **Columns and sorting per folder**, with columns that fit their text, and extra columns such as length, bitrate, dimensions and product version
- **Filter** the list as you type (**Ctrl+F**), **type-ahead** in the list and the tree, and a forgiving address bar that understands quotes, `d:/folder`, `%APPDATA%` and `shell:startup`
- **Rename many at once**: select several files or several folders and press **F2** for name patterns (`*` and `?`), find and replace, and letter case, with a live preview. Nothing is renamed unless every name is fine, and one Undo takes it back
- **Related files follow**: when you rename or move a video or music file, its subtitles, poster and `.nfo` file can come along
- **Safety**: a security question before a program starts, and **Send to VirusTotal** (a hash lookup, or an upload if you add your own free API key)
- **Looks and menus**: Light, Dark, System, **Cyber Cyan** and **Custom** (your own text color) styles, your own names and icons for file types, and a choice of which right-click menu items are shown
- **Help** (**Help > SweWolf File Explorer Help**, F1): a complete user guide

---

## Requirements

- **Windows 10 / 11**, 64-bit
- **.NET 10 Desktop Runtime** ([download](https://dotnet.microsoft.com/download)), unless you use the standalone EXE, which needs nothing installed
- Optional, each adds something:
  - **SweWolf Media Player** for video and music
  - **7-Zip** for RAR, 7z, cab and tar files
  - **FFmpeg** (`ffmpeg.exe` next to the application or on the PATH) for a preview frame of videos Windows cannot show
  - **ImageMagick** for HDR JPEG XL pictures (without it, Windows' own codec is used)
  - **HEIF Image Extensions** and **HEVC Video Extensions** (Microsoft Store) for HEIC pictures, and **AV1 Video Extension** for AVIF, if Windows does not have them already

---

## Usage

Start the program and open a folder in the tree or type its path in the address bar (**F6**). Double-click opens a file, **F2** renames, **Delete** deletes, **Ctrl+C**, **Ctrl+X** and **Ctrl+V** work as in Windows Explorer, and **Ctrl+Z** takes back the last operation. Right-click anything for its menu, and **More options** shows the full Windows menu.

For all the details, press **F1** in the application or see [docs/help.md](docs/help.md).

### Command Line

```
SwewolfFileExplorer.exe "D:\Photos"               opens the folder, as the top of the tree
SwewolfFileExplorer.exe "D:\Photos\a.jpg"         shows the picture in the viewer only
SwewolfFileExplorer.exe "D:\Music\song.mp3"       opens the folder and selects the file
SwewolfFileExplorer.exe "C:\...\My Session.json"  opens a saved workspace or session
SwewolfFileExplorer.exe --open-last-picture "D:\Photos"  shows the newest picture of the folder in the viewer
SwewolfFileExplorer.exe /select,"D:\Music\song.mp3"  opens the folder and selects the item, as Windows Explorer does
```

---

## Built With

- [.NET 10 / WPF](https://dotnet.microsoft.com/)
- [TagLibSharp](https://github.com/mono/taglib-sharp): tags, covers and lengths of music, video and pictures
- [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/): read marks, ratings and folder settings
- [PdfPig](https://github.com/UglyToad/PdfPig): the text of PDF files for the content search
- [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia) and [SkiaSharp](https://github.com/mono/SkiaSharp): SVG pictures
- [Pandoc](https://pandoc.org/): builds the help file from Markdown

---

## License

[MIT License](LICENSE)

## Support

All of my software is completely free to use. If this application is useful to you and you would like to support future updates, you can [buy me a coffee on Ko-fi](https://ko-fi.com/swewolfsoftware). No pressure at all!

[![Ko-fi](https://img.shields.io/badge/Ko--fi-Buy%20me%20a%20coffee-ff5e5b?logo=ko-fi&logoColor=white)](https://ko-fi.com/swewolfsoftware)

---

*Developed by [SweWolf](https://github.com/SweWolf)*

