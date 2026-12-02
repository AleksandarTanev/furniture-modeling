# Drilling: holes, grooves and rebates

## Use

1. Select a part and open the **Drilling** tab.
2. Click **+ Hole**, **+ Groove** or **+ Rebate**. It starts on the large face that looks into the cabinet.
3. Type the values. Click an entry in the list to change it later, or **Remove** to delete it.

| Hole | Meaning |
|---|---|
| **Face** | One of the two large faces or the four edges, named by where it is in the cabinet |
| **First distance from**, **Second distance from** | The sides that the center is measured from. Choosing the opposite side does not move the hole |
| **First distance**, **Second distance** | To the center of the hole |
| **Diameter** | |
| **Depth (empty = through)** | |

| Groove or rebate | Meaning |
|---|---|
| **Face** | One of the two large faces |
| **Distance from**, **Distance** | From a side of the face to the near edge of the groove. The groove runs parallel to that side. A distance of 0 makes it a rebate |
| **Width**, **Depth** | |
| **Stop before bottom / left / front**, **Stop before top / right / back** | How far before the end it stops. 0 runs out of the part |

**Example, a groove for the back panel in the left side:** select the left side, click **+ Groove**, and set distance from back 10, width 4, depth 8.

In the 3D view, grooves and rebates are cut out, and holes are dark cylinders. **Transparent** shows how deep they go.

## Rules

- Everything is measured on the **finished** part, with its edge bands.
- Positions stay right when the part is resized: 37 from the front stays 37 from the front.
- A hole must be completely inside its face, and not deeper than the part. A groove must be less deep than the board.
- **A change that would leave a hole or groove outside its part is refused,** for example a lower height or a thinner board. Move or remove it first.
- Values have up to two decimals. A part can have up to 500 holes and grooves.
- Moving a hole to a face where it does not fit, or between a large face and an edge, puts it in the middle of the new face.

## Limits

- Holes and grooves may overlap. The warning comes with step 2.6.
- They cannot be copied or mirrored to another part. For holes that connect two parts, use [joints](joints.md).
- The selected hole is not highlighted in the 3D view.
- Grooves for the back and holes for shelf pins are [calculated](back-pins-base.md), and cannot be changed one by one.
- The part list shows drilled parts in separate rows, but not their drilling. The [part drawings](part-drawings.md) show it.
- Measuring in the 3D view does not snap to holes.

By prompt: `addHole`, `addGroove` and `removeOperation`, see [Designing by prompt](furn-guide.md).
