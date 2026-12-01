# Inside: shelves and dividers

## Use

In the **Inside** tab, click a space or a part in the front view.

| To | Do this |
|---|---|
| Divide a space into rows | Type the number of **Shelves** |
| Divide a space into columns | Type the number of **Dividers** |
| Give a row or column an exact size | Select it and type its height or width. Empty means automatic |
| Select a space that is already divided | Click a part of it, then **Select around** |
| Give a space its own doors | Select it and type **Doors of this section**. See [Doors](doors.md) |
| Give a space drawers | Select it and type **Drawers of this space**. See [Drawers](drawers.md) |
| Make a shelf fixed | Click the shelf and tick **Fixed shelf** |
| Remove one shelf or divider | Click it, then **Remove** |

**Example, a bookcase:** set **Doors** to 0 and **Shelves** to 0, then **Dividers** to 1. Click the left space and set **Shelves** to 4. Click the right space and set **Shelves** to 2. Click the lowest space on the right and type the height 400.

## Rules

- n shelves make n + 1 rows, and n dividers make n + 1 columns. Any space can be divided again, up to 12 levels.
- Spaces next to each other share the room equally, except those with an exact size. **One of them must stay automatic,** so that the cabinet can still be resized.
- Equal spaces are in steps of 0.1 mm. The last automatic one takes the rest.
- **A loose shelf** is narrower and shallower than its opening (see [standards](standards-and-library.md)) and flush with the rear of the body.
- **A fixed shelf** has the full width and depth. A shelf that a divider touches is always fixed, because a divider cannot stand on a loose shelf.
- With a back in a rebate or groove, shelves and dividers end [before the back](back-pins-base.md).
- **Dividers** have the full depth of the body, a band on the front edge and vertical grain.

## Removing a board

The two spaces next to it become one, and **the other boards stay where they are.** The other spaces of the group get their present size as an exact size, and the joined space is automatic. To space them evenly again, empty their sizes.

If both joined spaces have an exact size, the new one gets their sum and the board thickness, and nothing else changes.

If both joined spaces were divided, the content of the lower or left one stays. If only one was divided, its content stays.

## Changing a number

More shelves are added at the top, and more dividers at the right. Fewer are removed from there. The spaces that remain keep their content, also while you retype the number. Changing the number spaces the automatic ones equally again.

## Limits

- At most 500 shelves and dividers in a cabinet.
- The program does not judge whether a long shelf will bend.
