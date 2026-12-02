# Labels

A sticky label for every part, printed on A4 sheets of labels in a normal printer. Stick it on the part after cutting, so that everyone knows which part it is and which drawing belongs to it.

## Use

1. **File > Labels...** opens a window with the sheets. The project does not change.
2. Choose the **Sheet**: the size of your labels.
3. **Start at label:** on a sheet that was used before, the number of the first free label. Labels are counted by rows, from the top left: on a sheet of 3 × 8, label 4 is the first of the second row.
4. **Only the selected part** prints the label of the part that is selected in the program, for example to make it again.
5. **Print...** or **Save as PDF...**.

**Before the first real print:** tick **Outlines**, print one page on plain paper, and hold it against a sheet of labels in front of a light. If the outlines do not lie on the labels, check that the printer prints at 100 % ("actual size", not "fit to page"). Then untick Outlines.

## Sheets

| Sheet | Labels | Size of a label |
|---|---|---|
| 3 × 8 (the usual one) | 24 | 70 × 37 mm |
| 3 × 7 | 21 | 70 × 42.3 mm |
| 2 × 8 | 16 | 105 × 37 mm |
| 3 × 7, with gaps (Avery L7160 type) | 21 | 63.5 × 38.1 mm |
| 2 × 7, with gaps (Avery L7163 type) | 14 | 99.1 × 38.1 mm |

The first three have labels that touch each other and fill the sheet; the last two have a margin and gaps between the labels.

## What a label shows

![A label](labels-example.png)

| Where | What |
|---|---|
| Top, large | The **part number**, the same as on the [part drawings](part-drawings.md), the [assembly drawing](overall-and-assembly.md) and the [cut list](cut-list.md): **1a** for the left side, **1b** for the right |
| Next to it | The name of the part |
| Bold | Finished size: length × width × thickness |
| Below | Cut size (what is sawn) and material |
| Bottom | Project, the first 8 characters of the permanent ID, and which part of the drawing it is, such as **2 of 5** |
| Right | The part as a rectangle, its length across and its front edge at the bottom. **Thick lines are banded edges.** The arrow is the grain |

## Rules

- One label for each part. A row of 5 shelves gives 5 labels, "1 of 5" to "5 of 5".
- The number, sizes and material are those of the part drawing and the cut list, so a label always matches them.
- The permanent ID stays the same when the cabinet changes; part numbers may change. Print new labels after a change.
- Text that is too long for the label is shortened with "…".

## Limits

- Only A4 sheets. Label printers with rolls, other sheets and your own sizes are not possible yet.
- The program does not remember which labels of a sheet are used. Type the start each time.
- No QR code (planned later, P3).

By prompt: `furn labels <file.furn> <out.pdf> [--sheet 70x37] [--start 5] [--outlines]`, see [Designing by prompt](furn-guide.md).
