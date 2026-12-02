# Holes, fittings, bands and grain in 3D

The row above the 3D view is both the legend and the switches. Nothing here changes the project, the part list or the undo history.

| Switch | Color | What it shows |
|---|---|---|
| **Own holes** | Black | Holes you drilled yourself |
| **Dowels** | Green | Dowel holes and dowels |
| **Screws** | Red | Holes for confirmat screws and for the screws of drawer fronts, and the screws |
| **Cams** | Purple | Holes for cams and bolts, and the fittings |
| **Shelf pins** | Teal | Pin holes and pins |
| **Hinges** | Olive | Holes for cups and plates, and what is in them |
| **Slides** | Dark blue | Holes for slides, and the slides |
| **Fittings** | Gray (legs) | Dowels, screws, cams, pins, hinges and legs. They have a lighter shade of the color of their holes |
| **Edge bands** | Orange | The banded edges |
| **Grain** | Brown | An arrow with two heads on both large faces, along the grain. Off at the start |

## See the fittings

1. In the **Standards** tab, choose joints, shelf pins or a base.
2. Click **Transparent**, or hide a side: the fittings in it then stick out of the other boards.
3. **Isolate** shows the empty holes of one part, without fittings.

## Find a hole

- **From the list:** select a part, open the **Drilling** tab and click a hole or groove. It turns pink in 3D, with a ring that is also visible if the hole is behind a board.
- **From 3D:** click a hole or groove. Its part is selected, and it is marked in the **Drilling** tab. Small holes are easier to hit if you zoom in, or isolate the part.
- A click beside a hole, up to 1 mm, still counts. A click anywhere else on the part selects only the part.
- Holes whose kind is switched off cannot be clicked.

Calculated holes (joints, pins, grooves of the back) can be selected and read, but not changed. They come from the standards.

## Rules

- **The fittings are simple shapes,** unless the library has a model of the manufacturer for their kind (see [Models of fittings](fitting-models.md)). Their diameters and lengths are those of their holes, so they change with your measurements.
- A cabinet has as many shapes as the **Hardware** line counts, except for the limits below.
- With full rows of shelf pins, the pins are in the hole the shelf really rests on. The shelf is drawn where you placed it, so there can be a gap. The blue message in the **Standards** tab says how large it is.
- **Zoom to fit** includes the legs.

## Limits

- A dowel is drawn as long as both its holes together. A real dowel is a little shorter.
- The head of a screw, and the part of a cam outside its hole, are not drawn.
- Pins stick out of the board as far as they are in it. The standards have no measurement for this.
- A hinge is drawn as its cup and what is in its holes. Arm and plate are not drawn.
- A shelf without a hole it could rest on has no pins, although they are counted. A message says so.
- Fittings cannot be clicked, measured or moved.
- The switches are not saved. The program starts with all of them on, except **Grain**.
