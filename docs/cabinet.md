# Cabinet

## Use

Type **Width**, **Height**, **Depth** and the number of **Doors** on the left. The parts, the 3D view and the part list at the bottom change while you type. Both `800,5` and `800.5` work.

These are the sizes of the **body**. Doors are in front of it and the back panel is behind it, so they add to the depth. Where the back is, and what is below the body, can be [chosen](back-pins-base.md).

## How parts are calculated

| Part | Finished size |
|---|---|
| Side | height × depth |
| Top / bottom | (width − 2 boards) × depth |
| Door | (height − 2 margins) × (width − 2 margins − gaps) / number of doors |
| Back, behind the body | (width − 2 margins) × (height − 2 margins) |
| Shelf, divider | See [Inside](inside.md) |

Gaps, margins and thicknesses come from the [standards](standards-and-library.md).

**Finished size** includes the edge bands. **Cut size** is what you saw: the finished size, minus the thickness of each band, plus the pre-milling allowance for each banded edge.

Example with the example standards (18 mm board, 1 mm band), 800 × 720 × 560:

| Part | Qty | Finished | Cut |
|---|---|---|---|
| Side | 2 | 720 × 560 | 720 × 559 |
| Top / bottom | 2 | 764 × 560 | 764 × 559 |
| Shelf | 1 | 762 × 540 | 762 × 539 |
| Door | 2 | 716 × 396.5 | 714 × 394.5 |
| Back | 1 | 796 × 716 | 796 × 716 |

## Undo

**Undo** (Ctrl+Z) and **Redo** (Ctrl+Y or Ctrl+Shift+Z) work for every change of the cabinet, its parts and its standards.

- One visit to a field is one step, however much you type.
- Text that is not possible is explained in red, and the last valid cabinet stays on the screen. If you leave the field, the value from before your visit returns.
- With impossible text in a field, Ctrl+Z first discards only that text.
- Selecting, hiding and views are not steps.

## Rules and limits

- Sizes are in steps of 0.1 mm and at most 5000 mm.
- Doors share the front equally. What does not divide evenly is rounded down, and the rest stays at the right margin.
- A comma is always a decimal separator: `1,000` means 1 mm.
- Parts that differ in size, material, bands, grain, name or drilling get separate rows in the part list. The list does not show the drilling itself.
- Doors cannot follow the divisions inside yet, and a cabinet cannot be without a back panel.
