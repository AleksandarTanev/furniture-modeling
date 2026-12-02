# Part drawings

A page for every part: its sizes, grain, edge bands, and every hole and groove with its position. Made to drill and cut a part from the page alone.

## Use

1. **File > Drawings...** opens a window with all pages: first the [overall and assembly drawing](overall-and-assembly.md), then the part drawings. **Show** chooses one kind. The project does not change.
2. Choose the **Paper**: A4 or A3, always landscape. A3 gives a larger scale.
3. **Only the selected part** shows the drawing of the part that is selected in the program, for example to make it again.
4. **Save as PDF...** or **Print...** (or the print button of the viewer).

The window shows the cabinet as it was when it opened. After a change, open it again.

## What a page shows

| Where | What |
|---|---|
| Left | One or two **views** of the part, at a standard scale (1:1, 1:2, 1:5, 1:10, 1:20, 1:25, 1:50 ...) |
| Around a view | The side of the cabinet at each edge (FRONT, TOP, ...), with the band if the edge has one. Overall sizes in bold. The positions of holes and grooves, measured from the lower left corner |
| Right, top | **Title block:** part number and name, project, quantity, permanent IDs, material, finished size, cut size, grain, edge bands, scale and paper, date |
| Right, below | **The table:** every hole and groove, with its positions |
| Bottom right | Page number |

### The views

- A view shows a large face of the part **as you see it standing in front of that face**: "seen from the right" is the inside of the left side.
- **Up on the page is up in the cabinet.** Shelves, tops and bottoms are seen from above or below, with the back of the cabinet at the top of the page.
- A part gets a view for each large face that is drilled or grooved. A part without any gets one view.
- Holes in the **edges** are drawn as dashed lines in the first view, as deep as they go.

| Sign | Meaning |
|---|---|
| Circle | A hole in the shown face, at its real size (very small holes are drawn a little larger) |
| Circle with a cross | A hole through the part |
| Dashed rectangle at an edge | A hole in that edge |
| Gray rectangle | A groove or rebate in the shown face |
| Thick orange line at an edge | The edge has a band |
| Gray double arrow | The grain |

Holes have the colors of [Holes and fittings in 3D](marks.md): green dowels, red screws, purple cams, teal shelf pins, olive hinges, blue slides, black own holes. On a black and white printer the table still says what each hole is for.

### The table

The first line of each view says where positions are measured from, for example **x from the front edge, y from the bottom edge**. x runs to the right on the page, y up.

| Row | Example | Meaning |
|---|---|---|
| Holes in the face | `62× Ø5 × 10 shelf pin` · `x 37` · `y 96 to 2048, every 32` | 62 holes, 5 mm wide and 10 deep, 37 from the front, from 96 to 2048 above the bottom every 32 mm |
| | `4× Ø8 × 12 dowel` · `x 8, 492` · `y 30, 161.3` | Every x with every y: 4 holes |
| Holes in an edge | `3× Ø8 × 34 cam, left edge` · `9 from this face` · `y 37 to 543, every 253` | In the left edge, 9 mm from the shown face (the middle of an 18 mm board), at these heights |
| Grooves | `Groove 4 wide, 8 deep` · `x 566 to 570` · `y 0 to 2200` | The groove fills this rectangle. A rebate starts at an edge |
| | `Ø5 through` | A hole through the part |

A table that does not fit continues on the next page, marked **(continued)**.

## Rules

- **Every position is measured on the finished part, with its edge bands**, like everything in the program. Drill after banding.
- Holes and grooves are as they are in the model: your own, and those of joints, back, shelf pins, hinges, slides and drawer corners.
- **The part number is that of the [cut list](cut-list.md).** Parts of one row that are drilled differently get a drawing each: **3a**, **3b**. The left and right side are usually such a pair, because they are mirror images. Parts drilled alike share a drawing, and the quantity says how many.
- The **part IDs** are the first 8 characters of the permanent IDs. They stay the same when the cabinet changes; the part numbers may not.
- A position too close to the one before it is left out of the dimensions around the view, so that the numbers do not overlap. **The table always has all of them.**
- PDF files embed the font Arial of Windows, with only the letters used, so they look the same on every computer. Cyrillic names work. Numbers in the program's own pages follow the language of Windows; the tool `furn` writes a point.

## Limits

- The joint, hinge and slide measurements are still **examples**. Drill a sample before you drill real parts (see [Joints](joints.md)).
- There are no section views or enlarged details. The depth of a hole is in the table, not drawn.
- Tall parts on A4 come out small (a 2200 mm side at 1:20). Use A3 for them.
- The views are not turned to fill the page: up is always up in the cabinet.
- The grain arrow may lie over a hole in the middle of a part.
- [Labels](labels.md) carry the same part numbers.

By prompt: `furn drawings <file.furn> <out.pdf> [--paper a4|a3] [--only parts]`, see [Designing by prompt](furn-guide.md).
