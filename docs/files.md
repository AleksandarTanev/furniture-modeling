# Files

## Use

The **File** menu: New (Ctrl+N), Open (Ctrl+O), Save (Ctrl+S), Save As (Ctrl+Shift+S) and Exit (Alt+F4).

A project is one `.furn` file. It contains the cabinet, the permanent IDs of all parts and sections, all changes of single parts, the drilling, and the standards with the materials and bands to choose from. The undo history is not stored.

A `*` in the title means that there are changes that are not saved. Undoing back to the saved state removes it.

Saving finishes what you are typing. Impossible text is discarded, so a half-typed value is never saved.

## Autosave and recovery

Every 60 seconds, unsaved work is written to a recovery file, never to your project file. After a crash, the next start asks:

- **Yes:** restore the work. It is not saved to your file until you save.
- **No:** delete it.
- **Cancel:** ask again at the next start.

Up to 60 seconds of work can be lost.

## Safety

- A file is written completely and read back before it replaces the old one. If anything fails, the old file is unchanged.
- A file that is damaged or was changed by hand is refused, so that no wrong size is cut.
- **A file that is open cannot be opened in a second window or changed by the `furn` tool.**
- If another program changed the file anyway, the program asks before it overwrites it.

Locks work between the programs of one Windows user on one PC. A program on another PC is not noticed, so do not open the same file on two PCs.

## Versions

Files of every older version open, and are stored in the newest format when you save them. **After that, older programs refuse them.** A file that was made with a newer program is refused with a message.

| Format | Since step | New |
|---|---|---|
| 1 | 1.3 | Cabinet, part IDs, standards |
| 2 | 1.4 | Shelves and dividers as sections |
| 3 | 1.5 | Changes of single parts |
| 4 | 1.7 | Permanent section IDs |
| 5 | 2.1 | Holes and grooves |
| 6 | 2.2 | Joints |
| 7 | 2.3 | Back, shelf pins and base |
| 8 | 2.4 | Doors per section, inset doors, hinges |
| 9 | 2.5 | Drawers and slides |
| 10 | 2.6 | Dowels in drawer corners, sheet size |
| 11 | 3.1 | Edge band: extra per edge in the totals |
| 12 | 1.6a | Free panels |
| 13 | 4.1 | Saw kerf and sheet trim. Older files get the examples 4 and 10 |
| 14 | 5.1 | The room, if there is one |
| 15 | 5.2a | Several named designs; the room belongs to the project and holds pieces of furniture |

## Where things are

| What | Where |
|---|---|
| Projects | Where you save them |
| Library | `%LocalAppData%\Furniture\library.db` |
| Recovery files | `%LocalAppData%\Furniture\Recovery` |
| Locks | `%LocalAppData%\Furniture\Locks` |

## Limits

- Double-clicking a `.furn` file does not open it yet.
- The buttons of questions are in the language of Windows.
- There is no automatic backup of older versions of a file.
