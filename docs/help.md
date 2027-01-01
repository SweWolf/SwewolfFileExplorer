# SweWolf File Explorer Help

SweWolf File Explorer is a file manager for Windows. It looks and works much like Windows
Explorer, with tabs, a folder tree and a list of files, and adds things Explorer does not
have: it remembers which files you have opened, shows a picture viewer and a slide show, browses
archives like folders, and shows a preview, a plot or the prompt of an AI picture under the list.

## Contents

- [Getting Started](#getting-started)
- [The Main Window](#the-main-window)
- [Tabs](#tabs)
- [The Folder tree](#the-folder-tree)
- [This PC and Drives](#this-pc-and-drives)
- [The File List](#the-file-list)
  - [Columns](#columns)
  - [Sorting](#sorting)
  - [Icons View](#icons-view)
  - [Filtering the List](#filtering-the-list)
  - [Searching](#searching)
  - [Typing a Name](#typing-a-name)
  - [Selecting Files](#selecting-files)
  - [Hidden Items](#hidden-items)
  - [File Name Extensions](#file-name-extensions)
- [Checking a File on VirusTotal](#checking-a-file-on-virustotal)
- [The Details Pane](#the-details-pane)
- [Opening Files](#opening-files)
- [Ripping an Audio CD](#ripping-an-audio-cd)
- [Right-Click Menus](#right-click-menus)
- [Copying, Moving and Deleting](#copying-moving-and-deleting)
  - [Undo](#undo)
  - [Folders That Need Administrator permission](#folders-that-need-administrator-permission)
- [Renaming](#renaming)
- [Creating Things](#creating-things)
- [Shortcuts](#shortcuts)
- [Archives](#archives)
- [Playlists](#playlists)
- [Bookmarks](#bookmarks)
- [Workspaces and Sessions](#workspaces-and-sessions)
- [The Picture viewer](#the-picture-viewer)
- [The Play Bar](#the-play-bar)
- [What You Have Read, Ratings and Tags](#what-you-have-read-ratings-and-tags)
- [Dragging and Dropping](#dragging-and-dropping)
- [Starting programs](#starting-programs)
- [Settings](#settings)
  - [Your Own File type Names and Icons](#your-own-file-type-names-and-icons)
- [Starting from the Command Line](#starting-from-the-command-line)
- [Keyboard Shortcuts](#keyboard-shortcuts)
- [Game Controller](#game-controller)
- [Log Files](#log-files)
- [Troubleshooting](#troubleshooting)

## Getting Started

### What You Need

- Windows 10 or Windows 11, 64-bit.
- Nothing else is required. A few features use free programs when they are installed:

| Feature | Program |
|---|---|
| Browsing RAR, 7z, cab, gz and tar files | [7-Zip](https://www.7-zip.org) |
| JPEG XL pictures (`.jxl`) | [ImageMagick](https://imagemagick.org) (or Windows' own JPEG XL Image Extension) |
| HEIC and AVIF pictures (new in version 1.6.0) | **HEIF Image Extensions** and **HEVC Video Extensions** (for AVIF: **AV1 Video Extension**) from the Microsoft Store, if Windows does not have them already |
| Preview pictures of videos Windows cannot show | [FFmpeg](https://ffmpeg.org) (`ffmpeg.exe` next to the program or on the PATH) |
| Playing music and video, and the Play bar for them | SweWolf Media Player (a sibling program) |
| **File Info Viewer** in the right-click menus, which shows everything about a file | File Info Viewer (a sibling program) |

SweWolf Media Player and File Info Viewer are looked for next to this program, and then in a folder
next to it with their own name (`..\SwewolfMediaPlayer`, `..\FileInfoViewer`). If a program is missing, the feature that
needs it says so, and everything else keeps working. If **File Info Viewer** is not found, its
menu item still shows; clicking it says where to download the program (https://github.com/SweWolf/FileInfoViewer) and offers to open that page.

### Your First Minutes

1. The program starts on **This PC**: the drives of your computer are listed. Double-click a
   drive, or click a folder in the tree on the left.
2. The files of the folder are shown in the list. Press **Enter** or double-click a file to open it.
3. Click **Folders** in the toolbar if you also want to see the folders in the list. They are
   always in the tree. With **Folders** off, compressed files (`.zip` and others) and playlists
   (`.m3u`) are left out of the list too; a link under the list shows them for that folder. To keep
   them in the list all the time, right-click **Folders** *(new in version 1.4.0)* and check **Always show compressed files**
   and/or **Always show playlists**.
4. Right-click a file or folder to see what you can do with it.

## The Main Window

From top to bottom:

- **The menu bar:** Tools, Workspace, Session and Help.
- **The tab strip:** one tab per folder you have open.
- **The toolbar:** Back, Forward, Up, the address bar, **Go**, Refresh, and the buttons
  **Tree**, **Folders**, **.ext**, **Sort** (new in version 1.4.0), **Icons** (new in version 1.1.0), **New folder**, **Play**, **Filter**, **Search** and **...** (new in version 1.2.0).
- **The folder tree** on the left, with its own header (Sort by, and an **x** that hides the tree).
- **The file list** in the middle.
- **The details pane** under the list: the line "File 14/17", and below it details, a preview picture and more.

The window always starts maximized. The tree and the details pane can be made bigger or smaller by
dragging the line next to them.

### The Address bar

Type or paste a path and press **Enter**. Quotes around a path are ignored, so you can paste a
path copied from Windows Explorer as it is. You can also type:

- Windows variables such as `%APPDATA%`, `%TEMP%` or `%USERPROFILE%`, also with a path after them.
- Names like `shell:startup`, `shell:sendto`, `shell:downloads` or `shell:fonts`.
- A path inside an archive: `D:\Photos\Trip.zip\Day 1`.

The arrow button of the address bar *(new in version 1.6.0)* lists the special folders (`%APPDATA%`, `%TEMP%`, Start Menu, Startup,
SendTo and more), so you do not have to remember their names.

**Esc** in the address bar puts the folder shown back in the box and moves the focus to the list.
**F6** moves the focus to the address bar and selects its text.

**Tab** *(new in version 1.3.0)* suggests a folder, as in the Command Prompt. Type the first letters of a folder name after the last
backslash and press Tab: the box shows the first folder that starts with them. Press Tab again for the next
one, **Shift+Tab** to go back; after the last one it starts again from the first. Only folders are suggested
(not files, compressed files or playlists). Letters with no backslash are looked up in the folder you are in.
Press **Enter** to go to the folder. If you would rather have Tab move to the next control, turn off
**Tools > Settings > General > Address bar > Use the tab key in the address bar to suggest folders**.

### Font Size

Hold **Ctrl** and turn the mouse wheel over the list or over the tree to make its text bigger or
smaller. **Ctrl+Plus** and **Ctrl+Minus** do the same (for the tree when it has the focus, else for
the list), and **Ctrl+0** brings the text back to the normal size (14). The list and the tree have
separate sizes, and both are remembered.

## Tabs

- **Ctrl+T** or the **+** button opens a new tab. A new tab always starts on **This PC**. **Ctrl+N** opens a new window instead, whatever **When the program is started again** is set to.
- **Ctrl+W** or **Ctrl+F4** closes the tab. **Ctrl+Shift+T** brings back the last closed tab, with its history.
- **Ctrl+Tab** and **Ctrl+Shift+Tab** move to the next and previous tab.
- A middle-click on a tab closes it. A middle-click on a folder opens it in a new tab.
- Right-click a tab, or press **F2** with a tab selected, to give it a name of your own with
  **Rename tab...**. This changes only the text on the tab. **Reset tab name** brings back the
  name of the folder.
- The right-click menu of a tab also has **Close tab**, **Close other tabs**, **Close tabs to the left**,
  **Close tabs to the right** and **Duplicate tab**. The tab you clicked stays and becomes the active one;
  **Ctrl+Shift+T** brings the closed tabs back, one at a time. **Duplicate tab** opens the same folder (with the
  same tree root and tab name) in a new tab next to it.
- *(New in version 1.6.0.)* The same menu has **Move tab to new window**, which moves the tab to a window of its own, and
  **Select color for this tab...** / **Reset color for this tab**. The whole tab takes the color, and the text turns black or white
  to stay readable. The color is saved in workspaces and sessions.
- Right-click the **+** button (new in version 1.2.0) to see your bookmarked folders, listed by their full path in alphabetical order.
  Click one to open it in a new tab. A folder that is not available (for example a disk that is not connected) is grey.
  The last item, **Bookmark the current folder**, adds the folder of the active tab to your bookmarks (**Ctrl+D** does the same).

The active tab is shown in bold, with a colored line on top.

*(New in version 1.4.0.)* With many tabs, or a narrow window, the tabs get narrower (the long names first) and the titles are cut with "...". When even that is not enough, the strip scrolls: turn the mouse wheel over it, or use the **<** and **>** buttons at its ends. The **List of all tabs** button after the **+** button shows every tab in a menu; click one to go to it. The three buttons only show while the tabs do not fit, and the active tab is always kept in view.

## The Folder tree

The tree starts with **Bookmarks**, **Quick Access** (Desktop, Downloads, Documents, Pictures,
Music and Videos) and **This PC**.

- Click a folder to open it. The tree follows you when you open a folder in any other way.
- **Sort by** sorts the subfolders of the folder you are in (Name, Date created, Date modified,
  ascending or descending). The triangle button next to it turns the order around. The choice is
  remembered for each folder.
- Folders with the Hidden or System attribute are not listed. A line under the tree says "N hidden
  folders (click to show)".
- Under the tree you see the **Status** of the folder (see
  [What You Have Read](#what-you-have-read-ratings-and-tags)), its **Rating** and **Expectation**
  when it has them, its **Tags**, and a picture of the folder when it has one. Right-click the folder
  picture for **Choose folder picture...**, **No folder picture** or **Use automatic folder picture**. Its small **x** hides it,
  and a small button brings it back. While the picture is hidden, or the whole tree is hidden, and nothing is selected
  in the file list, the folder picture is shown in the details pane instead, where the preview of a file goes. Click it to
  open it in the picture viewer.
- **Set as tree root:** right-click a folder in the tree to make it the top of the tree (also
  possible for an archive). Up and Backspace then stop there. **Reset tree root** brings back the normal tree.
- Press **F8**, or click the **x** in the tree's header, to hide the tree. While it is hidden, a button at the far left of the toolbar (before Back) shows it again, and so does **F8**.
- **Hide parents** *(new in version 1.3.0)*: the tree icon above the tree, next to the magnifier, is pressed by default: the tree shows
  everything, as always. Click it to turn it off, and the tree shows only a few folders: the top of the
  tree and what is below it. **Bookmarks**, **Quick Access**, **This PC** and the folders above the top are hidden.
  The top is the folder you are in if you have opened it in the tree (its subfolders show), otherwise
  its parent (so the folder and its siblings show). Open a folder in the tree (the arrow, the right arrow key or
  a double-click) and it becomes the top; close the top and its parent becomes the top. Clicking a folder or
  using the up and down arrow keys in the tree hides nothing. The **Up** button also shows the parent again, and
  at the top of a drive it goes to This PC, which shows the full tree. Press the icon again to see everything.
  **Tools > Settings > Menus > Folder tree > Start with the Full Folder tree** decides how the icon starts
  the next time the program opens. A tree root you set yourself (**Set as tree root**) wins over this.

Typing a letter in the tree selects the next visible folder that starts with it.

### Searching for Folders

Click the magnifier button in the tree's header, or right-click a folder in the tree and choose
**Search for folders** *(new in version 1.3.0)*, to find a folder by its name, its tags or its dates. A small window opens beside the main window and
starts reading the folders below the folder you are in (or the one you right-clicked). It keeps
what it reads in memory only, and you can start typing at once.

- **Name:** the grid shows the folders whose names fit, and gets shorter as you type. Several words
  must all be in the name, in any order; quotes keep words together, and a capital OR between words
  finds either. A word without a star is looked for anywhere in the name; `lisa*` finds names that
  start with it, `*lisa` names that end with it, and `?` is any one letter. **Approximate matching**
  ignores capitals, accents and punctuation and counts W as V and Z as S, also with a star (`lisato*` finds "Lisa Tonn").
- **Name / Tags** *(new in version 1.4.0)* **/ Name and tags** *(new in version 1.6.0)*: the box next to the text box chooses whether you search by the name of a folder, by
  its tags (the tags you set with **Set tags...**), or by either: **Name and tags** finds a folder when its name or one of its tags fits. **Exclude folders from the search** leaves out the folders of your list from
  **Tools > Settings > Search**.
- **Look in:** the folder to look in. Type a folder and press Enter, or use the three dots. The
  button next to it reads the folders again (F5).
- **Open a folder:** double-click it, or press Enter (with nothing selected, Enter takes the first
  folder in the grid). The tab you are in goes there and the tree follows. **Ctrl+Enter**, or
  **Open in new tab** in the right-click menu, opens it in a new tab. **Set as tree root** and **Open in new tab as tree root**
  (right-click menu) also make the folder the top of the tree. The window closes when the
  folder opens; check **Keep this window open after opening a folder** (under the grid) if you want
  to try another folder at once. Esc closes it.
- **More options:** whether hidden folders are shown, and a date range for the date a folder was
  **created** or **modified**. The date columns show by themselves when you use a date; **Show Date
  Columns** turns them on or off. A folder's modified date changes only when something directly inside it
  is added, removed or renamed, so the created date is usually the more useful one.
- Only real folders are found: not compressed files, playlists or anything inside them. Folders
  you excluded in **Tools > Settings > Search** are skipped when that option is on. Click a column
  header to sort the grid. The columns are as wide as their longest text. Drag a column header to put the
  columns in another order, for example **Location** first; the window remembers the order. At most 5,000
  folders are shown; type more to narrow it down.

## This PC and Drives

Click **This PC** in the tree to see your drives in a list of their own, as in Windows Explorer:
**Name**, **Type**, **File system**, **Total size**, **Free space** and **Tracking data location**
(see below). Double-click a drive to open it. Right-click a drive for **Open**, **Open in new tab**, **Open in Windows
Explorer**, the two tracking data items (**Store tracking data (read marks, folder options, ratings...) locally on this drive** and **Clean up tracking data**), **Properties** and **More options**. A drive that you connect or remove
shows up or goes by itself within a couple of seconds; **F5** does it at once and also reads the free space again.

**CD and DVD drives** (new in version 1.1.0) have **Eject** in their right-click menu (in the tree and in this list). On an audio CD,
**Look up this disc again** asks MusicBrainz for the titles and the cover again. A disc is also checked again by itself once a
day when you use it. Nothing that writes (cut, delete, rename, paste, new folder) is shown in the menus for a disc, because it is
read-only.

### Where the Tracking Data Is Kept

What the program remembers about your files (read marks, ratings, sort orders, column choices and so on, see
[What You Have Read](#what-you-have-read-ratings-and-tags)) is kept in one database on this computer. The column
**Tracking data location** says where it is kept for each drive: **This Computer** or **This drive**.

- A **USB drive, memory card or other removable drive** always keeps it on the drive itself, in the hidden folder
  `.SweWolfFileExplorerData`, so it follows the drive to other computers. The item is shown checked and greyed.
- For any other drive, right-click it and choose **Store Tracking Data (Read Marks, Folder Options, Ratings...)
  Locally on This drive**. You are asked first. **Yes** moves what is remembered for the drive to the drive, **No**
  keeps new data on the drive but leaves the old data on this computer (it is not used for the drive any more), and
  **Cancel** changes nothing.
- Choose the item again to go back. The data is then moved back to this computer (it is stored there with the drive
  letter, so it only fits the drive while it keeps that letter), and the folder on the drive is renamed
  `.SweWolfFileExplorerData_BAK` as a backup. Nothing is deleted.

### Cleaning Up the Tracking Data of a Drive

If you delete, rename or move files and folders outside this program (for example in Windows Explorer), what the
program remembers about them stays behind. Right-click a drive and choose **Clean up tracking data** to remove it.
You are asked to confirm first. The program then looks at everything it remembers for that drive and removes the
records of files and folders that no longer exist. Files that are still there are never touched, and neither are
the files and folders themselves. The ratings and read marks of a file that you moved or renamed outside the program
are lost, because the program cannot know where it went.

- A copy of the tracking data is saved before anything is removed, in a **Backups** folder next to the data file
  (`cleanup-<date and time>.db`). The last 5 are kept.
- A file inside a compressed file counts as there as long as the compressed file is.
- If the drive is not ready, or looks empty, nothing is checked. If more than half of the records would be removed,
  you are asked once more, because the drive may be missing something that did not come up.
- When it is done, a message tells you how many records were removed. **Cancel** while it checks changes nothing.

## The File List

Press **Enter** or double-click to open a file or folder. **Backspace** goes up one folder in the list, and
**Alt+Up** goes up one folder from anywhere (the tree, the list, the address bar); from the root of a drive it goes to
**This PC**, and **Alt+Left** then takes you back to the drive. **Alt+Left** and **Alt+Right**
go back and forward. **F5** reads the folder again. The tooltips of the toolbar buttons Back, Forward, Up and
Refresh name the folder they go to.

The list is also kept up to date by itself: when another program creates, changes or deletes a
file in the folder, the list follows, and your selection stays.

### Columns

Right-click a column header to choose which columns are shown: Name, Date modified, Date created,
Type, Size, and more. **More...** opens a window where you can also set the order and widths.

Some columns are hidden until you choose them:

- **Artist, Title and # (Track number)** of music files. The track numbers are right-aligned.
- **Length, Bitrate and Dimensions** of music, videos and pictures.
- **Video bitrate and Audio bitrate** *(new in version 1.4.0)* of videos. The audio bitrate is that of the audio, and the video bitrate is the rest of the file (the whole file minus the audio).
- **Date taken** of pictures: the date and time the camera or phone stored inside the picture. Unlike Date modified it does not change when you edit or copy the file. Pictures that have none (screenshots, pictures edited by some programs, pictures sent by messaging apps) show nothing. The **Details** block under the list shows it too, above Date modified.
- **Product name and Product version** of programs and libraries.
- **Rating and expectation** (they appear when you set a value).

Dates and times are written the way your Windows regional settings say.

The columns fit their text by themselves. Right-click a column header and choose **Size all columns to fit** to fit them again after you have dragged a width.

*(New in version 1.4.0.)* The **Sort** button in the toolbar (left of **Icons**) opens a menu with the columns and **Ascending** / **Descending**. It is the way to sort in the Icons view, which has no column headers. Press **Ctrl+Num \*** (the asterisk on the numeric keypad) to make every column as wide as its text.

The columns and the order are remembered **for each folder**, and a folder without its own choice
uses the one of the nearest folder above it that has one. In the column menu:

- **Forget the columns of this folder** removes the choice of the folder.
- **Use these columns as the default** uses the shown columns for every folder that has no choice of its own.
- **Use these columns and sort order in all subfolders** gives all folders below this one the same.

### Sorting

Click a column header to sort by it, and click again to turn the order around. A sort you choose is remembered for that folder.

### Icons View

*(New in version 1.1.0.)* The **Icons** button in the toolbar (after **.ext**) shows the files as tiles with a picture instead of as a
list with columns. Pictures show themselves, music shows its cover, and videos and documents show the thumbnail that Windows makes
(or a frame of the video if Windows has none). A folder shows its folder picture, if it has one. The pictures appear as you scroll,
so a folder with thousands of files opens at once. Everything else works as in the list: selection, sorting, the filter, the menus,
drag and drop and the details pane.

- **Size:** hold **Ctrl** and turn the mouse wheel over the list, or press **Ctrl+Plus**, **Ctrl+Minus** and **Ctrl+0**. The size is remembered.
- **Sorting:** there are no column headers in this view, so the right-click menu of the list starts with **Sort by**.
- **Arrow keys, Home, End, Page Up and Page Down** move between the tiles.

Press **Icons** again to go back to the list.

### Filtering the List

Click **Filter** or press **Ctrl+F** to show the filter bar above the list. (With the bar already open,
**Ctrl+F** only moves the focus back to the text box and selects the text; the **Filter** button closes the bar.) What you type shows
only the files whose names contain it, anywhere in the name. With several words, every word must
be in the name. The **Clear** button empties all the filter fields, and the **X** at the right end closes
the bar. **Esc** clears the text, and a second **Esc** closes the bar. You can also press
**Esc** with the focus in the list or the tree to close the bar.

A word with `*` or `?` has to fit the whole name, as in Windows: `file*` finds names that start with
file, `*.txt` names that end in .txt. Quotes keep words together as a phrase. **OR** (in capitals) and **ext:** (new in version 1.2.0) work
as in the Search window: `cat OR dog` shows names with either word, and `ext:jpg OR ext:png` shows those two kinds of files. The **&asymp;** box to the
right of the text box turns on approximate matching, as in the Search window: capitals, accents, spaces
and punctuation are ignored, W counts as V and Z as S, and a doubled letter counts once, so `shuter island` finds `Shutter Island.mkv`.

The bar also has a **Modified** choice: **Later than** or **Earlier than** shows a date box and a time box
(hours and minutes, written as Windows writes the time, with AM or PM if your settings use it). The
list shows only the items modified after or before that moment; an item modified at exactly that
minute is included. Later than starts at 00:00 and Earlier than at 23:59, so the whole chosen day is
included until you change the time. In the time box the Up and Down arrows or the mouse wheel change
the minutes, and Page Up and Page Down the hours. **Any date** turns the date filter off. The **Rating** choice filters by your rating: **Any rating**, **At least**, **Exactly**,
**At most** or **Unrated only**, with a number box (1 to 10). All the filters work together.

### Searching

*(New in version 1.1.0.)* Click **Search** or press **Ctrl+Shift+F** to look for files and folders in other folders too. (The **Filter** bar
above only works on the folder you are in.) The Search window asks:

- **Look in:** the folder to search. It starts with the folder you are in. Leave it empty to search all
  local drives, and separate several folders with a semicolon (;). **Include subfolders** is checked by default.
- **Name:** every word must be in the name, in any order and in any case. A word with `*` or `?` must fit
  the whole name, as in Windows (`*.ico` finds names that end in .ico, `alpha*` names that start with alpha, `*alpha*` names that
  have it anywhere). Quotes (`"summer holiday"`) keep words together as a phrase. Only names are searched, not what is inside the files.
  *(New in version 1.2.0.)* As in Windows Explorer, **OR** (in capitals, on its own) finds names that fit either side: `cat OR dog`, and `big cat OR dog` means
  "big and cat" or "dog". **ext:** finds files with that extension (`ext:jpg`, also `ext:.jpg`), and folders never match it, so
  `holiday ext:jpg OR ext:png` finds the pictures with holiday in the name. With Approximate matching on, `ext:jpg` also finds `.jpeg`.
  A lowercase `or`, or `OR` and `ext:` inside quotes, are ordinary text.
- **Content** *(new in version 1.3.0)*: words that must be inside the file, in any order and in any case. **OR** and quotes work as in the Name box
  (`cat OR dog`, `"summer holiday"`); `*` and `?` are ordinary characters here. A content search finds files only, so **Search for** is
  locked to Files only. It reads **text files**, **Word, Excel and PowerPoint files** (docx, xlsx, pptx and their macro and template forms) and
  **LibreOffice and OpenOffice files** (odt, ods, odp, odg, their templates, the flat XML forms fodt, fods, fodp and fodg, and the old sxw, sxc and sxi), **RTF files** (rtf), **PDF files** (text that the PDF holds, and its title, author, subject and keywords), and **the prompt, negative prompt and seed of AI pictures and videos** (PNG from ComfyUI, Automatic1111, Forge and
  Fooocus; MP4 from Wan2GP). Without anything else only the known types (text files such as txt, md, log, cs, xml, html, json, csv,
  ini, srt and nfo, the Office, LibreOffice, RTF and PDF files and PNG pictures) are looked into. In an Office file the text of the document, its headers, footers and notes is read
  (an Excel sheet: its text cells, not its numbers), and the words may be in different parts of the file. Old Word, Excel and PowerPoint files (doc, xls, ppt)
  and password-protected files are not read. Check **Look in all file types** (it shows when the box has text) to read every file that looks like
  text, or name the file type in the Name box: `*.mp3`, `*.m*` and `ext:log` all do (`*.*` does not, as it means every type). Letters like å, ä and ö are found however the file codes them: UTF-8,
  UTF-16, old ANSI files, `&aring;` and `&#229;` in HTML and XML, `å` in JSON, and å written as a plus a ring. Files over 50 MB and cloud files that are not
  on this computer are not read (the status line says how many). A search by content can take a long time on a big drive, so narrow it with a folder,
  a file type or a date. A PDF that is only scanned pictures has no text to find (there is no text recognition), and a password-protected PDF cannot be read. Not searched yet: the tags and comments of music and video files, and what is inside archives.
- **Approximate matching** (under the Name box, it also applies to Content): capitals, accents (å, ä, ö, é become a, a, o, e; the German ß becomes s), spaces, dots, underscores and other
  punctuation are ignored, W counts as V and Z as S (`wolvo` finds `Volvo`), and a letter written twice or more in a row counts once, so `shuter island` finds `Shutter Island (2010).mkv` and
  `svenska alvar` finds `Svenska Älvar.txt`. Digits count as they are. Only the name is compared, never the extension. A word with `*` or `?` still has to
  fit the whole name, but `*.jpg` then also finds `.jpeg` (and `htm` / `html`, `tif` / `tiff`, `mpg` / `mpeg`, `mid` / `midi`, `yml` / `yaml`,
  `aif` / `aiff`); so `mis *.jpg` means "approximately mis, and a JPEG". Letters of other alphabets (Japanese, Cyrillic ...) are not handled.
- **Search for:** **Files and folders**, **Files only** or **Folders only**; and **Visible items only**,
  **Visible and hidden items** or **Hidden items only**. A hidden folder is not entered unless hidden items are included.
- **Date modified** and **Date created**: a **From** and a **To** date. Leave one empty for no limit on that side; the last day is included.
- **Size:** **At least**, **At most** or **Between** (two numbers), with the unit KB, MB or GB. A decimal such as 1.5 works,
  and the unit can also be typed after the number (`1.5GB`). Both ends are included, and 1 MB is 1,048,576 bytes, as Windows counts.
  A folder has no size, so with a size set only files are searched ("Search for" is locked to **Files only**; **Any size** unlocks it).
  **At most** 0 KB finds empty files.

- **Exclude folders from the search:** leaves folders out of the search, which can make a search on a big drive much faster (a Python
  environment or a folder with hundreds of thousands of small files can take minutes). When it is checked, a list shows with the folders
  to skip, one per line: a **full path** (`C:\MyFolder`: that folder and everything below it) or just a **name** (`node_modules`:
  every folder with that name, anywhere). The list starts as it is in **Tools > Settings > Search**. You can edit it for this search only, or
  press **Save as my standard list** to keep your changes there. **Add folder...** picks a folder with the folder dialog. The folder you search in is
  never skipped, only what lies below it. The search bar says how many excluded folders were skipped.

- **Stop after finding [number] Items:** ends the search when that many items are found. They are the first ones found,
  not the best ones, so it is for a quick look ("is there anything like this?") and not for "the 1,000 newest". The search bar says
  "Stopped after N items". Without it a search still ends at 50,000 items.

Compressed files (zip, RAR, 7z and so on) are not searched inside, but a compressed file is found by its own name.

Click **Search** in the window and the results open in a **new tab** (named "Search: ..."), so the rest of
the program stays free to use while the search goes on. The items appear as they are found, with the
number found shown above the list, and **Stop** stops the search (what was found stays; **Esc** does the same). When a search is over, the button turns into **Close**, which closes the tab (so does a second **Esc**); it waits one second before it works, so a click meant for Stop does not close the results by accident. A search that
finds more than 50,000 items stops there: narrow it to see the rest. Folders reached through a link
(junction or symbolic link) are not followed.

The results are an ordinary list with an extra **Location** column that says which folder each item is in.
Open, rename, copy, rate, drag, preview and everything else works as in a folder, with these differences:

- **Delete always asks first** in search results, whatever "Don't ask again" says.
- Opening a folder in the results opens it in another tab, so the results stay.
- **Open file location** in the right-click menu shows an item in its own folder, in a new tab.
- Paste and New folder are off (there is no folder). Click a folder in the tree to leave the results.
- **F5** (or the Refresh button) runs the same search again in the same tab: the list is cleared and filled again, and a search that is still going is restarted. **New search...** in the bar above the list starts another search in a new tab.

### Typing a Name

With the list or the tree in focus, type the first letters of a name to jump to it. Type the same
letter again to go on to the next name that starts with it.

### Hidden Items

Files and folders with the Hidden or System attribute are not listed. The line "N hidden items
(click to show)" under the list shows them for the folder you are in, faded.

**Hide** and **Unhide** (new in version 1.1.0) are in the right-click menu of the list, under the two Rename items. They set or
clear the Hidden attribute of the selected files and folders (the System attribute is not touched). The item says **Unhide** when
every selected item is hidden already. **Ctrl+Z** takes it back.

When you select every file shown (**Ctrl+A**) and the folder has hidden items that are not shown, a red
**Warning: N hidden items not selected** appears next to that link: a copy or move of the selection leaves
those items out. Show the hidden items first if you want them included. **Tools > Settings > Files > Hidden files**
can turn the warning off.

### Selecting Files

**Ctrl+A** selects all the items of the list, wherever the focus is (except in a text box, where it selects the text).
The line under the list says what is selected: "File 14/17" for one item, and for several "7 of 62 files selected"
(or "items", when the list also has folders).

*(New in version 1.2.0.)* The **...** button at the right end of the toolbar has **Select all**, **Select none** and
**Invert selection**, as in Windows Explorer.

### File Name Extensions

The **.ext** button in the toolbar shows or hides the extensions of known file types (`.txt`,
`.jpg` and so on). The same choice is in **Tools > Settings**. Extensions of special Windows file
types such as `.lnk` are never shown (this can be turned off in the settings). Right-click the **.ext** button for
check marks for that choice and for the folder tree (below).

The folder tree lists packed files (`.zip` and others) and playlists (`.m3u`) next to the folders, and always shows
their extension, so you can tell they are files. To hide it there too, uncheck **Always Show Extensions for Files in the Folder
Tree** in **Tools > Settings > Files**. The tree then follows the same rules as the list. A file keeps its extension if a
folder or another file would get the same name.

## Checking a File on VirusTotal

Right-click a file and choose **Send to VirusTotal** (it has a group of its own in the menu, below
**Add to Bookmarks**). The program works out the file's SHA-256 fingerprint and opens
[VirusTotal](https://www.virustotal.com)'s page for that fingerprint in your web browser. There you see what
the virus scanners say about the file.

- **Nothing is uploaded**, and no account or key is needed: only the fingerprint is sent. A big file takes a
  moment to work out, with a window that has **Cancel**.
- If VirusTotal has never seen the file, its page says so. That does not mean the file is safe, only that nobody has
  sent it there yet.
- It works for one file at a time, also for a file inside a compressed file (it is unpacked to a temporary folder first).

**With your own API key** (**Tools > Settings > Security > VirusTotal**; the link there takes you to VirusTotal's page
where you get a free key) the program asks VirusTotal itself and shows the answer in a message ("0 of 70 scanners
flagged this file"), with an offer to open the full report.

- If VirusTotal has never seen the file, you are asked **"Do you want to upload it, so that it is scanned?"** (Yes is the
  default, so check the file first). Anything you upload becomes visible to VirusTotal's partners and customers, so never upload private files.
  A window with **Cancel** shows while the file is sent and scanned, which can take a minute or two.
- Files up to 650 MB can be uploaded. A free key allows 4 requests a minute and 500 a day, and is meant for personal use.
  Each user needs their own key.
- The key is saved encrypted for your Windows user, not as plain text. Clear the box to remove it.

## The Details Pane

The line under the list says which item is selected ("File 14/17"), how many are selected ("7 of 62 files selected"), or how many items there are. Two small buttons at the right end scroll the list to the top and to the bottom. After **Ctrl+D** a note
appears here with the link **Go to Bookmarks now?**
Below it:

- **Details** on the left: the name of the item, and rows that fit its kind: type, size, dates,
  and for pictures, music and videos also the dimensions, length, bitrate, artist, title (for a video, the title stored inside
  the file) and so on. With several items selected you see their number and total size. Two small buttons in the corner open
  **Properties** and **File Info Viewer**.
- **A preview picture** of the selected picture, or the cover of a music file, or a frame of a
  video. Click the preview to open the picture in the picture viewer.
- **The first lines of a text file** (txt, md, xml, html, json, csv, log, ini, source code and similar) are shown in the preview as
  plain text, for HTML and XML the source. *(New in version 1.5.0.)*
- **The plot** of a video or music file, when a `.nfo` file next to it has one.
- **The prompt, negative prompt and seed** of an AI picture made by ComfyUI, Automatic1111 (also
  Forge and SD.Next) or Wan2GP. Right-click a box for **Copy** (the selected text, or all of it when nothing is
  selected) and **Copy all text**. The **Prompt** box also has **Select all Files with This Prompt**: it selects the files of the
  same type in the list that have the same prompt (spaces, punctuation and digits are ignored).
- **Where a file came from:** the Zone ID, Host URL and Referrer URL that your web browser saved
  with a downloaded file. They are also remembered, so they show even when the file has lost them.
- **Audio source:** the web page of a music file, shown under the Referrer URL. It is read from the
  file's own "audio source" tag (an MP3 from Suno has one). A Suno WAV has no such tag, but its
  comment holds the song's ID, and the page address is made from that. A Suno MP4 video has neither,
  but the song's ID is stored in its provenance data, which is used the same way. Double-click it, or
  right-click it, to open the page in your browser.
- **A map pin** when a picture or video says where it was taken. Click the pin to see the place on a
  map in your browser. Right-click the pin to choose another map site, or to copy the coordinates.

**File buttons** *(new in version 1.3.0)*: in the middle of the info line sit five small buttons, **Cut**, **Copy**,
**Paste**, **Rename** and **Delete**. They do the same as the keys and the right-click menu. They hide by themselves when the
window is too narrow for the info line. Right-click a button for **Hide file buttons**; **Paste** also has **View Clipboard
Contents...** and **Delete** has **Open Recycle Bin**, which shows the Recycle Bin in Windows Explorer. To show the buttons again
use **Tools > Settings > General > File buttons**.

The line between the list and the pane can be dragged to make the pane taller. The **x** at the
far right hides the whole pane, and the small **i** button in the info line brings it back.

### Preview Pictures of Videos and Music

For a video or music file, the preview is the first of these that exists: the picture you chose
yourself, a picture inside the file, a picture file next to it (`name-poster.jpg`, `name.jpg`
...), a poster named in its `.nfo` file, the picture Windows shows for it, a frame of the video.
Right-click the preview to **Choose preview picture...**, to choose **No preview picture**, to
**Use automatic preview picture** again, or to **Save preview picture as...**.

*(New in version 1.6.0.)* A video whose name has a dash with a space on each side can share a picture with others: when
`Holiday - part 1.mp4` has no picture file of its own (and no poster in a `.nfo` file of its own), `Holiday.jpg` or
`Holiday-poster.jpg` is used, and the same picture then serves `Holiday - part 2.mp4`.

*(New in version 1.3.0.)* For a music file, **Scrape for pictures...** (just below **Choose preview picture...**) asks every online source
(Cover Art Archive, iTunes and, with your token, Discogs) for all the pictures it has for the song's single and its
album. The artist and title come from the tags; what the tags lack is taken from the file name when it reads
`Artist - Title` (a dash with a space on each side; a track number in front, as in `01 - Artist - Title`, is skipped). This
guess is only made here, never by the automatic lookup. A window opens at once and fills while the pictures arrive; each one shows its title, which source found it
and its size in pixels. Click a picture and then **Use this picture** (or double-click it); right-click a picture and choose **View in normal size** to see it in the picture viewer, maximized with its title bar and at normal size (a small picture looks small). To stretch it to fill the window, press the numpad `*` or right-click the picture and choose **Stretch**; press F11 for full screen. The picture is saved as a
hidden file with the song's own name (`Song.jpg` beside `Song.mp3`); a picture that is there already is replaced
after you say yes (the old one goes to the Recycle Bin). If **Keep the covers** is set to **In my user account**,
you are asked first whether to write into the folder of the audio file anyway. Right-click the folder picture under the
tree and choose **Scrape for pictures...** to do the same for an album folder; the picture is saved as a hidden
`Folder.jpg`. This only works for a folder where every music file has the same artist and album.

To stop the automatic lookup for one folder (for example a folder of music you made yourself), right-click the folder
picture under the tree, or the folder in the tree, and uncheck **Look up covers online for this folder**. That
includes all the folders below it. Pictures inside the files, pictures in the folder, the ones you chose and **Scrape
for Pictures...** still work. To turn it on again, check the item in the same folder again; in a folder below it the
item tells you which folder to go to. The tree's item can be hidden in **Tools > Settings > Menus**.

For a picture file, right-click the preview and choose **Set as folder picture** to make it the picture of the folder.
**Use automatic folder picture** is there too when the folder has a choice, and takes it away.

### The Plot

Double-click the plot area of a video or music file, or right-click it and choose **Edit plot...**, to
write or change the plot. The text is saved in the `.nfo` file next to the file, which is made
when it does not exist. An existing `.nfo` file is changed carefully: only the plot changes.

When the `.nfo` file exists, the right-click menu of the plot area also has **View/Edit NFO file**, which
opens the whole file in the text editor, as a double-click on the `.nfo` file does, and **View NFO file as a web page**
(new in version 1.1.0), which shows its details (title, year, ratings, poster, cast, links, file information and everything else
in it) as a page in your web browser. The `.nfo` file itself is never changed.

**Download NFO file...** (new in version 1.1.0) is in the same menu. It looks up a movie or TV show on The Movie Database (TMDB)
and saves its details as a hidden `.nfo` file next to your video; for a TV show it also saves `tvshow.nfo` and a poster. You
need your own free TMDB API key, which you enter in **Tools > Settings > Scrapers**; if it is missing, the program offers to open
that tab. The window asks for the name, the year and the type, or you can give an IMDb ID. **Include adult** is off unless you
check it.

*(New in version 1.2.0.)* Besides the single lookup, the window offers **Look Up All Video files in This Folder That Have No .nfo File Yet**
(for TV shows: all the folders in this folder), which does the whole folder in one go. Only a certain answer is saved: exactly
one hit on TMDB must have the same title (and the same year, when the name has one; a year off by one is accepted, and the
length settles a tie). Everything else is skipped and listed afterwards. Subfolders are not searched. The pick list now also
shows the poster, the original title, the language and the length.

## Opening Files

- **Pictures** open in the picture viewer.
- **Music and videos** open in SweWolf Media Player; so do the `.cda` tracks of an audio CD. If the player is not found
  (in the same folder as this program, or in a sibling folder called `SwewolfMediaPlayer`), the program Windows has for the file opens it.
  *(New in version 1.4.0.)* **Edit with SweWolf Media Player** in the right-click menu of one video or music file opens it in the player's edit mode (a maximized window with the trim, remove and split tools open, and no automatic play). It is only shown when the player is found.
- **Archives** (zip, RAR and so on) are opened like folders. A video DVD image (`.iso`) plays in the player; see [Archives](#archives).
- **Everything else** opens in the program Windows has for it, started in the folder of the file.
- A `.nfo` file opens in a text editor (Visual Studio Code if you have it, otherwise Notepad).

**Open with...** in the right-click menu lets you choose another program. It is not shown for
programs and scripts, or for folders. **Edit** is shown for the types that have an edit command
(for example `.bat` and `.cmd` files), and opens the file in its editor.

## Ripping an Audio CD

While an audio CD is shown (open the CD drive), a **Rip** button appears in the toolbar, to the right of **Play**.
It copies the tracks of the disc to music files on your disk.

1. **Select the tracks** you want in the list. If no track is selected, all tracks are ripped, from top to bottom.
2. Click **Rip**. A window asks:
   - **File type**: **MP3**, **FLAC (lossless)** or **M4A (AAC)**, and the **Quality** of that type.
   - **Verify the rip by reading each track twice**: slower (about twice as long), but it finds read problems on
     scratched discs. It is checked by default.
   - **Output folder**: type a folder or use **Browse...**. A folder that does not exist yet is made.

   - When only some of the tracks are selected, two buttons let you choose between **all tracks** of the disc and **the selected tracks**
     (the selected ones are chosen to begin with).

   What you choose is remembered for next time. **OK** starts the ripping, **Cancel** stops it before anything happens.
3. A progress window shows the track being ripped and has **Cancel**. The tracks that are finished stay; the one in
   progress is removed.

**File names and tags.** If the disc is known (it is looked up on MusicBrainz, see **This PC and Drives**), a file is
called `Artist - Title`, for example `Ava Max - Kings & Queens.mp3`; otherwise `Track 02`. A name that is taken gets
` (1)`, ` (2)` and so on: an existing file is never replaced. Each file gets its tags (title, artist, album, album artist,
track number and number of tracks) and the album cover as its picture, if one is known.

**How it went.** When the ripping is over, one message says either that there were **no read problems**, or which
tracks had trouble, for example "Track 7 had read problems (around 2:31). It may click or skip." It then asks whether
you want to open the output folder in a new tab. A track that needed to be read again in some places, and ended up
correct, is mentioned too, but is not a warning.

The program reads the audio from the disc itself and uses **FFmpeg** to make the files, so `ffmpeg.exe` must be next to
the program or in a folder in your PATH. Without it the **Rip** button tells you so.

**Copying tracks to a folder:** a track of an audio CD cannot be copied as a file (it is only a pointer to the audio). If you copy, drag
or send (**Move/Copy to folder**) tracks of an audio CD to a folder, the same questions appear, and the files are ripped to that folder
(it cannot be changed in the window). Moving works as copying: nothing is removed from the disc. When it is done, a message tells how it went; the folder is not offered in a new tab, but with **Move/Copy to folder** the box **Open this folder in a new tab when finished** is used.

## Right-Click Menus

Right-click a file or a folder in the list, or a folder in the tree. The menus have the same
groups, in this order: opening, cut / copy / paste and shortcuts, delete and rename, read marks, rating,
terminals, new files, properties and **More options**.

The menu of the list depends on where you click:

- **On files:** only what acts on the files (open, cut, copy, delete, rename, rating and so on). Paste, the
  terminals and the New items are not shown (Ctrl+V still works).
- **On a folder in the list:** the same as the tree's menu for that folder. **Paste** and the **New** items put
  things inside that folder.
- **On the empty part of the list, or on the info line (the strip with "File 6/7") under the list:** the menu of the
  folder shown (terminals, New items, Paste, Properties and so on). Use the info line when the list is so full
  that there is no empty part left.

**More options** (or **Shift + right-click**) shows the real Windows menu, with everything that
other programs have added to it (7-Zip, PowerRename and so on). The first time can take a few seconds.

**Send to** works like in Windows Explorer. Right-click **Send to** and choose **Edit Send To
Menu** to open the folder where its shortcuts are.

**Open in Terminal**, **Open in PowerShell** and **Open in Command Prompt** start the program in the
folder. Right-click one of them (or Shift + click) to start it as the administrator. You can hide
them in **Tools > Settings**.

## Copying, Moving and Deleting

Use **Ctrl+C**, **Ctrl+X** and **Ctrl+V**, the menus, or drag and drop. The clipboard is the one of Windows, so you can copy
files between this program and Windows Explorer.

- **Move/Copy to folder...** (**Ctrl+M**) is in the right-click menus of the list and the tree. A window asks where to: type
  or browse for a folder, or take one from your own list (**Add folder**, **Remove from list**, and arrows to put it in order).
  **Move** is chosen when it opens. It then works like Paste, with the same progress window and questions.
  Check **Open this folder in a new tab when finished** to see the result: when the move or copy is done, the folder opens
  in a new tab with the moved or copied items selected. If a tab already shows that folder, the program switches to that
  tab instead. The program remembers the checkbox. Nothing opens if you cancel. (The picture viewer's window has no such checkbox.)
- **Long copies run in the background** with a progress window and a **Cancel** button. Files
  that were finished stay; the one that was being copied is removed again.
- **When a name is taken**, you are asked: **Replace**, **Keep both**, **Keep both, rename old**, **Skip**
  or **Cancel**. "Do this for all conflicts" uses your answer for the rest.
  - **Replace** puts the old file in the Recycle Bin (a drive without one says "Replace permanently").
  - **Keep both** gives the new file a number: `Name (1).txt`.
  - **Keep both, rename old** gives the new file the name and renames the old one to `Name (old 1).txt`.
- **Delete** moves to the Recycle Bin, with a progress window for many files. Items that cannot go to the Recycle Bin
  (a network drive, a very big file) are listed in the question first.
  **Shift+Delete** deletes for good.
- **Files that belong together:** when you copy or move a video or music file, you are asked whether the files
  that belong to it by name (subtitles, poster) go along (see [Files That Belong Together](#files-that-belong-together)).
- Files you paste from a remote desktop session also work.

Cut, paste, delete and rename keep your read marks and ratings with the files.

### Undo

Right after you delete, rename, move or copy something, or make a new folder or file, a button in the info line
(next to "File 3/14") says what can be undone, for example **Undo delete (3 items)**. Click it, or press **Ctrl+Z**.
Point at the button to see the names.

- **Only the last step can be undone**, for the whole program (not one per tab). The next thing you do replaces it, and
  a step that cannot be undone empties the button. It is not kept when you close the program. You can change folder or
  tab and it is still there.
- **Delete:** the items are put back from the Recycle Bin, if they are still there. Items deleted for good (Shift+Delete,
  a drive without a Recycle Bin) cannot come back. Ratings and read marks are not brought back.
- **Rename and move:** the items get their old names and places back (a move only within one drive).
- **Copy:** what the copy made is moved to the Recycle Bin, but only while it is unchanged. A file you edited since is kept.
- **New folder, New text document:** removed again, but only while still empty or unchanged.
- Nothing is overwritten and nothing is guessed. If something cannot be undone (it is gone, its old name is taken
  again, the Recycle Bin has been emptied) it is left as it is and listed afterwards.
- A paste where a name was taken (Replace, Keep both) or that included a folder merge cannot be undone.
- Right-click the button and choose **Dismiss** *(new in version 1.6.0)* to remove the offer. **Ctrl+Z** then does nothing until the
  next file operation.

### Folders That Need Administrator permission

*(New in version 1.1.0.)* In a folder such as one under `C:\Program Files`, Windows refuses copy, delete and rename for an ordinary
program. When that happens, the program offers to do just those items as the administrator. Windows asks for your permission
(the shield question), and the work runs in a second copy of the program with the usual progress window and **Cancel**.

- It works for **Paste**, drag and drop, **Move/Copy to folder**, **Delete**, **Rename**, **New folder**, **New text document**
  and **New file from clipboard** (that one asks for the name first). A paste from a remote desktop clipboard is first saved in a
  temporary folder and then moved in the same way.
- The administrator step never overwrites: a name that is taken gets a number. **Undo** is not offered after it.
- If you answer no to Windows' question, nothing is done and the items are listed as not copied or deleted.
- **Tools > Settings > Security > Administrator permission** has a check box that shows a message box of the program first, before
  Windows asks. It is off: Windows' own question is the only one.
- A file that another program has open is not an administrator problem: the program names that program and offers **Try again** or
  **Skip**. A move to another drive checks this before it copies, so no stray copy is left behind.

## Renaming

**F2** or **Rename...** renames the selected item. For a file, the name and the extension have
separate boxes, so you do not change the extension by accident. The buttons **Upper case**, **Lower case**,
**Proper case** (every word gets a capital letter) and **Title case** (the same, but small words such as a, the, of and in stay lowercase, except first and last) change the name. A season and episode code such as s03e05 always stays lowercase. *(Title case is new in version 1.5.0.)*

### Smart Rename

For a music or video file, **Use smart name** suggests a better name:

- Music with tags: `Artist - Title`.
- Video: `Title (Year)`, and `Title - s01e02` for episodes of a series.

Untick the box to get your own name back. **Rename All Selected Music Files and Video files Using
Smart Rename** does this for all selected files at once. The **Undo** button in the info line takes
a rename back (see [Undo](#undo)).

### Renaming several files or folders

Select the files and press **F2** (or use **Rename...** or the Rename button). A window with two patterns opens, one for the name and one for the
extension, like the command prompt's `ren`. Both start as `*`, which means nothing changes. The list shows the current and the new name of
every file while you type.

- `*` keeps the rest of the old name, `?` keeps one character, anything else is written as it is.
- `*_test` adds `_test` at the end of every name. `new_*` puts `new_` in front. `???` keeps the first three characters and drops the rest.
- In the extension box, `md` gives every file the extension `.md`, `*` keeps the old extensions, and an empty box removes them.
- **Replace ... with ...** looks for text in the old names (not in the extensions) and puts other text instead; leave the second box empty to remove the text. It ignores capitals unless **Match case** is checked. For example, replace `_` with a space.
- **Letter case** changes the letters of the new names: UPPER CASE, lower case, Proper Case or Title Case. The extensions are not changed.
- The order is: replace, then the pattern, then the letter case.

**OK** is only possible when no name is wrong: a name that is not allowed, a name that a file in the folder has already, or the same new name
for two files, is shown in red and nothing is renamed until that is fixed. If music or video files are selected, the button
**Use smart names** gives them the smart names above instead. Files that belong to a video or music
file (subtitles, a poster) are asked about once, as for a single rename. *(New in version 1.5.0.)*

You can also rename several **folders** this way (show them with the **Folders** button, select them and press **F2**). A folder has no extension, so there is only one pattern box and the whole name is the name. Select only files or only folders: with both selected, nothing is renamed and a message says so. *(New in version 1.5.0.)*

### Files That Belong Together

When you rename or move a video or music file, the files that belong to it by name (`Movie.srt`,
`Movie.nfo`, `Movie-poster.jpg`) can follow. You are asked first, with the list of the files.

**Tools > Settings > File names** can also offer to move a renamed video to your
`Videos\Movies` or `Videos\TV Shows` folder.

## Creating Things

- **New folder** (button, menu, or **Ctrl+Shift+N**).
- **New text document...** asks for a name first. Nothing is made if you cancel.
- **New file from clipboard** makes a text file or a picture (PNG) from what is on the clipboard.
  **Ctrl+V** with no files on the clipboard but a picture or text offers the same.
- **Create playlist...** makes a playlist (see [Playlists](#playlists)).

## Shortcuts

**Create shortcut...** in the right-click menus makes a shortcut (`.lnk`) to the selected items in
a folder that you choose. The shortcut is named after the file; a program is named by its product name.
**Tools > Create shortcut...** makes a shortcut to SweWolf File Explorer itself on the Desktop or in the Start menu.

## Archives

Zip, cbz, RAR, cbr, 7z, cab, gz and tar files are opened like folders: click them in the tree,
or press **Enter** on them in the list. Nothing is unpacked to look inside. An archive inside an
archive works too, and the address bar takes such paths.

- Archives are read-only: cut, delete, rename, paste and new folder are off inside them.
- Copy files out of an archive and paste them into a real folder to unpack them.
- Opening a file inside an archive unpacks it to a temporary folder first.
- RAR, 7z, cab, gz and tar need [7-Zip](https://www.7-zip.org) to be installed.
- Archives with a password cannot be opened yet.

Inside a zip the files are shown in the order they are stored; other archives are sorted by name.

**Disc images (`.iso`)** *(new in version 1.2.0)* can be looked into too, read-only and through 7-Zip. An `.iso` file is a file
in the list, not a node of the tree. **Enter** on a video DVD image (one with a `VIDEO_TS` folder) plays it in SweWolf Media Player
(or the program Windows has for it, if the player is not found). **Enter** on any other image opens it in a new tab, with
the image as the root of the tree; this also works from search results. A video DVD image is treated as a video: the plot
comes from its `.nfo` file, a poster beside it is its preview picture, the details pane shows video details, and its related
files follow a rename or move.

**Mount disc image** in the right-click menu of an `.iso` file makes Windows show it as a drive, which opens in a new tab.
For a mounted image the item says **Eject disc image**, which removes the drive again.

## Playlists

`.m3u` and `.m3u8` files are shown in the tree after the folders. Open one and its files are
shown in the list, in the order of the playlist. A file that is missing is dimmed and is never played.

While a playlist is shown, buttons appear in the info line:

- **Add files...** adds files after the selected entry.
- **Move up** and **Move down** move the selected entries.
- **Save playlist** (**Ctrl+S**) and **Save playlist as...** save your changes. You are asked before you leave a playlist with unsaved changes.
- **Delete** (or **Remove from playlist**) takes the selected entries out of the list. The files themselves are never touched.
- **Ctrl+V** adds the files on the clipboard.

**Create playlist...** in the right-click menu of a folder makes a new playlist in it, with all
files, the selected files or none to start with.

## Bookmarks

**Bookmarks** is at the top of the tree. A bookmark is a shortcut file in the folder
`%AppData%\SweWolfSoftware\SwewolfFileExplorer\Bookmarks`, so you can also arrange it in Windows
Explorer. Folders in it are groups.

- **Ctrl+D** or **Add to Bookmarks** bookmarks the selected items, or the folder you are in.
- **Ctrl+Shift+O** goes to the Bookmarks node.
- Paste (**Ctrl+V**) or drop files, folders or a web address into the Bookmarks folder or a group to
  make bookmarks. A web address becomes an Internet shortcut with the title and icon of the page.
- A bookmark of a video or music file can start at a time. SweWolf Media Player can make such a bookmark.
- Right-click a bookmark, a group or the **Bookmarks** node for **Open in new tab**, **Rename bookmark...** (or **Rename group...**),
  **Remove bookmark** (or **Remove group**), **Add this folder to Bookmarks** and **Show Bookmarks folder**, as far as they fit what
  you clicked. Removing a bookmark never touches the file or folder it points to, and does not ask.
- After **Ctrl+D**, a note with the link **Go to Bookmarks now?** appears in the info line.

## Workspaces and Sessions

A **workspace** is a set of folders that you save by hand. A **session** is your open tabs,
remembered all the time.

- **Workspace > Save current tabs as workspace...** saves the open tabs. Every saved workspace is listed at the bottom of the
  **Workspace** menu: click one to open it in new tabs. You can close the current tabs first, or keep them.
- **Session > Start new session...** starts remembering your tabs under a name. The window title
  then shows the session. **Stop session** stops remembering. Saved sessions are listed at the bottom of the **Session** menu (the
  one in use has a check mark): click one to bring it back.
- **Workspace manager** and **Session manager** open a window with all the saved ones (see below).
- **Create shortcut to workspace "Name"...** is in the Workspace menu once you have opened or saved a workspace, and
  **Create shortcut to Session "Name"...** is in the Session menu while a session is on. The shortcut starts the program with it.

Each workspace and session is one small file that you can copy to another computer. A folder
that is not available (a drive that is not connected) is kept and shown as "(unavailable)"; press **F5** to try again.

### The Workspace manager and the Session manager

The window lists the saved ones (the session in use is marked "(in use)") with these buttons: **Open**, **Rename...**, **Delete**,
**Create shortcut...** and **Move to volume...**. A double-click or Enter opens one, **F2** renames and **Delete** deletes. The **Advanced**
check box also shows the number of tabs and when each was last changed, and an **Open folder** button that opens the folder of the
files in a new tab.

**Move to volume...** moves the file to a folder you choose, for example on a USB stick, to use it on another computer. The folders on the
drive of the file are saved without the drive letter, so they still work when the stick has another letter there. Tabs on other drives keep
their full path (you are warned first). The program does not remember where the file went: open it by starting the program with it (see
[Starting from the Command Line](#starting-from-the-command-line)) or with a shortcut made by **Create shortcut...**.

A workspace or session file shown in the list asks **Do you want to open this session now?** when you open it: **Open the session**,
**Open the file** or **Cancel**.

## The Picture viewer

Open a picture to see it full screen. The viewer goes through the pictures of the list, in
the order of the list.

| Key or action | What it does |
|---|---|
| Left / Right, Page Up / Page Down, Space, Backspace, Enter | Previous and next picture |
| P, Pause | Pause or resume a slide show; with no slide show running: Show newest picture automatically on / off |
| Home / End, Ctrl+Home / Ctrl+End | First and last picture |
| I, Alt+Enter | Show information on / off |
| Mouse wheel | Next and previous picture |
| Click on the left third / the rest | Previous / next picture |
| Num + / Num -, **Ctrl** + wheel | Zoom |
| Num * | Fit the picture to the window (also enlarges) |
| Num / | Normal size (fit, never enlarges) |
| Drag | Move a zoomed picture |
| **Ctrl+K** / **Ctrl+L** | Turn the picture; a question then offers to save it (see below) |
| F11, F, double-click | Full screen, or a window |
| Delete | Move the picture to the Recycle Bin, after a question |
| Esc, X | Close |

**Transition between pictures** (Tools > Settings > Picture viewer): the picture can fade, slide or zoom instead of switching at once, for every change or only in slide shows. It is off by default.

### The Right-Click Menu of the Viewer

- **Close and open folder in new tab** (only in a Random order run with **Include subfolders**) closes the viewer, opens the folder of the picture shown in a new tab and selects the picture. **Close**, **Rotate clockwise**, **Rotate counterclockwise**, **Toggle fullscreen**, **Normal size** and **Stretch** do what the keys above do.
- **Show newest picture automatically** watches the folder of the picture on show. When another program makes a picture
  there (an image generator, a scanner, a phone that syncs) the viewer waits until the file can be read and shows it. Turning
  it on shows the newest picture of the folder at once. It is off every time the viewer opens.
- **Show host URL** shows the web address the picture was downloaded from in the upper left corner, only the address.
  Click it to open it in your default browser; right-click it to choose another browser or to copy it. Pictures with no known address
  show nothing. It is off every time the viewer opens.
- **Show information** (key **I**, or **Alt+Enter** as in Microsoft Photos) opens a dark column on the right with the information about the picture: its place in the list, name, type, dimensions, size, dates, rating, expectation, GPS position (double-click it to open Google Maps; right-click for other maps), the prompt, negative prompt and seed of AI pictures, and the web origin (Zone ID, Host URL and Referrer URL). Double-click a web address to open it in your default browser; right-click it to choose another browser or to copy it. The picture shrinks to fit beside the column. Drag the edge of the column to change its width; the width is remembered. It is off every time the viewer opens. While it is on, Show host URL is not needed and is disabled. *(New in version 1.5.0.)*
- **Rating mode** (**Shift+R**): the number keys rate the picture on show: **2** to **9** at once, **1** waits two seconds
  for a **0** (**1** then **0** is 10), and a **0** on its own removes the rating. The rating is shown, and a second later the viewer goes on to the next
  picture. A picture that already has a rating shows "Current rating: 5" when it comes up. **Rating...** (**R**) opens the rating box.
- **Copy** (**Ctrl+C**) puts the picture on the clipboard, as it is shown (a turn you have not saved is included), so it can be pasted
  into Paint, Word or a chat. When the picture is an unturned file on the disk, the file itself goes on the clipboard too, so pasting
  into a folder gives you the file.
- **Move/Copy to folder...** (**M**) opens the same window as in the explorer. After a **move** the viewer goes on to the next
  picture; after a **copy** it stays on the same one.
- **Move to trash folder** (**T**) moves the picture into a hidden folder called `Trash` next to it and goes on to the next
  picture. Nothing is deleted. **Take back from trash folder** (**Ctrl+Z**) puts the pictures back, the last one first, as long
  as the viewer is open.
- **Delete** (**Del**) moves the picture to the Recycle Bin, after a question.

When files belong to the picture (`photo.xmp`, `photo.aae`, `photo.jpg.json`, or the RAW file of a JPEG and the other way round),
**Move/Copy to folder** and **Move to trash folder** ask whether they go along: **Yes** takes them too, **No** only the picture,
**Cancel** nothing. The viewer does not move pictures inside an archive or a playlist.

**Turning a picture:** after **Ctrl+K** or **Ctrl+L** a panel in the lower right corner asks **Do you want to save the turned picture?**
(**Yes**: Y, **No**: N or Enter, **Cancel**: Esc). A JPEG is turned without losing quality (only its orientation value changes), and a PNG keeps
its prompt and other data. For other kinds (WebP, RAW, Photoshop, SVG, JPEG XL, a file in an archive) the panel offers **Save copy...**
instead, and the original is never changed. **No** keeps the turn for viewing only.

A picture you delete or move to the Trash folder in the viewer can also be taken back with **Undo** in the explorer window afterwards.

At the end of the list you can **Go to next folder**, **Start from beginning** or **Close**. After 10
seconds the first choice is made for you; move the mouse or press a key to stop the count.

The viewer shows many kinds of pictures: JPEG, PNG, GIF (animated), BMP, WebP (animated too, new in version 1.2.0), TIFF, icons, SVG, JPEG XL, Photoshop (`.psd`),
HEIC, HEIF and AVIF (new in version 1.6.0; see [What You Need](#what-you-need)) and the pictures inside RAW files (NEF, DNG).

## The Play Bar

Click **Play** in the toolbar, or press **Ctrl+P**, to show the Play bar under the info line. It plays the pictures,
music and videos of the list.

If your keyboard has a **Play/Pause** key, it opens the Play bar when the bar is closed. When the bar is open
it works like the bar's **Play** / **Pause** button, and the **Previous track** and **Next track** keys work like
the **Previous** and **Next** buttons, as long as this program has the keyboard focus (a media player in front
gets the keys itself).

- **Previous**, **Play** (it becomes **Pause** while something plays) and **Next**.
- **Play mode:** Continuous play (also called Slide Show), Single play, Repeat, Demo play, Intro play or Random order.
- **Include subfolders** *(new in version 1.6.0)*: shown only when the play mode is Random order. The files of all the subfolders of the folder shown are played too, each once, until all are done. Right-click the check box and choose **Settings** (or go to **Tools > Settings > General > Play**) to choose how the next file is picked: a folder first and then a file in it (the default; a file in a small folder is more likely), or every file equally likely (a folder with many files comes up more often).
- **Time per file (s)**, **End of list action** (Go to next folder, Start from beginning or Close),
  **Ask first** and **Time-out (s)** (shown only when **Ask first** is checked). These four are hidden in **Single play** and **Repeat**, which have no time per file and no end of the list.
- **Stop** (the square button) closes SweWolf Media Player and ends the list. **Show Media Player**, at the right (shown only while the player runs), brings the player
  to the front.

Pictures are shown in the picture viewer. Music and videos play in SweWolf Media Player, which
the explorer controls. With the Play bar shown, a double-click on a video or song starts a playlist from that file.

In the picture viewer the **Pause** key (and **P**) pauses a slide show. When no slide show runs, they switch **Show newest picture automatically** on and off instead.

## What You Have Read, Ratings and Tags

The program remembers what you have done with your files in a small database (SQLite). It is kept
in `%AppData%\SweWolfSoftware\Library`, and on a USB drive in a hidden folder on the drive itself, so it travels
with the drive. Any other drive can be told to do the same (see
[Where the Tracking Data Is Kept](#where-the-tracking-data-is-kept)).

- **Read marks:** a file counts as read once you open it. Unread files are shown in bold (you can
  choose bold, italic or both, and *(new in version 1.6.0)* in which folders, in **Tools > Settings > Tracking data**). Whether a file has been
  read is remembered in every folder, also where unread files are not shown differently. A folder is **Unread**, **Partly read** or **Read**, and the
  status is shown under the tree. **Mark as read** and **Mark as unread** in the menus change it, also for whole folders. The status under the tree has the same two items in its own right-click menu.
- **The N and J buttons** *(new in version 1.2.0)* at the right end of the info line: **J** goes to the file you opened last in the folder, and **N** goes to the next new file, the unread file created right after the newest
  file you have already read. Handy for a folder that another program keeps filling.
- **Rating and expectation** (**Ctrl+R** and **Ctrl+E**): your own numbers from 1 to 10 for files and
  folders. A rating is a whole number; an expectation may have decimals. An empty box removes the value.
- **Tags of a folder:** **Set tags...** in the tree menu writes the tags to the `desktop.ini` of the folder, the way Windows does.
  They are shown under the tree.
- **Where a file came from** (the web addresses of a download) is remembered as described under [The Details Pane](#the-details-pane).

Renaming, moving and deleting in this program keeps all of this correct. Changes made by other programs are not seen.

## Dragging and Dropping

- **Drag files out** of the list to other programs, such as Windows Explorer or the upload box of a web page.
- **Drop files in** from Windows Explorer onto the list or onto a folder in the tree: they are
  copied or moved, as in Explorer (**Ctrl** copies, **Shift** moves; by default a move on the same drive and a copy to another). With the **right
  mouse button** a menu asks: **Copy here**, **Move here**, **Create shortcut Here** or **Cancel**.
- **Drag from the server list of FileZilla** *(new in version 1.6.0)* onto the list or a folder in the tree, and FileZilla downloads the
  files to that folder.
- **Drop a picture** from a web browser onto the list or a folder in the tree to save it there.
- Dropping files into the Bookmarks folder makes bookmarks.
- **Drop files on a program** (`.exe`, `.com`, `.bat`, `.cmd` or `.scr`) in the list to start it with the dropped files as arguments, as Windows Explorer does.

**Tools > Settings > Drag and drop** can turn off dropping files into the program.

## Starting programs

Before the program starts a program (a double-click or Enter on it in the list, a bookmark that points to it, or files dropped on it) it
asks **Do you want to start this program?** (for a program inside a compressed file: **This program is inside a compressed file. Do you want to start it?**). The window is called **Security check**. It shows the program's own icon (or the icon of its file type), the name and the whole path, and then, a moment later, what can be read from
the file: product, description, company, version, size, date and where it was downloaded from.

- **Start** starts the program (a PowerShell script runs in a PowerShell window that stays open; with .ps1 unchecked in Settings, Windows opens it in Notepad instead). **Cancel** does not. For a script (a batch file, VBScript, JavaScript, PowerShell, Python), or any file type of your own that looks like text, **Open in Visual Studio Code** (or **Open in Notepad**; for a PowerShell script **Open in Windows PowerShell ISE**) shows it in your text editor, so you can read what it does before you start it. **Send to VirusTotal** (above the boxes) checks the file on VirusTotal, as in the right-click menu; only that file is checked, not the files (such as DLL files) it uses.
- **Don't ask again for this file** (used only when you press Start) remembers that file by its path.
- **Don't Ask Again for** a file type (used only when you press Start) names the kind of file and its extensions, for example "VBScript Files (.vbs, .vbe)", and
  takes them off the list of file types that count as programs. Put them back in **Tools > Settings > Security**. Not offered for a program inside a compressed file.
- **Don't ask again for any file** (used only when you press Start) turns the question off. Turn it on again in **Tools > Settings > Security**.
- A program **inside a compressed file** has its own setting, **Ask before starting a program Inside a Compressed File**. The question then has a warning
  and **Cancel** is the default button. **Don't Ask Again for Any Program Inside** (the name of the compressed file) stops the question for every program in that one compressed file; "Don't ask again for any program inside a compressed file" turns only that setting off.

In **Tools > Settings > Security** you can also:

- Choose which kinds of files count as programs with check boxes (programs, installers, batch files, VBScript, JavaScript, Windows Script Host
  files, HTML applications, PowerShell scripts, Python scripts, Java programs) and add other file types of your own, separated by semicolons.
  Right-click the box of your own file types for **Clear**.
- Press **Ask again about all programs...** to forget every "Don't ask again for this file" you chose. It happens at once, not when you press OK.

Windows' own **More options** menu is not covered: Windows asks for itself there.

## Settings

Open **Tools > Settings**. The window has the tabs **General**, **Tracking data**, **Files**, **Menus**, **Search**, **Security**, **Picture viewer**, **Scrapers** and **Troubleshooting**, and a **Media Player** tab when the player is found. Among other things you can choose:

- **Appearance, Style:** Light, Dark, System (follows Windows), Cyber Cyan or Custom. Custom is Light or Dark (**Based on**) with a **Text color** of your own *(new in version 1.6.0)*; the backgrounds stay as they are, and a color that is hard to read on the background is made lighter or darker.
- **Font:** the font of the file list and the folder tree (the size is set with Ctrl + mouse wheel).
- **Progress bars:** **Square** or **Rounded**.
- **Unread files** (Tracking data tab): how unread files look (bold, italic) and where. **Show unread files with a different font style** has
  three choices: **For all files**; **For configured folders and for volumes with locally stored tracking data** (the folders you list, with
  their subfolders, and every drive that keeps its tracking data on the drive itself); and **Only for volumes with locally stored tracking
  data**. With the second choice, right-click the status line under the folder tree (for example **Status: unread**) and choose **Show unread files with a different font style for this folder** to add the folder you are in (and its subfolders) to the list. The same menu has **Mark as read** and **Mark as unread** for the folder you are in (and its subfolders). The font style item is not there when the folder is covered already. To take a folder off the list, remove its line in the Settings window. A drive that keeps its tracking data locally always shows unread files with the font style; to turn it off everywhere, uncheck both **Bold** and **Italic**.
- **Drag and drop:** turn off dropping files into the program.
- **Game controller** (new in version 1.7.0): use a game controller or not (see [Game Controller](#game-controller)).
- **File list** (new in version 1.6.0): **Auto scroll the list to show new files**, for files that other programs make in the folder
  shown. The list never scrolls so far that a selected file leaves the screen.
- **Hidden files** (Files tab): the extensions that count as hidden, extra extensions to hide inside archives, and the warning when
  all files are selected but hidden items are not.
- **File names** (Files tab): hide extensions of known file types, always show extensions for files in the folder tree, show the registered name of file types in the Type column, the
  offer to move renamed videos, and two check boxes, **Use SweWolf File Explorer's own definition of icons (recommended)** (Windows 11 only) and
  **Use SweWolf File Explorer's own definition of file type names (recommended)**. They give common file types (for example mp3, wav,
  mkv, jpg) a friendlier name and icon. Your own choices are in `FileTypes.json` (see below).
- **Folder tree** (Menus tab): whether a right-click selects the folder.
- **Security:** your own VirusTotal API key (see [Checking a File on VirusTotal](#checking-a-file-on-virustotal)); ask before a program is started (and, separately, one inside a compressed file), which file types count as programs, and forgetting the "Don't Ask Again" choices (see Starting programs).
- **Terminal menu:** which of the three terminals are in the menus.
- **Folder tree Menu** and **File list menu** (Menus tab, new in version 1.1.0): one check box for each item of the right-click menus;
  a checked item is shown (all are shown at first). Open, Cut, Copy, Paste, Delete, Rename, Properties and **More options** are always shown.
- **Search** tab (new in version 1.1.0): the standard list of folders to leave out of searches (see [Searching](#searching)).
- **Scrapers** tab (new in version 1.1.0): your own free TMDB API key for **Download NFO file...**.
  **Album covers** *(new in version 1.3.0)*: with **Look up missing album covers on the internet** checked (the default), a music file that has no picture inside it
  and no cover picture in its folder gets its album cover from the internet. The cover is shown as the folder picture under the tree and
  as the preview under the list. Only the artist and album names are sent, only when the file's tags name both. A folder that already has a
  folder picture (for example `Folder.jpg`) is never looked up. **Keep the covers** chooses where a cover is saved: **In the same folder as the audio file**
  (the default) saves it as a hidden `Folder.jpg` in the folder, but only when everything in that folder is one album (or one song);
  **In my user account** writes nothing into the folders of your audio files. If that folder cannot be written to, the cover is kept in your user
  account instead. **Look for the cover of a single** lets a song that was also released as a single show that single's cover as its preview
  picture (the folder picture stays the album's; with **In the same folder as the audio file** a single's cover is also saved as a hidden picture with the
  song's own name, for example `Song.jpg` beside `Song.mp3`, unless such a picture is there already): **Never (album covers only)**, **For every song** (the default; a song that is no single
  gets its album cover), or **Only when the folder is not one album** (only for loose songs and mixed folders). A cover that is built into
  the music file always comes first. You can choose the order of the sources (Cover Art Archive, iTunes, Discogs). Discogs is only used when you
  enter your own free token. Covers found are also kept in the program's own folder in your user account, so each album is looked up once.
- **Troubleshooting** tab: what is written to the log files (see below).
- **When the program is started again** (General tab): what happens when you start the program while it is already running (from a shortcut, or from another SweWolf program that opens a folder or file here). **Use the running window** (the default) brings the running window to the front; a folder you named opens in a new tab there, a file opens in a new tab with the file selected, a picture opens in the picture viewer, and a workspace or session file opens as usual. **Start a new window** opens another window, as older versions did. **Ask** shows the question "What do you want to do?" (Use the running window / Open a new window / Cancel); it asks every time, also when you named a folder or file. If a session is on in the running window, you are always asked first (Open a new window / Use the running window / Cancel), because a session records every change to the tabs; the default is Open a new window. If you start the program with a session file (for example from a shortcut made in the Session manager), the window that has that session on comes to the front, with no question and whatever the setting says; if no window has it, the session opens in a new window. If the running window cannot take the request at that moment (it is still starting, a dialog is open, or it does not answer), a new window opens anyway. The running window is the one with the same program file in the same place.
- **Updates:** **Check for a new version at startup** (on by default). A moment after the program starts it asks GitHub whether a newer version has been released. If there is one, **Version x.y.z Available** appears at the right end of the menu bar; click it to open the release page in your web browser. Nothing is downloaded or installed, and nothing happens when you are offline. **Help > About** also tells you whether you have the latest version.
- **Picture viewer** (its own tab, before Media Player): a **transition** between pictures. **None** (the default) replaces the picture at once. **Fade through black** fades the old picture to black and then the new one up from black; **Crossfade** fades the new picture in over the old one; **Slide** moves the old picture out and the new one in from the side (from the right when going forward); **Slide with fade** does both; **Zoom** lets the old picture grow and fade away while the new one grows into place; **Random** picks a different one each time. **Duration** is the whole transition in seconds (0.1 to 2, default 0.5). **Use the transition in slide shows only** makes the keys, mouse and wheel switch at once while a slide show still fades. Swiping on a touch screen has its own slide and is not affected. *(New in version 1.5.0.)*
- **Media Player** (its own tab, the last one; only shown when the player is found): preload SweWolf Media Player in the background at startup (on by default; only shown when the player is found). The first start of the player can be slow while your antivirus program scans its files; the preload does that once, with no window, so videos open fast later.

The settings are saved in `%AppData%\SweWolfSoftware\SwewolfFileExplorer\settings.json`.

### Your Own File type Names and Icons

To give a file type your own name or icon, make the file `%AppData%\SweWolfSoftware\SwewolfFileExplorer\FileTypes.json`, for example:

```
{ "wav": { "description": "WAV Audio File", "icon": "%SystemRoot%\\System32\\shell32.dll,116" } }
```

The keys are file extensions (with or without the dot). Both `description` and `icon` are optional. An icon is a picture file (`.ico`,
`.png` ...) or `file,number` for an icon inside a DLL or EXE; `%VAR%` names are understood, and a path that is not complete starts in
the folder of `FileTypes.json`. Your list is used first, then the program's own list, then the registered name (if that is chosen), then
what Windows says. The file is read again when you press **F5**. Programs, icons, shortcuts and a few other types always keep
their own icons. A mistake in the file is written to the log file and the normal name or icon is used.

## Starting from the Command Line

`SwewolfFileExplorer.exe "path"` starts the program like this:

- A **picture:** the picture viewer opens alone, full screen. Esc ends the program; **Close** in its menu goes on to the explorer.
- A **folder:** the explorer opens with that folder as the top of the tree.
- Any **other file:** its folder opens with the file selected. Nothing is played or opened.
- A **workspace or session file** (`.json`): it is opened.

The switches of Windows Explorer that matter most also work:

- `/select,"path"`: the item's folder opens with the item selected, **also for a picture or a folder**, and nothing is opened. If the item is gone, its folder opens.
- `/root,"folder"`: the folder is the top of the tree.
- `/e`, `/n` and `/separate` are accepted and ignored.
The program's own switch:- `--open-last-picture` (with a folder): the picture in that folder that was made last opens in the picture viewer, alone, in a maximized window (not full screen), with **Show host URL** and **Show newest picture automatically** already on, so new pictures that arrive in the folder are shown as they come. Esc ends the program. A folder with no picture just opens as a folder. *(New in version 1.5.0.)*

## Keyboard Shortcuts

| Key | Action |
|---|---|
| Enter / double-click | Open the file or folder |
| Backspace | Up one folder (in the list) |
| Alt+Up | Up one folder, from anywhere |
| Alt+Home | Go to This PC |
| Alt+Left / Alt+Right | Back / forward |
| F1 | This help |
| F2 | Rename |
| F5 | Refresh |
| F6 | Go to the address bar |
| F8 | Show or hide the tree |
| Delete / Shift+Delete | Delete to the Recycle Bin / for good |
| Ctrl+A | Select all in the list |
| Ctrl+C / Ctrl+X / Ctrl+V | Copy / cut / paste |
| Ctrl+Z | Undo the last delete, rename, move, copy or new folder / file |
| Ctrl+Shift+C | Copy the path of the selected items |
| Ctrl+Shift+N | New folder |
| Ctrl+M | Move/Copy to folder... |
| Ctrl+S | Save the playlist that is shown |
| Ctrl+T | New tab |
| Ctrl+N | New window |
| Ctrl+W or Ctrl+F4 | Close the tab |
| Ctrl+Shift+T | Reopen the last closed tab |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| Ctrl+F | Filter bar |
| Ctrl+Shift+F | Search |
| Ctrl+H | Show or hide hidden items (new in version 1.6.0; the hidden folders when the folder tree has the focus, else the hidden files and folders of the list) |
| Esc | Close the filter bar |
| Ctrl+D | Add to Bookmarks |
| Ctrl+Shift+O | Go to the Bookmarks |
| Ctrl+R / Ctrl+E | Rating / expectation |
| Ctrl+P | Show or hide the Play bar |
| Play/Pause key | Open the Play bar; with it open: Play / Pause |
| Previous / Next track keys | With the Play bar open: Previous / Next |
| Ctrl+Plus / Ctrl+Minus | Bigger or smaller text |
| Ctrl+0 | Normal text size |
| Ctrl + mouse wheel | Bigger or smaller text |
| Alt+Enter | Properties |
| Shift + right-click | The Windows menu |

## Game Controller

*(New in version 1.7.0.)* An Xbox controller, or one that works like it (XInput), can be used while the program is in front.

| Button | Does |
|---|---|
| D-pad or left stick | Arrow keys |
| A | Enter: open a file, start a program, press the chosen button. In the folder tree: go to the files of the folder |
| B | Up one folder. In menus, dialogs, the Picture viewer and the filter bar: cancel or close |
| X | The right-click menu |
| Y | Switch between the folder tree and the file list. In dialogs: the next button or box |
| LB / RB | Page Up / Page Down |
| View (the small left button) | Back |

The file list shows files only (unless **Folders** is on), so move between folders in the tree: press **Y** to get there, use up
and down to choose a folder and right to open its subfolders, then press **A** to go to its files.

The controller can't type text, can't answer the permission question Windows asks before running something as administrator, and
does nothing in other programs, also not in one you have just started. Controllers that don't use XInput, such as a PlayStation
controller, need a program that makes them act like an Xbox controller, for example Steam. **Tools > Settings > General > Use a
game controller** turns it off.

## Log Files

Errors are written to `errors.log` in
`%AppData%\SweWolfSoftware\SwewolfFileExplorer\Logs`. **Help > Open log file** opens it and
**Help > Open log folder** shows the folder in a new tab. Errors are always logged, and the file stays small.

**Tools > Settings > Troubleshooting** has three check boxes, all off normally:

- **Log warnings:** things the program handled by itself, for example "access denied" before it asked for administrator
  permission. They start with "Warning:".
- **Log searches:** a file `search.log`, made new for every search, with what was searched, how long it took, and the folders that
  could not be read.
- **Log all internet calls:** `internet.log`, what the program asked the internet for (TMDB, MusicBrainz and so on).

## Troubleshooting

**The colors or the font are unreadable and I cannot change them in Settings.**
*(New in version 1.6.0.)* Start the program with `--safe-appearance` (add it at the end of the Target of a shortcut), or hold **Shift** while it starts: that run uses the System style and the usual font, and nothing is saved, so you can open **Tools > Settings** and fix it. `--reset-appearance` does the same and also puts the default style, text color and font back for good. Either way the program opens in a window of its own.

**The file list does not show a folder I made in another program.**
Press **F5**. The list follows changes by itself, but a few places (some network drives) cannot be watched.

**A RAR or 7z file cannot be opened: "7-Zip is needed".**
Install [7-Zip](https://www.7-zip.org). The program finds it by itself.

**A JPEG XL picture does not show.**
Install [ImageMagick](https://imagemagick.org) or Windows' JPEG XL Image Extension from the Microsoft Store.

**A video has no preview picture.**
Put `ffmpeg.exe` next to the program or on the PATH, or choose a picture yourself (right-click the preview).

**There is no Rip button, or it says FFmpeg was not found.**
The button shows only while the root of an audio CD is the folder shown. Ripping needs `ffmpeg.exe` next to the program
or in a folder in your PATH.

**A music or video file opens in another program.**
SweWolf Media Player was not found next to the program or in `..\SwewolfMediaPlayer`.

**File Info Viewer was not found.**
File Info Viewer is a sibling program. It must be in the same folder as this program or in `..\FileInfoViewer`. The message
gives the download address (https://github.com/SweWolf/FileInfoViewer) and offers to open it in your browser.

**Windows asks for permission when I copy, delete or rename.**
The folder is protected (for example under `C:\Program Files`). Say yes to continue as the administrator, or no to cancel. See
[Folders That Need Administrator permission](#folders-that-need-administrator-permission).

**A drive I connected does not show.**
Press **F5**, or wait a few seconds. The drives are checked all the time.

**Something went wrong.**
Look at **Help > Open log file**.
