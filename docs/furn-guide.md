# Designing furniture by prompt: guide to `furn`

`furn` is a command-line tool that creates and changes project files (`.furn`), the same files the furniture program opens. You describe in words what you want, and an AI uses `furn` to do it. You can also use it yourself.

- The AI only chooses commands, such as "width 900". The program's own code calculates every size.
- A list of commands is applied completely or not at all.
- A cabinet that cannot be built is refused.

The instructions for the AI are in a separate file: [furn-for-ai.md](furn-for-ai.md).

## 1. Install

Needs the .NET 10 SDK. In PowerShell:

```powershell
cd d:\Work\MyWork\10_FurnitureProgram\furniture-modeling
dotnet publish src/Furniture.Cli -c Release -o D:\FurnTool
D:\FurnTool\furn.exe help
```

The last line must print the help. `D:\FurnTool` is only an example, and any folder works. Run the `publish` line again after the program is updated.

## 2. Design with Claude Code

1. Close the project in the furniture program, if it is open there.
2. Open Claude Code in the folder where you keep your projects.
3. Tell it where the tool and the instructions are, and what you want:

> Read `d:\Work\MyWork\10_FurnitureProgram\furniture-modeling\docs\furn-for-ai.md` and follow it. The tool is `D:\FurnTool\furn.exe`.
>
> Create `kitchen.furn`: a base cabinet 80 cm wide, 72 cm high and 56 cm deep, with 2 doors and 2 shelves.

4. Claude Code may ask for permission to run `furn.exe`.
5. Open the file in the furniture program and check it.

To avoid repeating step 3, put these lines into a file named `CLAUDE.md` in your projects folder:

```markdown
For furniture designs, read
d:\Work\MyWork\10_FurnitureProgram\furniture-modeling\docs\furn-for-ai.md
and follow it. The tool is D:\FurnTool\furn.exe.
```

Any other AI that can run programs on your PC can be used in the same way. This was tested with Claude only.

### How to write a good prompt

| Say | Example |
|---|---|
| Which file, and whether it is new | "Create `wardrobe.furn`", "Change `wardrobe.furn`" |
| Body size | "180 cm wide, 220 cm high, 58 cm deep". Doors and back add to the depth |
| If you mean the total size | "58 cm deep in total, with doors and back" |
| Division | "Three compartments: left and right exactly 50 cm, the middle takes the rest" |
| Shelves | "5 evenly spaced shelves on the left", "this shelf must be fixed" |
| Exact or approximate | "exactly 40 cm high" |
| Materials and bands | "Both sides in White 18, 2 mm band on the back edge of the left side" |
| What must not change | "Do not change the doors" |

Materials and bands must exist in your library (in the program: **Library > Materials and bands**).

### Examples

> Create `bookcase.furn`: an open bookcase without doors, 1 m wide, 2 m high, 30 cm deep. Divide it in the middle. 4 evenly spaced shelves on the left. 2 shelves on the right, and the space at the bottom right is exactly 40 cm high.

> In `bookcase.furn`, make it 1.2 m wide and remove the second shelf from the bottom on the left.

> In `kitchen.furn`, mill a groove for the back into both sides, the top and the bottom: 4 mm wide, 8 mm deep, 10 mm from the back edge.

> In `kitchen.furn`, join the top and bottom to the sides with dowels. List the holes of the left side.

> In `kitchen.furn`, put the back in a groove, add legs of 12 cm with a plinth, and drill holes around each shelf. Tell me what hardware I need.

> Show me the part list of `wardrobe.furn` and save it as a file for Excel.

> Try what happens if `wardrobe.furn` gets 4 doors. Do not save it, only tell me the sizes.

### Always check

- **Open the result in the program** and look at the part list before you cut anything.
- The tool checks that a cabinet *can* be built, not that it is *sensible*. It does not judge long unsupported shelves, or door joints that do not meet a divider.
- The AI may misunderstand you. Ask it to list what it assumed.

## 3. Safety

| Situation | What happens |
|---|---|
| The project is open in the program | `furn` refuses to change it. Showing it, exporting the part list and writing drawings work |
| One command in a list fails | Nothing is changed |
| The file was changed outside while the program has it open | The program asks before it overwrites it |
| `furn new` with a name that exists | Refused. A file is never replaced |
| `furn export <file> --format xlsx list.xlsx` | The cut list as an Excel file. CSV and JSON go to the screen |
| `furn drawings <file> drawings.pdf [--paper a3] [--only cabinet\|parts]` | Overall, assembly and part drawings as PDF, see [Overall and assembly drawing](overall-and-assembly.md) and [Part drawings](part-drawings.md). An existing file is never replaced |
| Commands `addPanel`, `setPanel`, `removePanel`, `copyPanel`, `mirrorPanel`, `joinPanel`, `leavePanel` | Free panels of any size, attached to other parts, copied, mirrored and grouped, see [Free panels](free-panels.md) |
| `furn labels <file> labels.pdf [--sheet 70x37] [--start 5] [--outlines]` | A label for every part on A4 label sheets, see [Labels](labels.md) |
| `furn cutting <file> [<more files>]` | The cutting plan as JSON: sheets of each material, where every part lies, the cuts in the order of the saw with the size to set, waste, totals of bands and hardware, parts too large. Several files are cut together. See [Cutting plan](cutting.md) |
| `furn cutting <file> [<more files>] plan.pdf [--paper a3]` | The cutting plan as PDF: totals, then a page for every sheet with numbered cuts. An existing file is never replaced |
| Commands `createRoom`, `setRoom`, `setWall`, `splitWall`, `removeWall`, `addOpening`, `setOpening`, `removeOpening`, `addObstacle`, `setObstacle`, `removeObstacle`, `removeRoom` | The measured room, see [Room](room.md). Walls, openings and obstacles are numbered from 1 |
| Commands `addDesign`, `useDesign`, `renameDesign`, `removeDesign`, `copyDesign` | Several designs in one project, see [Designs](designs.md). Every `apply` starts with design 1; `useDesign` changes the design that the following commands change |
| Commands `addInstance`, `setInstance`, `removeInstance`, `makeUnique` | Pieces of furniture in the room, see [Room](room.md) |
| `furn new <file> --template wardrobe` | A new project from a template: baseCabinet, wallCabinet, bookcase, chestOfDrawers, wardrobe |
| The file is damaged | Refused |

**There is no undo in `furn`.** Copy the file first if it matters:

```powershell
Copy-Item kitchen.furn kitchen-backup.furn
```

The lock works only between programs of one Windows user on one PC. It does not notice a program on another PC, or a furniture program older than step 1.9.

**Privacy:** `furn` itself works offline and sends nothing. With a cloud AI, everything the AI reads (sizes, part names, file paths) goes to its provider.

## 4. Use it yourself

Examples in PowerShell, in the folder of your projects:

```powershell
$furn = "D:\FurnTool\furn.exe"

# A new cabinet: 800 x 720 x 560, 1 shelf, 2 doors, with the standards of your library
& $furn new kitchen.furn

# Show it: the long form, and the short form
& $furn show kitchen.furn
& $furn show kitchen.furn --brief
```

Commands are in a JSON file. Create it like this, because names in Cyrillic are kept correctly:

```powershell
@'
[
  {"do": "setWidth", "value": 900},
  {"do": "setShelves", "section": "inside", "value": 2},
  {"do": "setPartName", "part": "leftSide", "value": "Wall side"}
]
'@ | Set-Content changes.json -Encoding utf8

# Try first: shows the result and saves nothing
& $furn apply kitchen.furn changes.json --try --brief

# Apply and save
& $furn apply kitchen.furn changes.json --brief
```

Part list for Excel:

```powershell
[Console]::OutputEncoding = [Text.Encoding]::UTF8
& $furn export kitchen.furn --format csv | Set-Content parts.csv -Encoding utf8
```

The columns are separated by commas, and decimals use a point. If Excel shows everything in one column, or takes `396.5` for a date or text, import the file with **Data > From Text/CSV** and set the separator to comma and the locale to English.

Do not use `>` to write the CSV, and do not pipe commands with Cyrillic names into `furn apply ... -`. Windows PowerShell garbles the letters in both cases.

All commands and rules are in `furn help`.

## 5. Sections and parts

The inside of a cabinet is a section named `inside`. Shelves divide a section into rows, counted from the bottom. Dividers divide it into columns, counted from the left. Each row or column is a section again.

The bookcase from the examples:

```
+------------------+------------------+
|   inside/1/5     |                  |
+------------------+   inside/2/3     |
|   inside/1/4     |                  |
+------------------+------------------+
|   inside/1/3     |                  |
+------------------+   inside/2/2     |
|   inside/1/2     |                  |
+------------------+------------------+
|   inside/1/1     |   inside/2/1     |
+------------------+------------------+
      inside/1           inside/2
```

(The drawing is not to scale.)

- `inside/2/1` is the right column, lowest row.
- `inside/1#2` is the second shelf from the bottom in the left column.
- Other parts are `leftSide`, `rightSide`, `bottom`, `top`, `back` and `door:1`.
- Paths can change when something is added or removed. The `id` that `show` prints never changes.

## 6. What it cannot do yet

- Unequal doors in one section, handles and hardware (later in phase 2).
- A cabinet without a back panel.
- Free panels, and several pieces of furniture in one project.
- Change the library. Use the program for that.
- Change a project while it is open in the program (step 1.10).

## 7. Problems

| Message or symptom | Cause and solution |
|---|---|
| `projectOpen` | Close the project in the program, or wait until another tool has finished |
| `fileExists` | Choose another name. `new` never replaces a file |
| `fileChanged` | Another program changed the file at the same moment. Try again |
| `newerVersion` | The file is from a newer program. Run the `publish` line of section 1 again |
| `damaged` | The file is not a project, or was changed by hand. Restore a copy |
| `materialNotFound`, `bandNotFound` | Add it in **Library > Materials and bands**, or use one of the names in the message |
| `materialThickness` | One part can only get a material of the same thickness. For the whole cabinet, ask for another board |
| `fixedSizesTooLarge` | The exact sizes do not fit. Make the cabinet larger or a size smaller |
| `backDoesNotFit`, `pinsDoNotFit`, `plinthDoesNotFit` | See [Back, shelf pins and base](back-pins-base.md) |
| `jointDoesNotFit` | The joints are not possible with these sizes or measurements. See [Joints](joints.md) |
| `operationDoesNotFit` | A hole or groove would be outside its part, also after a resize. Move or remove it first |
| `noAutomaticSection` | One section in a group must stay automatic. Fix one size fewer |
| `usage` | The call was wrong. See `furn help` |
| Letters are garbled | See the PowerShell notes in section 4 |
| The program shows the old design | Open the file again |
