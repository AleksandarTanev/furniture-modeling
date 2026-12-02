# Room

A project can have the room the furniture is for: its walls as you measured them, doors and windows, sockets, pipes and radiators, the colors of walls, floor and ceiling, and the [designs](designs.md) of the project placed in it. The room never changes a design.

## Use

1. **Room > Edit room...** opens a window beside the cabinet: the settings at the left, the **Plan** and **3D** at the right.
2. **Create a room** makes a room of 4000 × 3000, 2600 high, with walls of 100. Then enter your measurements.
3. Choose a **Wall** (in the list, or click it in the plan) and enter its **Length** and the **Corner at its start**.
4. Add **doors and windows** and **obstacles** to the wall that is chosen.
5. **Undo** (Ctrl+Z) works here as in the main window, for room and cabinet together. The room is saved with the project.

### Measuring a room

Go around the room **with the room on your left** (counterclockwise seen from above), starting at a corner. Wall 1 runs from the bottom left of the plan to the right.

For every wall, measure:

- its **length along the inner face**, in mm, from corner to corner;
- the **corner at its start**, inside the room: **90** for a square corner, **270** for a corner that points into the room (as in an L-shaped room), any other value for an angled wall, such as 135.

The program draws the walls one after another and **closes the room from the end of the second-to-last wall back to the start**. The last wall's length and the corners at both of its ends are therefore calculated, not measured. Enter the length you measured for the last wall anyway: the summary shows the calculated length, the measured one, and the difference. A difference of more than a few millimeters means that a length or a corner is not right.

**Example:** an L-shaped room. Wall 1: 4000. Wall 2: 1500, corner 90. Wall 3: 1500, corner 90. Wall 4: 2000, corner **270**. Wall 5: 2500, corner 90. Wall 6: measured 3510. The program calculates 3500 for wall 6: a difference of -10. Floor: 4000 × 1500 + 2500 × 2000 = 11 m².

**Split in two** makes two walls of half the length in a straight line, without changing the room. Use it to add a wall: split, then change the length and corner of each half. **Remove wall** removes a wall with its doors, windows and obstacles; the room closes again without it.

### Doors and windows

**Add door** (900 × 2000) and **Add window** (1200 × 1200, 900 above the floor) put the opening at the first free place of the wall. Then set:

| Field | Meaning |
|---|---|
| **From the start of the wall** | From the corner where the wall starts, along its inner face, to the opening |
| **Width**, **Height** | Of the opening |
| **Above the floor (sill)** | 0 for a door |

The plan draws a door with its swing into the room, hinged at the side nearer the start of the wall; the swing is only a drawing.

### Obstacles

Sockets, switches, pipes, radiators and other things on a wall that furniture must leave room for. Each is a box: **from the start of the wall**, **above the floor** (to its bottom), **width**, **height**, and how far it comes **out of the wall**. **Add obstacle** adds a socket of 80 × 80, 300 above the floor.

### Furniture

The designs of the project stand in the room as **pieces**. A piece is an instance of a design: change the design, and every piece of it changes.

1. Choose the design in the main window, and the wall in the room window.
2. **Place the current design at this wall** puts it with its back to that wall, after the last piece already there, or at the start of the wall.
3. Choose a piece in the list or click it in the plan, and set:

| Field | Meaning |
|---|---|
| **Design** | Which design it shows |
| **Against wall** | The wall it stands against, or **Free, anywhere** |
| **From the start of the wall** | From the corner where the wall starts, along its inner face, to the side of the piece nearer to that corner |
| **From the wall to its back** | A gap behind the piece, 0 for none |
| **x**, **y** of its front left corner, **Turned** | For a free piece: where the front left corner of its body is on the plan, and how far it is turned counterclockwise. 0 has its front to the bottom of the plan, 180 to the top, as against wall 1 |
| **Lowest point above the floor** | 0 stands on the floor, its legs or plinth included. A wall unit hangs at, for example, 1400 |

- **Edit its design** shows the design of the piece in the main window.
- **Make unique** gives this piece its own copy of the design, for example to make it narrower than the others. The copy becomes the current design.
- **Remove** takes the piece out of the room; the design stays.

The plan shows each piece by its outline, doors and back included, with a thick line at its front and the name of its design. The 3D view shows all their parts.

**Dragging.** Drag a piece in the plan with the mouse:

- When its back comes near a wall (within 14 pixels on the screen), it stands against that wall, turned to face the room, and follows the wall from then on.
- Along that wall, its sides snap to the ends of the wall and to the sides of the other pieces against it, so that pieces stand exactly side by side.
- Away from the walls it stands free, turned as it was; the position is rounded to whole millimeters.
- One drag is one undo step. For exact distances, type them in the fields.

**Warnings.** The room window lists, and the plan outlines in red:

| Warning | When |
|---|---|
| **Pieces … and … take the same space** | Their outlines overlap, and so do their heights. A wall unit above a base unit does not count |
| **Piece … reaches into a wall or stands outside the room** | Its outline goes beyond the inner face of a wall, or a wall passes through it |
| **Piece … takes the space of an obstacle** | It overlaps a socket, pipe, radiator or other obstacle, at its height |

Touching is not overlapping: pieces side by side, or a piece with its back on the wall, give no warning. Warnings never stop a change.

**Example:** a room of 4000 × 3000. The cabinet of 800 × 720 × 560 is placed at wall 1, 100 from its start: it takes 100 to 900 along the wall, and with its doors (18) and back (3) it comes 581 into the room.

A piece against a wall follows the wall: measure the wall again, and the piece stays at the same distance from its start. A wall with a piece against it cannot be removed; splitting it keeps the piece where it is.

### Colors

Walls, floor and ceiling each have a few colors to choose from. They are used in the plan and in 3D; the ceiling is not drawn yet, so that the room can be seen from above.

## Rules

- 3 to 50 walls. Lengths up to 100 m, corners between 0° and 360°, height 1000 to 20000, wall thickness up to 2000. Sizes to 0.01 mm.
- The walls must not cross each other, must go around counterclockwise, and the last wall must be at least 1 mm long. Otherwise the change is refused.
- A door, window or obstacle must lie within its wall and between floor and ceiling. Two openings in one wall may touch, not overlap. On the last wall, its calculated length counts.
- The thickness of a wall is only for drawing: walls go outward from the inner face, and outer corners are mitred.
- Changing the room is one undo step, like any change of the cabinet.

## Limits

- One room for each project, with its walls, openings and obstacles. Columns, niches, beams and sloped ceilings (P2), several rooms (P3) and a floor plan image to trace over (P3) are not possible yet.
- Doors and windows are rectangular openings; their frames are not drawn.
- Obstacles are boxes on a wall, not free-standing.
- Clearance is not checked: doors and drawers that cannot open, a piece in front of a door or window, and walkways (planned for later, P2).
- Pieces cannot be turned by dragging; type the angle of a free piece.
- A piece is the design as it is; changing its size only for this one place ("overrides") is not possible. Use **Make unique**.

By prompt: `createRoom`, `setRoom`, `setWall`, `splitWall`, `removeWall`, `addOpening`, `setOpening`, `removeOpening`, `addObstacle`, `setObstacle`, `removeObstacle`, `removeRoom`, `addInstance`, `setInstance`, `removeInstance`, `makeUnique`; `show` lists the room with its pieces. See [Designing by prompt](furn-guide.md).
