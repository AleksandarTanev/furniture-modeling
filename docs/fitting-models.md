# Models of fittings

The 3D view draws fittings as simple shapes: cylinders as large as their holes. You can replace a kind of fitting with the 3D model of its manufacturer, for example the real hinge or leg you use. The model is then drawn at every fitting of that kind.

Models are **only for looking at**. Sizes, drilling, drawings, cut lists and cutting plans never change because of them.

## Use

1. Download the model of the fitting from the manufacturer, as **STL** or **OBJ** (most CAD download sites offer both; choose STL if you can). One file for each kind of fitting.
2. **Library > Fitting models...** opens a window beside the cabinet. It has a row for each kind of fitting.
3. **Load...** in the row and choose the file. The window says how many triangles it has.
4. Set the **unit of the file**: mm, cm, m or inch. Most manufacturers use mm.
5. Press **Apply**. The model is saved in the library and drawn in the cabinet at once. Turn the cabinet to look at it.
6. If it does not lie right, change **Turn about X, Y, Z** (quarter turns) and **Move along X, Y, Z** (mm), and press **Apply** again, until it does.
7. **Remove** goes back to the simple shape, after **Apply**.

Turn on the fittings in the 3D view to see them (see [Holes and fittings in 3D](marks.md)). Hide the doors to see hinges from the front.

## Where a model is drawn

Every fitting has a point and three directions, its **X**, **Y** and **Z**. The model is drawn with its own X, Y and Z along them, from that point. First it is scaled from its unit to mm, then turned about its X, then Y, then Z axis, then moved.

| Fitting | Point | Z | X |
|---|---|---|---|
| Dowel | Center of its end in the board | Into the panel | Any, it is round |
| Confirmat screw | Center of its head, on the outer face of the board | Towards the tip | Any |
| Cam with bolt | Center of the cam, on the face of the panel | Into the panel | Towards the board the bolt goes into |
| Shelf pin | Center, on the face of the side | Into the side | Any |
| Leg | Center, on the floor | Up | To the right; Y to the back |
| Hinge | Center of the cup, on the inner face of the door | Into the door | Towards the side or divider the plate is on |
| Pair of slides | Front end of each slide, in its middle | To the back | Away from the box; Y up |
| Screw of a drawer front | Center of its head, on the inner face of the box front | To the front | Any |

Y is always so that the model is not mirrored, with one exception: **the right slide is the mirror image of the left one**, as real pairs are. Load the model of the **left** slide.

**Example:** a hinge model whose cup opens downwards (along its −Z) is upside down: set **Turn about X** to 180°. If its arm points the wrong way, set **Turn about Z** to 180°.

## Rules

- At most one model for each kind of fitting. Hinges for a full, half and inset door are three kinds.
- Models are kept in the library of this PC (`library.db`), not in projects. Every project shows them, and a project sent to another PC shows the simple shapes there.
- A file may have up to 32 MB and 200,000 triangles. Larger models make the view slow when a cabinet has hundreds of fittings: choose a simple version.
- Colors, textures and parts of the file other than its triangles are not used. A fitting has the color of its kind.
- A file that cannot be read is refused when it is loaded. If a saved model cannot be read later, the simple shape is drawn.
- Two windows of the program: Apply in one window refuses to overwrite models that the other window changed meanwhile. Close and open the window again.

## Limits

- STEP and other CAD formats cannot be read. Most download sites convert to STL; if not, a free converter can.
- The library export (`.furnlib`) does not contain the models. Load the files again on the other PC.
- Moving parts (an open hinge, a pulled-out slide) are drawn as in the file.
- The models are not printed on drawings.
