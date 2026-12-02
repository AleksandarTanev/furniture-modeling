# Doors and hinges

> **The measurements of hinges are examples.** Compare every one with the datasheet of your hinge, and drill a sample door and board first. No hinge is drilled until you choose **Cup hinges**.

## Doors of the whole front

Type the number of **Doors** on the left. They share the whole front equally.

## Doors of a space, column or row

1. In the **Inside** tab, click a space. For a divided one, click a part of it, then **Select around**.
2. Type the number in **Doors of this section**.
3. Choose **Where the doors are**: in front of the body (overlay) or inside the opening (inset).
4. For a single door, choose where its **hinges** are. With two or more, the outer doors open outwards.

**Doors of a section replace those of the sections around it and inside it.** A new cabinet has two doors over the whole front; they disappear when you give a space its own doors. Doors of other spaces stay. **Undo** brings back what was replaced.

Doors in front of [drawers](drawers.md) turn them into inner drawers.

If the whole inside is selected, these fields change the doors of the whole front.

**Example, a wardrobe with two columns:** set **Shelves** to 0 and **Dividers** to 1. Click the left space and set its doors to 1, then the same for the right space with hinges at the right.

## Sizes

| | Overlay | Inset |
|---|---|---|
| At the outside of the body | Up to **Doors: distance to the outside of the body** | Up to **Inset doors: gap on every side** from the board |
| At an inner divider or shelf | Up to the middle of the board, less half of **Gap between doors** | The same gap |
| Between doors of one section | **Gap between doors** | The same |
| In depth | In front of the body | Flush with the front of the body |

Sizes are rounded down to 0.1 mm. What is left over is at the right, or at the top.

**Example** (800 × 720, 18 mm board, margin 2, gap 3), divider in the middle: each overlay door is 716 × 396.5. An inset door in one of the openings of 373 × 684, with a gap of 2, is 680 × 369.

**An inset door needs loose shelves behind it.** A fixed shelf or divider at the front edge would be in its way, so the change is refused.

## Hinges

In the **Standards** tab, under **Inset doors and hinges**, choose **Cup hinges** and enter your measurements.

| Measurement | Example |
|---|---|
| **Cup**: diameter, depth | 35, 12.5 |
| **Cup: from the edge of the door to the edge of the cup** | 5, so its center is 22.5 from the edge |
| **Holes next to the cup**: diameter, depth | 8, 11 |
| **Holes next to the cup**: distance between them, farther inside than the center of the cup | 45, 9.5 |
| **Plate**: diameter, depth of the two holes | 5, 12 |
| **Plate: from the front edge of the board** | 37. For inset doors, the thickness of the door is added |
| **Plate: distance between the holes** | 32, one above the other |
| **Hinges: from the ends of the door** | 100 |
| **Hinges: largest distance between them** | 700. More hinges are added evenly: 2 up to 900 high, 3 up to 1600, 4 up to 2300 |
| **Hinges: warn if a shelf is closer than** | 35, from the center of the hinge |

- The cup and the plate are calculated from the same height, so they line up.
- A door that is less than three times **from the ends of the door** high has its hinges at a quarter of its height.
- **A hinge moves away from a shelf pin.** If its plate would be where a shelf rests on its pin, it moves up or down by whole millimeters, at most **Hinges: warn if a shelf is closer than**. A blue message says how far. If it cannot move far enough, the change is refused.
- **Doors on both sides of a divider:** their plates would drill into each other. The hinges of the door at the left of the divider are moved by **Shift if a panel is on the other side** (under **Joints**): the uppermost down, the others up.
- An additional shelf pin hole that would meet a plate is left out.
- If a hole would be outside its part or meet another hole, the change is refused.

**Kinds of hinge** in the **Hardware** line. The arm of the hinge must fit:

| Kind | For |
|---|---|
| In front of a side | A door that covers the edge of a side |
| In front of half a divider | A door that covers half of the edge of a divider |
| Inset | An inset door |

## Warnings

In blue, in the **Standards** tab:

- **No side or divider behind its edge:** the door has no hinges. This happens to the middle one of three doors over the whole front. Give the spaces their own doors.
- **A shelf may be in the way of a hinge:** change the height of the shelf, or the distance of the hinges from the ends.

## Limits

- All hinges are the same. There are no handles, sliding doors, lift doors, glass or frames yet.
- Doors of one section have the same width. They do not cover a plinth.
- If a section disappears, its doors do as well, also when a divider is removed and one of its neighbors remains. Type their number again, or undo.
- The program does not know how wide a door opens, what it weighs, or whether it hits something. It does not check that a hinge exists for the overlay.
- A plate with other holes than two, one above the other, is not possible yet.
- Holes that you drilled yourself are not compared with those of hinges. This comes with step 2.6.

By prompt: `setDoors`, `setDoorMount`, `setDoorHinges`, `setHinges` and `setStandard`, see [Designing by prompt](furn-guide.md).
