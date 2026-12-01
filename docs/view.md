# View

Nothing on this page changes the project, the part list or the undo history.

## Moving around

- Drag with the right mouse button to rotate, and use the wheel to zoom. The view stops when you release the mouse.
- **Zoom to fit** shows everything that is visible.
- **3D** shows the cabinet in perspective. **Front**, **Back**, **Left**, **Right** and **Top** show it flat, at the same scale everywhere, and cannot be rotated.

## Seeing inside

| Button | Effect |
|---|---|
| **Show doors** | Shows or hides all doors |
| **Transparent** | Makes everything transparent except the selected part |
| **Hide** | Hides the selected part |
| **Isolate** | Hides everything except the selected part, and moves the camera to it. Rotating then turns around this part, also after you move the view, and **Zoom to fit** and the flat views show only it |
| **Show all** | Shows everything again, doors included. After **Isolate**, the camera returns to the whole cabinet |

Hidden parts are gray in the **Parts** list. They stay in the part list and are cut like the others.

## Dimensions

**Dimensions** shows the width, height and depth of the body.

## Measuring

1. Click **Measure**.
2. Move the mouse to a corner or the center of an edge. A blue ring shows the point you will get. Click it.
3. Click a second point.

The result shows the width, depth and height between the points, and the straight distance. A third click starts again. **Esc** or **Measure** ends measuring.

- The values are those of the model, not of the picture. Width, depth and height are exact. The straight distance is rounded to 0.1 mm, unless the points differ in one direction only.
- Points hidden behind other parts can only be found with **Transparent**.
- In a flat view, the point closest to you is taken. The two points can be at different depths, so use the width or height, not the straight distance.
- **Any change of the cabinet discards the measurement.**

## Holes, fittings, bands and grain

See [Holes and fittings in 3D](marks.md).

## Limits

- If an isolated part changes its size or place, the camera does not follow. Use **Zoom to fit**.
- **Hide** does not move the camera.
- Measuring finds corners and edge centers of parts, not holes or grooves.
- While measuring, a click does not select a part.
