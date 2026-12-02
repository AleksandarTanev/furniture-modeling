# Drawers and slides

> **The measurements are examples.** The size of every box depends on them. Compare them with the datasheet of your slides, and build one sample drawer before you cut the others. No slide is drilled until you choose one.

## Use

1. In the **Inside** tab, click a space that is not divided. Set its **Shelves** and **Dividers** to 0 if necessary.
2. Type the number in **Drawers of this space**.
3. Choose the **Fronts of the drawers**: in front of the body (overlay), inside the opening (inset), or none (inner drawers, behind doors).
4. If they should not be equal, type the **heights of the fronts** from the bottom, separated by `;`. Empty means automatic.
5. In the **Standards** tab, under **Drawers and slides**, choose the materials of the boxes, the **Slides** and your measurements.

**Example, a chest of drawers:** 800 × 720 × 560, **Shelves** 0, 3 drawers, heights `; ; 140`. The upper front is 140 high, and the two others share what is left: 285 each.

## Drawers and doors

- Drawers with fronts **replace the doors in front of them.** A new cabinet has two doors over the whole front; they disappear. Doors of other spaces stay.
- If you give the cabinet or the space doors later, the drawers become **inner drawers**. If you then choose another front, the doors disappear.
- **Undo** brings back what was replaced.

A wardrobe: divide it with **Dividers**, give one space drawers, choose **inner**, and then give that space doors.

## How a drawer is calculated

| Part | Finished size |
|---|---|
| Front | Like a door of the same space. Fronts above each other have **Gap between doors** between them |
| Box side (2) | slide length × box height |
| Box front and box back | (box width − 2 box boards) × box height, between the sides |
| Bottom | (box width − 2 × e) × (slide length − 2 × e), with e = box board − depth of the groove + clearance |

- **Box width** = width of the space − 2 × **room on each side of the box**.
- **Box height** goes from **above the lower edge** to **below the upper edge** of the front, or of the opening where the front is larger.
- **The box is as long as the longest slide that fits:** depth of the inside − set back − distance from the front − room behind.
- With inset fronts, the box starts behind the front. Inner drawers are set back.
- The sides, front and back of the box have a band on the upper edge. The bottom is in grooves on all four sides, which run through.

**Example** (800 × 720 × 560, 3 equal drawers, example measurements):

| Part of the lowest drawer | Finished |
|---|---|
| Front | 236.6 × 796 |
| Box side | 550 × 180.6 |
| Box front and back | 706 × 180.6 |
| Bottom | 720 × 532 |

## Measurements

| Measurement | Example |
|---|---|
| **Box:** above the lower edge, below the upper edge | 15, 25 |
| **Inner drawers: set back** | 30 |
| **Groove of the bottom:** from the lower edge, depth, wider than the bottom | 10, 8, 0.2 |
| **Bottom: clearance on every side** | 1 |
| **Slide:** room on each side of the box | 13 |
| **Slide:** its middle from the lower edge of the box | 37 |
| **Slide:** from the front of the box, room behind it | 3, 5 |
| **Slide:** shortest, step, longest | 250, 50, 600 |
| **Slide:** first hole in the board, first hole in the box, from the front of the slide | 34, 45 |
| **Slide:** distance between holes, diameter, depth | 224, 3, 8 |
| **Front screws:** from the ends of the box front | 50 |
| **Front screws:** hole through the box front; diameter and depth in the front | 4; 2.5, 10 |

## Corners of the box

**Corners of the boxes** in the **Standards** tab: **Not drilled** (join them as you are used to) or **Dowels**.

Dowels go from the inner face of each side into the end of the box front and back, in the middle of their thickness. They use the dowel measurements of [joints](joints.md) (example: Ø8, 12 into the side, 20 into the end).

| Measurement | Example |
|---|---|
| **Corner dowels: from the lower and upper edge of the box** | 30 |
| **Corner dowels: largest distance between them** | 150. More are added evenly |

**Example:** a box 180.6 high gets dowels at 30 and 150.6 above its lower edge in each corner, 8 in the drawer. A dowel that meets the groove of the bottom is refused.

## Drilling

With **Slides: at the sides of the box**:

- Holes in the board and in the side of the box, all at the same height.
- Two screws through the box front into the front, in the middle of the height of the box.
- Holes that would be beyond the end of the slide are left out.
- If a hole would be outside its part or meet another hole, the change is refused.

The grooves are always there. The **Hardware** line counts screws and pairs of slides with their length.

**Inner drawers next to a hinge** are reported in blue in the **Standards** tab, because the hinge can be in the way of the box. Use a distance piece or another hinge.

## Where to see it

The parts of drawers are in the **Parts** list, inside their space. **Show doors** also hides the fronts. Slides are drawn as bars between box and board.

## Limits

- Only slides at the sides of the box. Undermount slides need another box, and come later.
- All drawers have the same slides and the same box. The box is always as high as its front allows.
- Drawers cannot be next to each other without a divider between them. At most 50 in a space.
- A space with drawers cannot be divided. Set its drawers to 0 first.
- If the space disappears, its drawers do as well.
- The holes are in one line, at equal distances. Slides with another pattern are not possible yet.
- There are no handles. The program does not know the load of a slide, or whether the bottom bends.

By prompt: `setDrawers`, `setDrawerFront`, `setDrawerHeights`, `setSlides`, `setDrawerBoard`, `setDrawerBottom` and `setStandard`, see [Designing by prompt](furn-guide.md).
