# Designs

A project can hold several pieces of furniture, for example the base units, wall units and the tall cabinet of a kitchen. Each one is a **design**: a cabinet with its own size, inside, doors, drawers, parts and drilling. A design is made once and can stand in the [room](room.md) several times.

## Use

At the top left of the main window:

- **Design** chooses which design the main window shows and edits. Choosing is not a change of the project and cannot be undone.
- **Name** renames the current design.
- **New** adds a cabinet of 800 × 720 × 560, named "Cabinet 2", "Cabinet 3" and so on. It becomes the current design.
- **Copy** adds a copy of the current design, named like "Base unit (1)". The copy has new part IDs: it is another piece of furniture, with its own labels and drawings.
- **Remove** removes the current design. A design that stands in the room cannot be removed, and a project keeps at least one design.

Everything else in the main window (size, inside, doors, drawers, parts, drilling, drawings, labels, cut list) is about the current design. The title of the window names it when there are several.

## Rules

- **The standards are those of the project,** shared by all its designs. Changing them changes every design; a change that one design cannot be built with is refused.
- **Names are unique** in a project, ignoring upper and lower case, 1 to 60 characters.
- **Undo** (Ctrl+Z) has one history for the whole project. If the last change was in another design, undo shows that design again.
- A copy keeps the changes of single parts (names, materials, bands, holes) and its free panels; its shelves and dividers get new part IDs too.
- At most 200 designs in a project.

## Limits

- The [cut list](cut-list.md), [drawings](part-drawings.md) and [labels](labels.md) are made for the current design. The [cutting plan](cutting.md) can cut all designs of the project together.
- Files from before this version open with one design, named "Cabinet 1".

By prompt: `addDesign`, `useDesign`, `renameDesign`, `removeDesign`, `copyDesign`; "designs" in `show`. See [Designing by prompt](furn-guide.md).
