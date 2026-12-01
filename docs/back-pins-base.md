# Back panel, shelf pins and base

In the **Standards** tab, under **Back, shelf pins and base**. Everything follows the cabinet when you change it.

> **The measurements are examples.** Compare every one with your fittings and tools, and make a sample before you drill or mill real boards. Nothing changes until you choose something, and older projects stay as they are.

## Back panel

**Where the back panel is:**

| Choice | Meaning |
|---|---|
| **Behind the body** | As big as the body, minus the margin on every side |
| **In a rebate** | At the rear edges of sides, top and bottom. The rebate is as wide as the back is thick |
| **In a groove** | In a groove in sides, top and bottom |

With a rebate or groove:

- Size of the back = inside of the body + 2 × depth − 2 × clearance.
- **Shelves and dividers become less deep,** because they end before the back.
- Grooves and rebates run through the whole length of the part. If the sides reach the floor, those of the sides stop at the lower edge of the body.
- A back in a groove is in the middle of its width.

**Example** (800 × 720 × 560, 18 mm board, 3 mm back, groove 4 wide, 8 deep, 10 from the rear edge, clearance 1): the back is 778 × 698, and shelves and dividers can be 546 deep.

| Measurement | Example |
|---|---|
| **Back: depth of the rebate or groove** | 8 |
| **Back: clearance on every side** | 1 |
| **Back: groove from the rear edge** | 10 |
| **Back: width of the groove** | 4 |

## Shelf pins

Only loose shelves have pins. **Holes for shelf pins:**

| Choice | Meaning |
|---|---|
| **Around each shelf** | Holes exactly where the shelf is drawn, and a few above and below |
| **Full rows** | Holes on a fixed grid (the 32 mm system), from board to board. **Shelves then sit at the nearest hole.** A blue message says how much higher or lower than drawn |

If the height of a space must be exact, use **Around each shelf**, or make the shelf fixed.

| Measurement | Example |
|---|---|
| **Pins: diameter**, **Pins: depth** | 5, 10 |
| **Pins: front row from the front** | 37, from the front edge of the body |
| **Pins: rear row from the rear** | 37, from the rear end of the shelves |
| **Pins: distance between holes** | 32 |
| **Pins: from the hole to the shelf** | 2.5, from the center of the hole to the lower face of the shelf. It depends on your pins |
| **Pins: least distance from other boards** | 60, for additional holes and full rows |
| **Pins: additional holes above and below** | 2 each |
| **Pins: height of the grid of full rows** | 64, from the lower edge of the body |

- The rows at the left and right of a shelf are at the same height.
- A divider can have pins on both faces. Those on its left face are moved inwards by **Shift if a panel is on the other side**, so that the holes do not meet.
- An additional hole that would meet a joint, a groove or another hole is left out. If that happens to a hole that a shelf rests on, the change is refused.

## Below the cabinet

The height of the cabinet is that of the **body**. A base is below it and adds to the total.

| Choice | Meaning |
|---|---|
| **Nothing** | |
| **Legs** | Counted and placed. No holes are drilled for them |
| **Legs and plinth** | And a plinth over the full width, in front of the legs |
| **Sides to the floor, with plinth** | Longer sides, with a plinth between them |

| Measurement | Example |
|---|---|
| **Base: height** | 100 |
| **Plinth: set back from the front** | 50 |
| **Plinth: gap to the floor** | 0 |
| **Legs: distance from the edges** | 50 |
| **Legs: largest distance between them** | 800. More legs are added evenly |

The plinth is a part like the others: you can select it, name it and change its material and bands.

## Hardware

The line **Hardware:** at the bottom counts what the cabinet needs: dowels, confirmat screws, cams with bolts, shelf pins (4 for each loose shelf) and legs with their positions.

## Where to see it

Select a part and open the **Drilling** tab: **Joints, back and shelf pins (calculated)** lists every groove and hole with its position. They are also in the [3D view](marks.md): click one in the list to find it.

## Limits

- All cabinets of a project have the same choice. There are no different pins for single shelves.
- Legs are drawn as [simple shapes](marks.md). Their holes are not drilled.
- **Legs can stick through the plinth.** With the example measurements they do: set **Legs: distance from the edges** to at least the set back of the plinth + its thickness + half of your leg.
- A cabinet cannot be without a back panel.
- A plinth has no edge bands and no joints unless you add them.
- Holes that you drilled yourself are not compared with these. This comes with step 2.6.
- The program does not know whether a leg is in the way of a divider joint.

By prompt: `setBack`, `setPins`, `setBase` and `setStandard`, see [Designing by prompt](furn-guide.md).
