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
- Where nothing is near, it stays attached to what it was attached to, at a distance of whole millimeters.
- One drag is one undo step (Ctrl+Z).

### Position

There is one line for **Left–right**, **Front–back** and **Height**. Each says what the panel is attached to, such as:

> Bottom of the panel at the Top of Shelf 1, plus **0**

The number is the distance from that point. Type another one to move the panel exactly, for example 100 to lift it 100 mm above the shelf. *The body* means the cabinet itself: 0 is its left side, its front, or its bottom.

### Copies

Under **Copies**, with a panel selected:

1. Type how many copies, and every how many mm. The distance starts as the size of the panel in the chosen direction, so that copies lie next to each other.
2. Choose the direction: **Left–right**, **Front–back** or **Height**.
3. Click **Copy**.

Copies are new parts with their own permanent IDs, at the end of the list. They have the name, material, bands and holes of the original. **They are attached like the original**, only further along: copies of a panel on the middle of the body stay at the same distances from the middle when the cabinet gets wider. Copying a panel copies its whole group (see below).

Example: three shelves of a drawer box, 100 apart: select the lowest one, choose **Height**, type 2 copies every 100, and click **Copy**.

### Mirror image

**Mirror left–right** adds a mirror image of the panel and its group, across the middle of the body. A panel attached to the left side gets a mirror image attached to the right side, at the same distance. Holes, grooves and bands are mirrored too: a band on the left end is on the right end of the mirror image.

A part is mirrored to the part at the mirrored place. A part in the middle, such as the bottom, is its own mirror image. If there is none, the mirror image is attached to the body.

### Groups

**Moves with** makes a panel move with another panel, the lead of its group. The panel stays where it is: it is attached to the lead on all three directions. Drag the lead, or type its position, and the whole group moves. Copying or mirroring the lead copies or mirrors the whole group.

- Below the choice, the selected panel shows the panels that move with it.
- **(nothing: stays where it is)** takes a panel out of its group. It stays where it is, attached to the body.
- Dragging a panel of a group moves it within the group. If it snaps to another part, it is attached to that part instead, and leaves the group in that direction.
- A panel cannot move with a panel that moves with it.

## Rules

- **A panel moves with the part it is attached to.** Attached to the top of a shelf, it stays on the shelf when the cabinet gets higher and the shelf moves. Attached to the middle of the body, it stays in the middle when the cabinet gets wider.
- **A part that a panel is attached to cannot be removed,** for example by fewer shelves or no doors. The program says so. Drag the panel elsewhere, or remove it, first.
- A panel can be attached to another panel that was added before it, not after.
- Panels may overlap other parts. That is not refused, but it is a [warning](templates-and-warnings.md).
- A new panel has no bands and grain along its length if the material has grain. Change them as for any [part](parts.md).
- Sizes have the same steps and limits as the cabinet (0.1 mm, at most 5000). At most 200 panels.
- Panels get no joints, shelf pins or other fittings: drill them yourself with [holes](drilling.md).

## Limits

- Mirror images are only left to right. Copies run along one direction at a time.
- Copies and mirror images do not change when the original changes later: they are panels of their own. A group moves together, but its members can be changed one by one.
- Panels cannot be turned at an angle: they always lie along the cabinet.
- Snapping uses the sides and middles of the parts, not holes or the corners of the edges.
- A panel cannot be attached to two parts at once along one direction, so it does not grow when the space between them changes.
- Saved in project files of format 12. An older program cannot open them.

By prompt: `addPanel`, `setPanel`, `removePanel`, `copyPanel`, `mirrorPanel`, `joinPanel` and `leavePanel`, see [Designing by prompt](furn-guide.md).
