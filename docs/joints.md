# Joints

Joints drill matching holes into both panels: into the face of one and the end of the other. They follow every change of the cabinet.

> **The measurements are examples.** They are not from your fittings. Compare every one with the datasheet, and drill a [sample](#drill-a-sample-first) before you drill real boards. For this reason, no joint is made until you choose a type.

## Use

In the **Standards** tab, under **Joints**:

1. Choose a type for **Top and bottom to the sides**, **Fixed shelves** and **Dividers**.
2. Enter your measurements.
3. Read the blue warnings, if there are any.
4. Select a part and open the **Drilling** tab. **Joints, back and shelf pins (calculated)** lists every hole with its position.
5. **Save as my defaults**, so that new projects use them.

**Transparent** shows the holes and the fittings inside the boards. See [Holes and fittings in 3D](marks.md).

## Types and example measurements

| Type | In the face of the board | In the end of the panel |
|---|---|---|
| Dowels | Ø8, 12 deep | Ø8, 20 deep |
| Confirmat screws | Ø7, through | Ø5, 40 deep |
| Cams | Ø5, 12 deep, for the bolt | Ø8 up to the center of the cam. The cam: Ø15, 13.5 deep, 34 from the end, in the large face of the panel |
| Cams and dowels | Like cams, and one dowel 32 from the first and the last cam, towards the middle | |

## Where joints are

| Measurement | Example |
|---|---|
| **First joint from the front** | 37 |
| **Last joint from the back** | 37 |
| **Largest distance between joints** | 300. More joints are added evenly until no distance is larger |
| **Shift if a panel is on the other side** | 16 |

Positions are measured from the front and rear end of the contact between the two panels. If it is too short for both distances, there is one joint in the middle.

**Example:** in a cabinet 560 deep, joints are at 37, 280 and 523 from the front.

All joints are in the middle of the thickness of the panel that ends there.

## Rules

- **Loose shelves, doors and the back panel have no joints.** A shelf that a divider touches is fixed, so it has.
- **Cams** are below the bottom panel and the shelves, above the top panel, and at the right of dividers.
- **Panels on both sides of a board** (two fixed shelves at one divider, for example) would drill into each other. Therefore the joints of one of them are moved: the last one to the front, the others to the back.
- **Screws with a panel on the other side:** only one of the two panels can be screwed through the board. The other gets dowels, and a warning says so. A second warning names the screws that must be driven in first.
- **A joint that does not fit is refused,** as is a change that would make it impossible: if a hole would be outside its part, or if the holes of two joints would meet. The cabinet stays as it was.
- Joint holes cannot be changed one by one. They come from the standards.
- Joints do not split rows in the part list: the left and the right side stay one row, although their drilling is mirrored.
- Projects that were made before joints existed have none until you choose them.

## Drill a sample first

1. Cut two offcuts of your board, about 100 × 100.
2. Choose a type and enter your measurements.
3. Select the left side. In the **Drilling** tab, find the first hole, for example `Hole Ø8, depth 12 — right face: 9 from bottom, 37 from front`. Drill it into the face of the first offcut: 9 from one edge, 37 from the edge next to it.
4. Select the bottom panel, and find its hole in the left face with the same distance from the front. Drill it into the end of the second offcut. For cams, also drill the cam hole.
5. Assemble, and check that the edges are flush, the fitting holds, and nothing comes out on the other side.
6. Correct the measurements, and repeat until it is right.

## Limits

- All joints of one kind use the same type. They cannot be switched off or moved one by one.
- Holes that you drilled yourself are not compared with joint holes. This comes with step 2.6.
- Dowels of different lengths, and more fittings in one cabinet, are not possible yet.
- The program knows positions and sizes, not your machine or the strength of a joint.
- The holes are on the [part drawings](part-drawings.md). Mirrored parts, such as the left and right side, get a drawing each.

By prompt: `setJoint` and `setStandard`, see [Designing by prompt](furn-guide.md).
