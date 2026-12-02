# Cutting plan

Shows how the parts are cut from whole sheets on a panel saw: which part lies where, in which order to cut, how many sheets each material needs, and what else to buy. It can cover one cabinet or several cut together.

## Use

1. Set the sheet in the **Standards** tab (see below).
2. **File > Cutting plan...** opens a window with the pages. The open project does not change; the window shows the cabinet as it was when it opened.
3. **All designs of this project** cuts every [design](designs.md) of the project: as many times as it stands in the room, and at least once. **Add projects...** adds other project files, with all their designs, to cut them on the same sheets. Choose several at once if you like. A file added twice is two of each. **Remove** takes an added piece out again; the first one always stays.
4. At the top right: the number of sheets and the waste of all of them.
5. **Paper:** A4 or A3, landscape. **Print...** or **Save as PDF...**.

### The pages

**Totals** (first page):

- the pieces (cabinets) in the plan, with their number of parts;
- for each material: sheets, parts and waste;
- edge bands: edges and meters, with the extra per edge of the standards;
- hardware of all pieces together.

**One page for each sheet:**

- **Left:** the sheet seen from above, its length from left to right. White are the parts, with their number and cut size; gray is waste; the dashed line is the trim. The red numbers in small boxes are the cuts.
- **Right:** material, which sheet of that material it is ("2 of 3"), sheet size, kerf, trim, the waste of this sheet; the table of parts (number, name, cut size as it lies, position); and the table of cuts.

The numbers of parts are those of the [part drawings](part-drawings.md) and [labels](labels.md), such as 3 or 3a. With more than one piece, the number of the piece comes first: **2-3a** is part 3a of piece 2.

### Cutting a sheet

1. Trim every edge by the trim of the standards (10 in the example).
2. Make the cuts in the order of their numbers. **After each cut, cut the lower or left piece into its parts first,** then go on with the rest. So a strip that was ripped off is cut into its parts before the next strip.
3. **Saw at** is the size to set: from the cut to the left edge (a cut **across the sheet**) or to the lower edge (a cut **along the sheet**) of the piece you are cutting. The saw blade is on the far side of that size.

**Example:** two sides of 2200 × 579 on the lower edge of a sheet. Cut 1, along the sheet, saw at 579: the lower strip comes off. Cut 2, across the sheet, saw at 2200: the first side comes off the strip. Then the rest of the strip, then the next strip.

## Standards

| Standard | Meaning | Example |
|---|---|---|
| **Sheet: length, along the grain** | Length of a whole sheet | 2800 |
| **Sheet: width** | Width of a whole sheet | 2070 |
| **Sheet: saw kerf** | Width of the saw cut, from 0 to 20 | 4 |
| **Sheet: trim on every edge** | Cut off all four edges of a sheet before the first part, because factory edges are often damaged | 10 |

The examples are not the workshop's values yet. Enter your own: the kerf of your blade and the trim you really cut.

With the examples, parts are cut from 2780 × 2050 of every sheet: 2800 − 2 × 10 and 2070 − 2 × 10.

With several pieces, the sheet, kerf and trim of the **open project** are used. If an added project has others in its standards, the window says so below the list of pieces. The cut size of each part still follows its own project (its edge bands and pre-milling).

## Rules

- **Each material has its own sheets,** shared by all pieces. A material is its name and thickness: "Board 18" and "Oak 18" are never on one sheet.
- **Cut size.** Parts are placed with the size that is sawn, without their edge bands (see [Cut list](cut-list.md)).
- **Kerf** lies between two parts. 1388 + 4 + 1388 = 2780: two parts of 1388 fit along a sheet, two of 1389 do not.
- **Grain.** A part with grain lies with its grain along the length of the sheet. A part whose grain runs along its width is turned. A part without grain (a material without grain, or grain set to none) may be turned either way; the table says "(turned)" when its length lies across the sheet.
- **Guillotine cuts.** Every cut goes straight from one edge of a piece to the opposite edge, as a panel saw needs.
- **Position** is that of the lower left corner of the part, measured from the lower left corner of the whole sheet, before trimming. So the first part is at 10 × 10 with a trim of 10.
- **Waste** is everything of the sheets that is not a part: trim, kerf, offcuts and the rest of the last sheet. 12 parts of 700 × 500 on one sheet of 2800 × 2070: 1 − 4.2 / 5.796 = 27.5 % waste.
- **Too large.** A part that does not fit on a sheet without its trim, with its grain along the sheet, is not placed. The totals page lists it, and the [warnings](templates-and-warnings.md) report it.

## How the layout is chosen

The program tries several orders (largest area first, longest side first, and others) and several ways to cut, and keeps the plan with the fewest sheets. Of equal ones it keeps the one with the largest single offcut, then the one with the fewest cuts. It is a good plan, not proven to be the best one. A job of 400 parts takes less than a second.

## Limits

- One sheet size for all materials. A back panel of another size cannot be set yet.
- A project file holds one cabinet. Several cabinets are cut together by adding their files; a project with several pieces and a room comes with phase 5.
- Parts cannot be moved by hand on the sheet (planned for later, P2).
- Leftover pieces from earlier jobs are not used (planned for later, P2).
- The totals page has room for about 40 edge bands and kinds of hardware. The [cut list](cut-list.md) of each project has all of them.
- The plan is not saved. If a project changes, open the window again.

By prompt: `furn cutting <file.furn> [<more.furn>...]` shows the plan as JSON, and `furn cutting <file.furn> [<more.furn>...] <out.pdf> [--paper a3]` writes the pages. See [Designing by prompt](furn-guide.md).
