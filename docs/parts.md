# Parts

## Select

Click a part in the 3D view, in the **Parts** list on the left, or in the front view (doors and the back are not in the front view). It is highlighted everywhere. Click the background of the 3D view to select nothing.

## Change

The **Inside** tab shows the selected part:

| Property | Meaning |
|---|---|
| **Name (empty = default)** | Your own name, up to 60 characters. It also appears in the part list |
| **Finished size**, **Cut size** | Calculated. They cannot be typed |
| **Material** | Only materials of the same thickness |
| **Grain** | Along the length, along the width, or any direction. Only for materials with grain |
| **Left edge**, **Front edge** and so on | The band on each edge. Edges are named by where they are in the cabinet |
| **ID** | The permanent identity of the part |

**Reset to default** removes all changes of the part, its drilling included.

Holes, grooves and rebates are explained in [Drilling](drilling.md).

## Rules

- What you do not change keeps following the cabinet and the standards.
- If the board of the cabinet gets another thickness, a part with a material of its own returns to the default material. The program names these parts, and undo brings the material back.
- If a part disappears, its changes disappear with it. Undo brings both back.
- The mouse wheel never changes a list that is closed.

## Permanent IDs

Every part has an ID that never changes while the part exists: not by resizing, not by adding or removing other parts, not by undo, saving or opening. An ID is never used again. The **No.** in the part list is only a position and can change.

A part that is removed and added again in a later change is a new part with a new ID.

## Limits

- The 3D view does not show the material of a part.
- If a field contains impossible text and you click in the **Parts** list, the text is discarded, but you must click a second time to select.
