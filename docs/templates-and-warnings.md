# Templates and warnings

## Templates

**File > New from template** starts a new project. Like **New**, it uses the standards of your library.

| Template | Body | Inside |
|---|---|---|
| **Base cabinet** | 800 × 720 × 560 | 1 shelf, 2 doors (the example of the design document) |
| **Wall cabinet** | 800 × 720 × 320 | 2 shelves, 2 doors |
| **Bookcase** | 800 × 2000 × 300 | 5 shelves, no doors |
| **Chest of drawers** | 800 × 900 × 500 | 4 drawers with overlay fronts |
| **Wardrobe with drawers** | 1000 × 2200 × 580 | Left: 5 shelves. Right: hanging room above a fixed shelf, 700 above the bottom, with 3 inner drawers below it. One door for each column, opening outwards |

Everything can be changed afterwards. A template is only its shape: gaps, boards, joints and fittings come from your standards.

**A template that your standards do not allow is refused, with the reason.** Example: with **Around each shelf** pins, **Cup hinges** and 0 for **Hinges: warn if a shelf is closer than**, a hinge of the wardrobe would be where a shelf rests, and cannot move away from it. Choose other measurements, or start from the template with your defaults off and add them afterwards.

There is no template for a desk yet.

## Warnings

Below the parts on the left, in orange. They never stop a change. **Click a warning** to select its part, and the hole or groove if it is about one.

| Warning | When |
|---|---|
| **… and … are at the same place** | Two parts overlap. What is in a groove or rebate of the other part (a back, the bottom of a drawer) does not count. Touching faces do not count |
| **… is larger than a sheet** | The cut size does not fit on a sheet, with the grain of the part along the length of the sheet. A part without grain may be turned |
| **A hole or groove that you added meets another one** | Your own hole or groove meets another hole or groove of the same part: yours, a joint, a pin, a hinge, a slide or a groove for the back |

The size of the sheet is in the **Standards** tab: **Sheet: length, along the grain** and **Sheet: width**. Example: 2800 × 2070.

**Example:** set the height to 2900. The sides, the doors and the back are reported, because they are longer than 2800.

## Rules

- The program never makes overlapping parts or holes that meet by itself: such a change is refused. Warnings are about what you changed by hand, and about sizes.
- A hole that meets another one on the other face of the board is reported only if they really meet: 12 + 6 in 18 touch, but do not meet.

## Limits

- One sheet size for all materials. Different sheets come with the cutting plans (phase 4).
- Edge trim and saw kerf are not taken into account yet. A part that just fits may not fit in the cutting plan.
- Hardware is not checked against parts: a slide can meet a hinge without a warning, unless their holes meet.
- The program does not judge whether a cabinet is sensible: long shelves, heavy doors and the weight of drawers are not checked.

By prompt: `furn new <file> --template <name>`, and "warnings" in the result. See [Designing by prompt](furn-guide.md).
