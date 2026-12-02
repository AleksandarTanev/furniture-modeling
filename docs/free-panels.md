# Free panels

A panel of any size that you place yourself: a tray, a filler, a partition in a drawer space, an extra shelf where the sections do not put one. It is a part like the others: it is in the [cut list](cut-list.md), gets a [part drawing](part-drawings.md) and a [label](labels.md), and can have a name, another material, bands and [holes](drilling.md).

## Use

1. Click **+ Panel** above the part tree. A panel of 400 × 300 in the normal board appears, lying on the bottom, at the front, in the middle, and is selected. Free panels are at the end of the part tree.
2. In the part properties, set:
   - **Length** and **Width**: its finished size, with bands.
   - **Lies**: *lying, like a shelf*; *standing, like a side*; or *standing, like a back*.
   - **Material**: any material, of any thickness.
3. Place it: **drag it in the 3D view**, or type the distances under **Position**.
4. **Remove panel** deletes it.

### Dragging

- Select the panel, then press on it in the 3D view and drag. Release to place it.
- It moves in the plane that faces you most: seen from the front, left–right and up–down; seen from above, left–right and front–back. Use the views **Front**, **Top**, **Left** and so on for a straight move.
- While you drag, a side or the middle of the panel **snaps** to a side or the middle of a part near it, when it comes within about 14 pixels. Then the panel is **attached** to that part.
- Where nothing is near, the position is a whole millimeter from the body.
- One drag is one undo step (Ctrl+Z).

### Position

There is one line for **Left–right**, **Front–back** and **Height**. Each says what the panel is attached to, such as:

> Bottom of the panel at the Top of Shelf 1, plus **0**

The number is the distance from that point. Type another one to move the panel exactly, for example 100 to lift it 100 mm above the shelf. *The body* means the cabinet itself: 0 is its left side, its front, or its bottom.

## Rules

- **A panel moves with the part it is attached to.** Attached to the top of a shelf, it stays on the shelf when the cabinet gets higher and the shelf moves. Attached to the middle of the body, it stays in the middle when the cabinet gets wider.
- **A part that a panel is attached to cannot be removed,** for example by fewer shelves or no doors. The program says so. Drag the panel elsewhere, or remove it, first.
- A panel can be attached to another panel that was added before it, not after.
- Panels may overlap other parts. That is not refused, but it is a [warning](templates-and-warnings.md).
- A new panel has no bands and grain along its length if the material has grain. Change them as for any [part](parts.md).
- Sizes have the same steps and limits as the cabinet (0.1 mm, at most 5000). At most 200 panels.
- Panels get no joints, shelf pins or other fittings: drill them yourself with [holes](drilling.md).

## Limits

- Panels cannot be copied, mirrored or arranged in rows yet (step 1.6b).
- They cannot be turned at an angle: they always lie along the cabinet.
- Snapping uses the sides and middles of the parts, not holes or the corners of the edges.
- A panel cannot be attached to two parts at once along one direction, so it does not grow when the space between them changes.
- Saved in project files of format 12. An older program cannot open them.

By prompt: `addPanel`, `setPanel` and `removePanel`, see [Designing by prompt](furn-guide.md).
