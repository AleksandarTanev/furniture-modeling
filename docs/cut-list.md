# Cut list

## On the screen

The part list at the bottom is the cut list. Every row is a group of equal parts:

| Column | Meaning |
|---|---|
| **No.**, **Part**, **Qty** | Number of the row, name, how many |
| **Finished size** | Length × width with the edge bands |
| **Cut size** | What you saw: finished size − bands + pre-milling |
| **Thickness**, **Material** | |
| **Grain** | Along the length, along the width, or any direction |
| **Edge bands** | Each band with the number of long edges and short edges, such as `Band 1: 2 long, 2 short` |

Below the list:

- **Hardware:** what to buy, with the length of the slides.
- **Totals:** for each material, the number of parts and the area of their cut sizes in m². For each band, its length in m.

## Export

**File > Export cut list to Excel...** or **File > Export cut list as CSV...**. Exporting changes nothing in the project.

| | Excel | CSV |
|---|---|---|
| Content | Four sheets: cut list, materials, edge bands, hardware | The same four tables one after another, each with its title, separated by an empty line |
| Numbers | Numbers, so that you can calculate with them | Point as decimal separator, comma between values |
| Header | Bold, stays in view when you scroll | First line of each table |

A name that starts with `=`, `+`, `-` or `@` gets a `'` in front of it in a CSV file, so that a spreadsheet does not read it as a formula.

## How the totals are calculated

- **Area** = cut length × cut width × quantity, for each material. Example (800 × 720 × 560, [cabinet](cabinet.md)): Board 18, 7 parts, 2.633 m²; Back 3, 1 part, 0.570 m².
- **Band length** = finished length of every banded edge, + **Edge band: extra per edge in the totals** for each edge. The edges at the ends of a part are as long as its width, the long edges as long as its length. Example: Band 1, 13 edges, 8.18 m (extra 0).

| Part | Banded edges | Length |
|---|---|---|
| Sides | 2 front edges | 2 × 720 |
| Top and bottom | 2 front edges | 2 × 764 |
| Shelf | 1 front edge | 762 |
| Doors | 8 edges | 2 × (716 + 716 + 396.5 + 396.5) |
| **Together** | 13 | 8180 mm |

## Limits

- The area is that of the parts, not of the sheets you need. Sheets, kerf and waste are in the [cutting plan](cutting.md).
- Rows are not sorted by material or size yet; they are in the order of the [parts](parts.md).
- There are no prices. The program is for the workshop only.
- The drilling of a part is not in the cut list. It is on the [part drawings](part-drawings.md), which use the same part numbers.

By prompt: `furn export <file> --format csv` or `--format xlsx <out.xlsx>`, and "totals" in the result of `show`. See [Designing by prompt](furn-guide.md).
