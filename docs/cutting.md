# Cutting plan

Shows how the parts are cut from whole sheets on a panel saw: which part lies where, how many sheets each material needs, and how much is waste.

## Use

1. Set the sheet in the **Standards** tab (see below).
2. **File > Cutting plan...** opens a window with one page for each sheet. The project does not change; the window shows the cabinet as it was when it opened.
3. At the top right: the number of sheets and the waste of all of them.
4. **Paper:** A4 or A3, landscape. **Print...** or **Save as PDF...**.

A page shows:

- **Left:** the sheet seen from above, its length from left to right. White are the parts, with their number and cut size; gray is waste. The dashed line is the trim.
- **Right:** material, which sheet of that material it is ("2 of 3"), sheet size, kerf, trim, the waste of this sheet, and a table of its parts: number, name, cut size as it lies on the sheet, and position.

The numbers are those of the [part drawings](part-drawings.md) and [labels](labels.md), such as 3 or 3a.

## Standards

| Standard | Meaning | Example |
|---|---|---|
| **Sheet: length, along the grain** | Length of a whole sheet | 2800 |
| **Sheet: width** | Width of a whole sheet | 2070 |
| **Sheet: saw kerf** | Width of the saw cut, from 0 to 20 | 4 |
| **Sheet: trim on every edge** | Cut off all four edges of a sheet before the first part, because factory edges are often damaged | 10 |

The examples are not the workshop's values yet. Enter your own: the kerf of your blade and the trim you really cut.

With the examples, parts are cut from 2780 × 2050 of every sheet: 2800 − 2 × 10 and 2070 − 2 × 10.

## Rules

- **Each material has its own sheets.** A material is its name and thickness: "Board 18" and "Oak 18" are never on one sheet.
- **Cut size.** Parts are placed with the size that is sawn, without their edge bands (see [Cut list](cut-list.md)).
- **Kerf** lies between two parts. 1388 + 4 + 1388 = 2780: two parts of 1388 fit along a sheet, two of 1389 do not.
- **Grain.** A part with grain lies with its grain along the length of the sheet. A part whose grain runs along its width is turned. A part without grain (a material without grain, or grain set to none) may be turned either way; the table says "(turned)" when its length lies across the sheet.
- **Guillotine cuts.** Every cut goes straight from one edge of a piece to the opposite edge, as a panel saw needs: the sheet is cut into strips, the strips into parts.
- **Position** is that of the lower left corner of the part, measured from the lower left corner of the whole sheet, before trimming. So the first part is at 10 × 10 with a trim of 10.
- **Waste** is everything of the sheets that is not a part: trim, kerf, offcuts and the rest of the last sheet. 12 parts of 700 × 500 on one sheet of 2800 × 2070: 1 − 4.2 / 5.796 = 27.5 % waste.
- **Too large.** A part that does not fit on a sheet without its trim, with its grain along the sheet, is not placed. The first page lists it, and the [warnings](templates-and-warnings.md) report it.

## How the layout is chosen

The program tries several orders (largest area first, longest side first, and others) and several ways to cut, and keeps the plan with the fewest sheets. Of equal ones it keeps the one with the largest single offcut, then the one with the fewest cuts. It is a good plan, not proven to be the best one. A project of 400 parts takes less than a second.

## Limits

- One sheet size for all materials. A back panel of another size cannot be set yet.
- The order of the cuts, and totals for the whole project, come with step 4.2. The tool `furn cutting` already lists the cuts in an order a panel saw can make them.
- Parts cannot be moved by hand on the sheet (planned for later, P2).
- Leftover pieces from earlier jobs are not used (planned for later, P2).
- The plan is for one cabinet, the one that is open.

By prompt: `furn cutting <file.furn>` shows the plan as JSON, and `furn cutting <file.furn> <out.pdf> [--paper a3]` writes the pages. See [Designing by prompt](furn-guide.md).
