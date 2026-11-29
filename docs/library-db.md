# Library database (schema version 8)

SweWolf File Explorer and SweWolf Media Player remember which files were opened ("read") and where a video stopped
(resume position) in SQLite files. Both apps use the same files, and a separate tool (for example a TeraTool importer)
may write into them, so the format is described here. This copy (in the explorer) is the master.
Change the schema only by **adding** (new columns, a higher `PRAGMA user_version`), so an older app still works.
The code that finds the file and writes the rows is `Helpers/LibraryStore.cs`: it is copied between the apps as it is.

## Where the files are

| Drive | File | Keys (`Folder`, `Path`) |
|---|---|---|
| Fixed drive, network share | `%AppData%\SweWolfSoftware\Library\library.db` (shared by the apps; version 1 of the explorer kept it in `...\SweWolf File Explorer\`, and the file is moved once) | The full path without a trailing backslash, e.g. `D:\Photos\Trip` |
| Removable drive (Windows says removable, or the disk hangs on a USB / FireWire / SD / MMC bus: an external USB hard disk is reported as a fixed disk but is found this way) | `E:\.SweWolfFileExplorerData\library.db` (the folder has the Hidden attribute; created the first time a file is opened, never by browsing) | The path from the drive's root, starting with a backslash, e.g. `\Photos\Trip`. The root itself is the empty string |
| CD/DVD, or a removable drive that cannot be written | The main file | `vol:` + the volume serial number in 8 hex digits + the path from the root, e.g. `vol:B847843C\Photos\Trip` |

Paths inside a packed file continue the path of the file: `\Photos\Trip.zip\Day 1`.

## Tables

```sql
CREATE TABLE Folder (
    Path      TEXT NOT NULL COLLATE NOCASE PRIMARY KEY,
    OwnUnread INTEGER,                 -- visible files not read, as of the last time the folder was listed
    Complete  INTEGER NOT NULL DEFAULT 0   -- 1: every visible file and every subfolder is read
) WITHOUT ROWID;

CREATE TABLE File (
    Folder TEXT NOT NULL COLLATE NOCASE,   -- the key of the folder
    Name   TEXT NOT NULL COLLATE NOCASE,   -- the file name
    ReadAt TEXT,                            -- UTC, ISO 8601: when it was first read
    Position INTEGER,                       -- schema 2: where the user stopped, in milliseconds (NULL: nothing saved)
    Length   INTEGER,                       -- schema 2: the length of the video or song, in milliseconds
    PRIMARY KEY (Folder, Name)
) WITHOUT ROWID;

-- schema 3: the user's own rating and expectation of a file or a folder (a table of its own, so that a File row keeps
-- meaning "opened": marking a file unread must not remove its rating, and an older app knows nothing of this table)
CREATE TABLE Rated (
    Folder      TEXT NOT NULL COLLATE NOCASE,   -- the key of the folder that holds the item (a drive's root: the empty string)
    Name        TEXT NOT NULL COLLATE NOCASE,   -- the name of the file or folder (a drive's root: its own key)
    Rating      INTEGER,                        -- 1..10, whole number; NULL = none
    Expectation REAL,                           -- 1..10, decimals allowed (how good the user expects it to be); NULL = none
    PRIMARY KEY (Folder, Name)
) WITHOUT ROWID;

-- schema 8: where a file came from (copied from the Mark of the Web by the explorer, or written by an importer such as a TeraTool one)
CREATE TABLE ItemInfo (
    Folder      TEXT NOT NULL COLLATE NOCASE,   -- the key of the folder that holds the file (like Rated.Folder)
    Name        TEXT NOT NULL COLLATE NOCASE,   -- the file name
    HostUrl     TEXT,                           -- the address the file was downloaded from; NULL = unknown
    ReferrerUrl TEXT,                           -- the page that linked to it; NULL = unknown
    NoAskStart  INTEGER,                        -- schema 12: 1 = the user said "Don't ask again for this file" in the question before a program is started; NULL / 0 = ask
    PRIMARY KEY (Folder, Name)
) WITHOUT ROWID;

-- schema 4: what the user chose for a folder (only for folders where they chose something)
CREATE TABLE FolderPrefs (
    Path              TEXT NOT NULL COLLATE NOCASE PRIMARY KEY,   -- the key of the folder (like Folder.Path)
    SortColumn        TEXT,       -- how the list of the folder is sorted: a name of the explorer's SortColumn (Name, DateModified, DateCreated, Type, Size, Artist, Title, TrackNumber, Rating, Expectation, None)
    SortAscending     INTEGER,    -- 1 ascending, 0 descending
    TreeSortColumn    TEXT,       -- how the subfolders of the folder are sorted in the tree (Name, DateCreated, DateModified)
    TreeSortAscending INTEGER,
    Columns           TEXT        -- schema 11: the columns of the list of the folder that are shown, in order: names of the explorer's SortColumn separated by commas (Name,Size,Artist); hidden columns and widths are not kept; NULL = the folder has no layout of its own (the explorer's default is used),
    NoOnlineCovers    INTEGER     -- schema 13: 1 = the user turned the automatic online cover lookup off for this folder (and so for all folders below it: the explorer looks at the folder and its parents); NULL = nothing chosen
) WITHOUT ROWID;

-- schema 7: the picture the user chose for a folder (one row per folder; the name only, the file lies in the folder itself)
CREATE TABLE FolderPicture (
    Path TEXT NOT NULL COLLATE NOCASE PRIMARY KEY,   -- the key of the folder (like Folder.Path)
    Name TEXT NOT NULL                               -- the name of the picture file in it
) WITHOUT ROWID;

-- schema 6: the file opened last in a folder (one row per folder; "Jump to Last Opened File")
CREATE TABLE LastOpened (
    Path TEXT NOT NULL COLLATE NOCASE PRIMARY KEY,   -- the key of the folder (like Folder.Path)
    Name TEXT NOT NULL                               -- the name of the file in it
) WITHOUT ROWID;

-- schema 5: the preview picture the user chose for a video or music file (only where they chose something)
CREATE TABLE PreviewPick (
    Folder  TEXT NOT NULL COLLATE NOCASE,   -- the key of the folder that holds the file (like Rated.Folder)
    Name    TEXT NOT NULL COLLATE NOCASE,   -- the file name
    Picture TEXT NOT NULL,                  -- '' = no preview picture at all; a path without a drive or leading backslash = from the folder of the file
                                            -- (the picture lies in that folder or below it); '\x\y.png' = from the root of the drive (USB database
                                            -- only); anything else = the full path
    PRIMARY KEY (Folder, Name)
) WITHOUT ROWID;
```

Only exceptions are stored: **a file without a row is unread**, a folder without a row has never been touched.

## Rules

- A file is read when it is opened in the app. Showing a thumbnail or unpacking an archive is not opening. In the
  media player a video or song counts as read after it has been played for 60 seconds (or to its end).
- A saved position belongs to a read file: saving one creates the row. When the video is played to its end the position is
  cleared but the row (read) stays. Marking the file unread deletes the row, position included.
- A folder is **Read** when every visible file in it and every visible subfolder is read (`Complete = 1`). Hidden files and
  folders (the Hidden/System attribute, or an extension in Settings > Hidden Files) are not counted. A packed file counts
  as a subfolder. A folder that was never listed is not Read, so a parent turns Read only after its whole tree was seen
  (or after Mark as Read on it).
- A folder is **Partly Read** when a `File` row exists for it or below it: `Folder = key OR (Folder > key||'\' AND Folder < key||']')`
  (`]` is the character after the backslash). Otherwise it is Unread.
- To mark a whole tree as read from another tool, insert the `File` rows and set `Folder.OwnUnread = 0, Complete = 1`
  for every folder in it, then open the app (the parent folders are recalculated when they are next listed).

## Damage and backups

- **A damaged file** is found by SQLite's `quick_check` when an app opens it (once per file and run), or when a call fails with
  "malformed" or "not a database". It is moved aside as `library.corrupt-<date>.db` in the same folder (nothing is deleted)
  and replaced: the main file by the newest good backup, a USB file or a volume file by a new, empty one. The app shows a
  message with the new name of the old file. To try to rescue data from it, open it in an SQLite tool (the `sqlite3` command
  `.recover` can read much of a broken file).
- **Backups of the main file:** the first start of an app each day makes `Backups\library-yyyyMMdd.db` next to
  `library.db` (SQLite's backup, so it is consistent while another app writes). The last 7 are kept. The USB files are not
  backed up: they travel with the drive. To restore by hand: close both apps and copy a backup over `library.db`.
- **Clean up a drive** (explorer, a drive's right-click menu, `LibraryStore.ScanForCleanup` / `ApplyCleanup`): the records of a drive (in
  the main file those whose key starts with the drive letter; in a drive's own file all of them) whose file or folder is gone are
  deleted, in one transaction, after a copy of the file `Backups\cleanup-yyyyMMdd-HHmmss.db` next to it (last 5 kept). A path inside
  an archive (a file used as a folder) counts as there while the archive file is; a folder that cannot be listed keeps its rows. Nothing
  is removed if the drive root cannot be read or has no entries. Volume-keyed rows (CD / DVD) are not cleaned.

## Notes

- Journal mode is the default (rollback journal), not WAL, and the app never keeps a connection open: a removable drive
  must be safe to pull out and "Safely Remove" must not be blocked.
- Both apps may run at once: each opens the file only for a moment and waits up to 5 seconds when it is busy. The explorer
  reads the read marks when it lists a folder, so something the player marked shows after F5 or when the window is activated.
  A folder's stored state (`Folder` table) is only recalculated by the explorer, when the folder is listed.
- **Delete, rename, move:** the explorer removes the rows of a deleted file or folder (and everything below a folder) and moves
  them to the new key when it renames or moves something itself (`LibraryStore.Forget` / `Move`: `File`, `Rated` and `Folder` rows,
  the rows below a folder are found with the key range `K\` .. `K]`). Things changed outside the app leave their rows behind.
- **Rating and expectation** (schema 3): set with Ctrl+R / Ctrl+E on files and folders (also inside packed files, which are keyed like
  everything else). A row with neither value is deleted. Sorting treats no value as 0. A rename or move done in the explorer carries them
  along with the read marks.
- **Where a file came from** (schema 8, `ItemInfo`): the addresses are stored exactly as they are (nothing is cut off). The explorer copies them from the file's Mark of the Web (the NTFS stream `Zone.Identifier`: `HostUrl`, `ReferrerUrl`) when the file is selected, one file at a time, never a whole folder, and only into a library file that exists already (it never creates one on a USB drive just for this). An empty value never replaces a stored one. When showing a file the explorer prefers the Mark of the Web and falls back to this table per field, so a file that lost its mark (copied to exFAT, zipped, re-saved) still shows its addresses. An importer may write rows with the same key rules as `Rated` (`Folder` = key of the folder, `Name` = file name; a row with both values empty need not exist). `Forget` and `Move` carry the rows, for folders everything below them too.
- **Sort order** (schema 4): saved when the user clicks a column header in the list or chooses the Sort By order of the tree;
  read the first time a folder is shown in a run. `Forget` and `Move` carry the `FolderPrefs` rows with the folder.
- **Start a program without asking** (schema 12, `ItemInfo.NoAskStart`): set when the user ticks "Don't Ask Again for This File" in the question the explorer shows before it starts a program (Settings > Security). Keyed like the other `ItemInfo` rows, by path, not by hash (the user rebuilds his own programs all the time); a program inside a compressed file is keyed by its path in the archive. The row may hold only this column (both addresses NULL). Written only by a user action, so it may create the library file on a drive, like a rating. `Forget` and `Move` carry it.
- **Columns of a folder** (schema 11, `FolderPrefs.Columns`): saved when the user shows, hides or moves a column in a folder; a folder with no value shows the explorer's default columns (`columns.json`, which also holds the widths). A row can hold only `Columns` (the sort fields then stay NULL).
- **Online cover lookup off for a folder** (schema 13, `FolderPrefs.NoOnlineCovers`): set by the user in "Look Up Covers Online for This Folder" (the folder picture's menu and the tree's menu). Only "off" is stored: turning it on again removes the value (and the row, when nothing else is in it). It counts for the folder and everything below it: the explorer asks the folder itself and then each parent up to the drive's root, and the nearest "off" wins (`Helpers/CoverLookupSwitch`). `Forget` and `Move` carry it with the folder; "Use These Columns and Sort Order in All Subfolders" (`ClearSubfolderLayouts`) leaves it alone.
- **Folder picture** (schema 7): the name of a picture file that the user chose (Set as Folder Picture) for the folder; used before the automatic search. Renaming the file in its folder carries the name; moving or deleting it removes the choice; the folder's own rows follow the folder.
- **Last opened file** (schema 6): written when the explorer opens a file (or shows a picture in its viewer); not by Mark as Read. A
  renamed or moved file takes its row with it, a deleted file or folder removes it (`Forget` and `Move`).
- **Preview picture** (schema 5): chosen with the right-click menu of the preview square under the list (Choose Preview Picture...,
  No Preview Picture, Use Automatic Preview Picture, which deletes the row). A picture that no longer exists counts as not chosen.
  `Forget` and `Move` carry the rows; a file moved to another folder gets its picture path written again from the new place.
- Planned: the percent-watched column (position divided by length), tag, cover choice.
