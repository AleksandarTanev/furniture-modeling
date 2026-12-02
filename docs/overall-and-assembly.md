# Overall and assembly drawing

Two pages for the whole cabinet: what it looks like and how big it is, and how its parts go together. With the [part drawings](part-drawings.md), they are meant to let someone who did not design the cabinet build it.

## Use

**File > Drawings...** opens the drawings. The first two pages are the overall and the assembly drawing; the part drawings follow. **Show: Overall and assembly** shows these two pages alone. Paper, PDF and printing work as for the [part drawings](part-drawings.md).

## Overall drawing (page 1)

| View | Shows |
|---|---|
| **Seen from the front** | The cabinet with doors, drawer fronts and base. Width below, height at the left: base and body, and the total |
| **Seen from the right, front at the left** | Depth below: doors, body and back, and the total. Legs are gray |
| **Seen from above, front at the bottom** | The outline from above |

- **Doors:** the dashed lines on a door meet at the side of its hinges.
- Doors, drawer fronts and the plinth have their **part numbers** in circles.
- The title block gives the **outside** size (with doors, back and base), the size of the **body** and the height of the **base**, as width × height × depth.

## Assembly drawing (page 2)

| View | Shows |
|---|---|
| **Seen from the front, without doors and drawer fronts** | Sides, top, bottom, shelves, dividers, drawer boxes and back |
| **Seen from the right, without the right side** | How deep shelves, back, doors and drawer boxes sit |

- Every part that can be seen has its **part number** in a circle: the number of its part drawing, such as **1a** for the left side and **1b** for the right side. Use it to find the drilling of the part.
- Below the front: the **widths** of sides, dividers and the columns between them, and the total.
- Inside each column: the **clear heights** between top, bottom and shelves, from board to board. Use them as spacers when you mount fixed shelves.
- Below the side: doors, body and back.
- At the right: the **parts** (number, name, quantity, finished size length × width × thickness, material) and the **hardware** to buy.

A parts list that does not fit continues on the next page, marked **(continued)**.

## Rules

- The drawings are made from the model: what you see is exactly what the cut list and the part drawings say.
- Views are drawn without perspective. A nearer part hides what is behind it.
- A part number is put on a point of the part that no nearer part covers, as near to its middle as possible. A part that is hidden everywhere, such as the left side seen from the right, has no number there.
- Sizes are in mm, measured on finished parts.

## Limits

- No exploded view and no step-by-step instructions: the order of assembly is up to the workshop.
- Part numbers may overlap where many small parts meet, such as drawer boxes. The parts list has all of them.
- The side view is taken at the right column. Shelves of other columns are hidden behind the dividers.
- Hinges, slides and other fittings are not drawn, only legs. Their positions are on the part drawings.
- The joint, hinge and slide measurements are still **examples**. Drill a sample first (see [Joints](joints.md)).

By prompt: `furn drawings <file.furn> <out.pdf> [--only cabinet]`, see [Designing by prompt](furn-guide.md).
