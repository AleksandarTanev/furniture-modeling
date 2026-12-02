# Standards and library

- **Standards** are the rules of one project: board, back panel, band and gaps.
- **The library** belongs to your PC: all materials and bands, and the standards for new projects.

A project keeps its own copy of everything it uses. **Changing the library never changes a project.**

## Standards of a project

In the **Standards** tab. Every change recalculates the whole cabinet and can be undone.

| Field | Meaning |
|---|---|
| **Board** | Sides, top, bottom, shelves, dividers and doors |
| **Back panel** | |
| **Edge band** | The band that parts get by default: the front edge of body parts and shelves, all four edges of doors |
| **Gap between doors** | |
| **Doors: distance to the outside of the body** | On every side |
| **Loose shelf: how much narrower** | In total, half on each side |
| **Loose shelf: how much shallower** | |
| **Back: how much smaller on every side** | |
| **Sheet: length, along the grain** and **Sheet: width** | Parts that do not fit get a [warning](templates-and-warnings.md) |
| **Sheet: saw kerf** and **Sheet: trim on every edge** | Used by the [cutting plan](cutting.md). Kerf from 0 to 20; the sheet must stay larger than twice the trim. Examples 4 and 10 |
| **Edge band: extra per edge in the totals** | Added to every banded edge in the [cut list](cut-list.md), for what is trimmed off. Example 0 |
| **Pre-milling of the banding machine** | What the machine removes from an edge before it glues the band. It is added to the cut size of every banded edge |

Values are from 0 to 1000, with up to two decimals. A value that the cabinet cannot be built with is refused.

[Joints](joints.md), [back, shelf pins and base](back-pins-base.md), [hinges](doors.md) and [drawers](drawers.md) have their own pages.

## Library

**Library > Materials and bands**: add, change or remove items, then **Save**. Names must be different. Thickness is more than 0 and at most 100 mm, with up to two decimals.

If you rename or change a material that your defaults use, the defaults follow.

A project that already uses a material keeps the old one. To use the changed one, choose it in the **Standards** tab.

## Your defaults

- **Save as my defaults** makes the standards of this project the standards for new projects.
- **Use my defaults** gives this project the standards of the library. It can be undone.

## Another PC

**Export...** writes the library to a `.furnlib` file. **Import...** on the other PC replaces items with the same name, keeps the others, and takes over the standards for new projects. Nothing is stored until you click **Save**.

## Safety

- The library is in `%LocalAppData%\Furniture\library.db`. Make a copy of this file as a backup.
- If it cannot be read, the program works with example materials and does not write to the file.
- If another window has changed the library in the meantime, saving is refused, and nothing is overwritten.

## Limits

- The library also keeps the [models of fittings](fitting-models.md). They are not in its export.

- After a newer program has opened the library, older programs refuse it, because they would lose the newer standards (joints since 2.2, back, pins and base since 2.3, kerf and trim since 4.1).
- The first start has **example** materials and gaps. Replace them with your own.
- Any material can be chosen as the board, even a 3 mm one, without a warning.
- One sheet size for all materials.
