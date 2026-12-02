using Furniture.Core.Rooms;
using System.Globalization;
using Furniture.Core.Cabinets;
using Furniture.Core.Checks;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;

namespace Furniture.Cli;

/// <summary>Texts of the tool. Always English, because they are read by programs and AIs.</summary>
public static class Messages
{
    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Of(CabinetError error, WorkshopStandards s) => error switch
    {
        CabinetError.WidthTooSmall => "The width is too small for this cabinet.",
        CabinetError.HeightTooSmall => "The height is too small for this cabinet.",
        CabinetError.DepthTooSmall => "The depth is too small for this cabinet.",
        CabinetError.TooLarge => $"Sizes can be at most {Format(s.MaxDimension)} mm.",
        CabinetError.TooPrecise => $"Sizes must be in steps of {Format(s.SizeStep)} mm.",
        CabinetError.InvalidCount => "The number must be 0 or more.",
        CabinetError.TooManyShelves => "Too many shelves for this height.",
        CabinetError.TooManyDoors => "Too many doors for this width.",
        CabinetError.TooManyDividers => "Too many dividers for this width.",
        CabinetError.SectionTooNarrow => "A section becomes too narrow for its shelf.",
        CabinetError.SectionSizeInvalid => "The size of a section must be more than 0.",
        CabinetError.FixedSizesTooLarge => "The fixed sizes of the sections do not fit into the space they share.",
        CabinetError.NoAutomaticSection =>
            "One of the sections next to each other must stay automatic. Set the size of another one to null first.",
        CabinetError.AlreadyDivided =>
            "This section is already divided in the other direction. Divide one of its children, or set the other count to 0.",
        CabinetError.SectionNotFound => "The section does not exist, or it is the whole inside, which has no size of its own.",
        CabinetError.TooDeep => "Too many divisions inside one another.",
        CabinetError.NameTooLong => "The name can have at most 60 characters.",
        CabinetError.MaterialThickness =>
            "One part can only get a material of the same thickness. Use setBoard to change the thickness of the cabinet.",
        CabinetError.PartTooSmall => "A part becomes too small for its edge bands.",
        CabinetError.StandardInvalid => "Standards must be from 0 to 1000 mm, with at most two decimals.",
        CabinetError.OperationInvalid =>
            "A hole or groove has an impossible value. Sizes must be more than 0, distances 0 or more, with at most two decimals. Grooves are only possible in the large faces.",
        CabinetError.OperationDoesNotFit =>
            "A hole or groove does not fit into its part. Holes must be completely inside the face, and a groove must be less deep than the board.",
        CabinetError.OperationNotFound => "There is no such hole or groove in this part.",
        CabinetError.TooManyOperations => "A part can have at most 500 holes and grooves.",
        CabinetError.JointDoesNotFit =>
            "The joints do not fit: a hole would be outside its part, or the holes of two joints would meet. Change the joint type, its measurements or the sizes.",
        CabinetError.BackDoesNotFit =>
            "The back panel does not fit: its groove is too narrow or too deep, or meets the hole of a joint.",
        CabinetError.PinsDoNotFit =>
            "The shelf pins do not fit: a hole would be outside its board, or would meet another hole. Change their measurements, or the shelves.",
        CabinetError.PlinthDoesNotFit => "The plinth does not fit: its gap is too large, or it is set back too far.",
        CabinetError.NoDoors => "This section has no doors of its own. Use setDoors first.",
        CabinetError.DoorsOverlap => "Two sections that overlap both have doors.",
        CabinetError.DoorsDoNotFit =>
            "The doors do not fit: one is too small, or an inset door meets a fixed shelf or a divider behind it.",
        CabinetError.HingesDoNotFit =>
            "The hinges do not fit: a hole would be outside its part, or would meet another hole. Change their measurements, or the doors.",
        CabinetError.NoDrawers => "This section has no drawers. Use setDrawers first.",
        CabinetError.TooManyDrawers => "A section can have at most 50 drawers.",
        CabinetError.DrawersNeedSpace =>
            "Drawers need a section that is not divided. Divide it and use one of its children, or set its drawers to 0 before dividing it.",
        CabinetError.DrawersDoNotFit =>
            "The drawers do not fit: there are too many, the space is too narrow or not deep enough for the shortest slide, or a hole or groove does not fit.",
        CabinetError.DrawerHeights =>
            "Give one height for every drawer, more than 0 and in steps of the cabinet, and leave at least one automatic (null).",
        CabinetError.PanelInvalid =>
            $"A panel needs a length and width above 0, and there can be at most {Core.Panels.FreePanel.MaxCount} panels.",
        CabinetError.PanelPartMissing =>
            "A panel is attached to a part that does not exist, or to a panel after it. Attach the panel to something else, or remove it, before you remove that part.",
        CabinetError.PanelNotFound => "There is no such panel.",
        CabinetError.RoomInvalid => "A size of the room is out of range, or something refers to a wall that does not exist. Walls are 3 to 50, the height 1000 to 20000 mm, corners between 0° and 360°.",
        CabinetError.RoomDoesNotClose => "The walls do not make a room: they cross each other, turn the wrong way (go around the room counterclockwise, with the room on the left), or leave the last wall too short. Check the lengths and corners.",
        CabinetError.OpeningDoesNotFit => "The door, window or obstacle does not fit in its wall, or overlaps another door or window there.",
        CabinetError.NoRoom => "There is no room yet. Create one first.",
        CabinetError.RoomItemNotFound => "There is no such wall, door, window, obstacle or instance.",
        CabinetError.WallInUse => "A piece of furniture stands against this wall. Move or remove it first.",
        CabinetError.DesignNotFound => "There is no such design.",
        CabinetError.DesignNameInvalid => "The name of a design must be 1 to 60 characters, without spaces at the ends, and not the name of another design.",
        CabinetError.DesignInUse => "This design is placed in the room. Remove its instances first.",
        CabinetError.LastDesign => "A project keeps at least one design.",
        CabinetError.TooManyDesigns => "A project has at most 200 designs.",
        _ => throw new ArgumentOutOfRangeException(nameof(error)),
    };

    public static string Of(JointWarning warning)
    {
        var (panel, board) = (ProjectView.RefOf(warning.Connection.Panel), ProjectView.RefOf(warning.Connection.Board));
        return warning.Kind == JointWarningKind.DowelsInsteadOfScrews
            ? $"{panel} is joined to {board} with dowels instead of screws, because a panel is on the other side."
            : $"The screws of {panel} in {board} must be driven in before the panel on the other side is put on.";
    }

    public static string Of(CabinetWarning w, WorkshopStandards s) => w.Kind switch
    {
        WarningKind.PartsOverlap => $"{ProjectView.RefOf(w.Part)} and {ProjectView.RefOf(w.Other!)} are at the same place.",
        WarningKind.LargerThanSheet =>
            $"{ProjectView.RefOf(w.Part)} cannot be cut from a sheet of {Format(s.SheetLength)} x {Format(s.SheetWidth)} mm without {Format(s.SheetTrim)} mm trim on every edge, with its grain along the sheet.",
        _ => $"A hole or groove of {ProjectView.RefOf(w.Part)} that was added by hand meets another one (operation {w.Operation!.Value.Value}).",
    };

    /// <summary>Pieces are named by their number.</summary>
    public static string Of(RoomWarning w, Func<RoomItemId, int> number) => w.Kind switch
    {
        RoomWarningKind.PiecesOverlap => $"Instances {number(w.Instance)} and {number(w.Other!.Value)} take the same space.",
        RoomWarningKind.PieceInWall => $"Instance {number(w.Instance)} reaches into a wall or stands outside the room.",
        _ => $"Instance {number(w.Instance)} takes the space of an obstacle.",
    };

    public static string Of(FittingNotice notice)
    {
        var shelf = ProjectView.RefOf(notice.Part);
        return notice.Kind switch
        {
            FittingNoticeKind.NoPinHole => $"{shelf} has no hole to rest on.",
            FittingNoticeKind.HingeWithoutBoard =>
                $"{shelf} has no hinges, because there is no side or divider behind its edge.",
            FittingNoticeKind.HingeMoved =>
                $"A hinge of {shelf} was moved {Format(Math.Abs(notice.Difference))} mm {(notice.Difference > 0 ? "up" : "down")}, because a shelf rests on a pin there.",
            FittingNoticeKind.HingeMeetsShelf => $"{ProjectView.RefOf(notice.Other!)} may be in the way of a hinge of {shelf}.",
            _ => $"{shelf} will sit {Format(Math.Abs(notice.Difference))} mm {(notice.Difference > 0 ? "higher" : "lower")} than drawn, at the nearest hole.",
        };
    }

    public const string Help = """
        furn - designs cabinets. All sizes are in mm. Sizes of parts are always calculated; never calculate them yourself.

        USAGE
          furn help
          furn new <file.furn> [--template <name>]    Creates a project: 800 wide, 720 high, 560 deep, 1 shelf, 2 doors.
                                                      Standards, materials and bands come from the library of the
                                                      workshop. An existing file is never replaced. Templates:
                                                      baseCabinet, wallCabinet, bookcase, chestOfDrawers, wardrobe.
          furn show <file.furn> [--brief]             Shows the project as JSON. The full output is long; --brief leaves
                                                      out the single parts, standards, materials and bands.
          furn apply <file.furn> <commands.json> [--try] [--brief]
                                                      Applies commands. "-" as file name reads them from standard input.
                                                      All of them are applied, or none. --try shows the result and saves nothing.
          furn export <file.furn> --format csv|json   Writes the cut list: parts, then totals of materials and bands, then
                                                      hardware. CSV has a comma and a point.
          furn export <file.furn> --format xlsx <out.xlsx>
                                                      Writes the cut list as an Excel file, with a sheet for each table.
                                                      An existing file is never replaced.
          furn drawings <file.furn> <out.pdf> [--paper a4|a3] [--only cabinet|parts]
                                                      Writes drawings as PDF, landscape, A4 if not given: the overall
                                                      drawing (outside sizes), the assembly drawing (part numbers, clear
                                                      sizes, parts and hardware), then a drawing of every part (sizes,
                                                      grain, bands, every hole and groove). Parts of one row of the part
                                                      list that are drilled differently get a drawing each (3a, 3b).
                                                      --only writes one kind. An existing file is never replaced.
          furn labels <file.furn> <out.pdf> [--sheet 70x37|70x42.3|105x37|63.5x38.1|99.1x38.1] [--start n]
                      [--outlines]                    Writes a label for every part on A4 sheets of sticky labels
                                                      (default 70x37, 3 x 8): its number as on the drawings, name, sizes,
                                                      material, bands and grain. --start skips used labels of the first
                                                      sheet. --outlines draws the labels, to test on plain paper.
          furn cutting <file.furn> [<more.furn>...]   Shows how the parts are cut from sheets, for a panel saw. Several
                                                      files are cut together on shared sheets (the same file twice is two
                                                      cabinets); sheet, kerf and trim are those of the first, and
                                                      "otherRules" names files whose standards differ. Each material has
                                                      its own sheets (sheetLength x sheetWidth), sheetTrim off every
                                                      edge, kerf between parts. A part with grain keeps it along the
                                                      sheet; one without may be "turned". x and y are from the corner of
                                                      the sheet before trimming, x along its length; length and width
                                                      are the cut size as it lies. "cuts" are in the order of the saw:
                                                      after each cut, the lower or left piece is cut into its parts
                                                      first. "size" is what the saw is set to, from the cut to the left
                                                      edge ("across") or lower edge ("along") of the piece being cut;
                                                      "position" is from the sheet corner. "number" is that of the
                                                      drawings, with the piece first if there are several (2-3a).
                                                      "bands" (length in mm) and "hardware" are totals of all pieces.
                                                      "notPlaced": parts larger than a sheet. waste is in percent.
          furn cutting <file.furn> [<more.furn>...] <out.pdf> [--paper a4|a3]
                                                      Writes the cutting plan as PDF: a page of totals, then a page for
                                                      every sheet with numbered cuts. An existing file is never replaced.

        RESULT
          JSON on standard output, except help and CSV. {"ok": true, ...} and exit code 0, or
          {"ok": false, "error": {"code", "message", "command"}} and exit code 1 (2: wrong usage). "command" is the
          number of the command that failed, from 1. After an error nothing was changed.
          "apply" returns the new project in the same form as "show". Check the result there.

        THE CABINET
          Width, height and depth are those of the body: two sides (full height), and top and bottom between them.
          The doors are in front of the body and the back panel behind it, so they add to the depth.
          "outsideWithDoorsAndBack" shows the total. The back panel cannot be removed. Doors share the
          whole front equally, or belong to a section ("doors" of a section). Say so if a door joint does not meet a divider.
          x goes from left to right, y from the body front (0) to the back, z from the bottom up.

        SECTIONS
          The inside is a section. A section is an empty space, or it is divided into columns (by vertical dividers) or
          into rows (by shelves). Each column or row is a section again, so it can be divided further.
          n shelves make n + 1 rows; n dividers make n + 1 columns.
          To get columns that have their own shelves, set the dividers of "inside" first, then the shelves of each column.
          A new project has 1 shelf, so set the shelves of "inside" to 0 before setting its dividers.
          Sections next to each other share the space equally, except those with a fixed size. At least one of them must
          not be fixed, so for n exact sizes fix n - 1 and choose the size of the cabinet so that the last one is right.
          Equal sizes are in steps of 0.1 mm; the last section that is not fixed takes the rest, which can be a little
          more. Fixed sizes can have one decimal.
          A section is named by its "id", or by its path: "inside", "inside/1", "inside/2/1" ...
          Columns count from the left, rows from the bottom, both from 1. A path may change when sections are added or
          removed; an ID never does. Commands can use the paths of sections that earlier commands in the list created.

        PARTS
          A part is named by its "id", or by its "ref": leftSide, rightSide, bottom, top, back, plinth, door:1, shelf:1, divider:1.
          Shelves and dividers are numbered through the whole cabinet, so use the board of a section instead: "inside/1#2"
          is the second board of section inside/1, counted like its children. It also works for a board that an earlier
          command in the list created.
          Refs and paths are looked up again for every command, and may change when parts are added or removed. An ID
          never does, so use IDs to remove several boards.
          A shelf is loose: a little narrower and shallower than its opening (see the standards). A fixed shelf has the
          full width and depth. A shelf that touches a divider is always fixed.
          "finished" is the size with edge bands, "cut" is the size to saw. A band never changes the finished size.
          The edges of a part: sides and dividers have bottom, top, front, back; top, bottom and shelves have left, right,
          front, back; doors have bottom, top, left, right; the back panel has left, right, bottom, top.
          In the part list, "bandsAtLengthEnds" and "bandsAtLongSides" are in this order: the first two, then the others.

        COMMANDS
          A JSON list, for example:
            [
              {"do": "setWidth", "value": 1000},
              {"do": "setShelves", "section": "inside", "value": 0},
              {"do": "setDividers", "section": "inside", "value": 1},
              {"do": "setShelves", "section": "inside/1", "value": 4}
            ]

          setWidth, setHeight, setDepth   value: size of the body
          setDoors                        value: number of doors, 0 for none. Without section, they share the whole front
                                          equally. section (optional): only in front of this section. Its doors replace
                                          those of the sections around it and inside it, so the 2 doors of a new project
                                          disappear.
          setDoorMount                    value: overlay (in front of the body) or inset (inside the opening, which
                                          needs loose shelves behind it); section (optional) as in setDoors
          setDoorHinges                   value: left or right, for a single door; section (optional)
          setDrawers                      section, value: number of drawers of an undivided section, 0 for none. They replace
                                          the doors in front of them, also the 2 of a new project. Doors that are set
                                          later turn them into inner drawers.
          setDrawerFront                  section, value: overlay, inset (inside the opening) or inner (no front, behind
                                          doors)
          setDrawerHeights                section, value: heights of the fronts from the bottom, null for automatic, such as
                                          [null, null, 140]. At least one must be null. [] makes all automatic.
          setSlides                       value: none or side. Drills boards and boxes.
          setDrawerCorners                value: none or dowels. Dowels in the corners of the boxes.
          setDrawerBoard, setDrawerBottom value: name of a material, for the boxes and for their bottoms
          setHinges                       value: none or cup. Drills doors and boards.
          setShelves                      section, value: number of shelves in this section. Keeps the content of the
                                          rows that remain, counted from the bottom.
          setDividers                     section, value: number of dividers. Keeps the content of the columns that
                                          remain, counted from the left.
          setSectionSize                  section, value: the fixed height of a row or width of a column, measured
                                          inside, or null for automatic
          setShelfFixed                   part, value: true or false
          removeBoard                     part: one shelf or divider. Joins the two sections next to it. If both are
                                          divided, the content of the lower or left one stays. If both had a fixed size,
                                          the joined one gets their sum and the board thickness; otherwise it becomes
                                          automatic, and the other automatic sections of the group get their current
                                          size as fixed size. So the other boards stay in place. To space the sections
                                          evenly again, set their sizes to null.
          setPartName                     part, value: a name, or null for the default
          setPartMaterial                 part, value: name of a material of the same thickness, or null for the default
          setPartGrain                    part, value: alongLength, alongWidth, any, or null for the default
          setPartBand                     part, side: left, right, bottom, top, front or back (a part has four of them),
                                          value: name of a band, "none", or null for the default
          resetPart                       part: removes every change of this part, holes and grooves included
          addHole                         part, face, at, diameter, depth: a number, or "through"
          addGroove                       part, face, from, distance, width, depth, and optionally stops
          removeOperation                 part, operation: the ID of a hole or groove, as "show" lists it
          setJoint                        for: topBottom (to the sides), shelf (fixed shelves) or divider (to top, bottom
                                          and shelves), value: none, dowel, confirmat, cam or camAndDowel
          setBack                         value: overlay (behind the body), rebate or groove
          setPins                         value: none, around (holes for every loose shelf at its exact height) or row (full
                                          rows on a fixed grid)
          setBase                         value: none, legs, legsAndPlinth or sidesToFloor (longer sides and a plinth)
          setBoard, setBackPanel          value: name of a material. Recalculates the whole cabinet.
          setBand                         value: name of the normal band
          addPanel                        length, width, and optionally lies (lying like a shelf, upright like a side,
                                          facing like a back), material (any thickness), x, y, z. A free panel: a part of
                                          any size that you place yourself. x, y and z say where it is along the width,
                                          depth and height: {"to": part, "at": low|center|high, "own": low|center|high,
                                          "offset": mm} puts its point "own" offset away from the point "at" of the part.
                                          Without "to" it is measured from the body (0 to width, depth or height). The
                                          panel moves with that part. By default it lies on the bottom, at the front,
                                          centered. It is listed under "panels" as panel:1, panel:2 ... with its "from"
                                          and "to" corners. Panels may overlap other parts: check "warnings".
          setPanel                        part (panel:n), and any of length, width, lies, material, x, y, z
          removePanel                     part (panel:n). A part that a panel is attached to cannot be removed until the
                                          panel is attached to something else or removed.
          copyPanel                       part (panel:n), along (x, y or z), distance, count (optional, 1): copies of the
                                          panel and its group, each distance further along. Copies are attached like the
                                          original, so they stay exact when the cabinet changes.
          mirrorPanel                     part (panel:n): a mirror image of the panel and its group, left to right across
                                          the middle of the body, attached to the mirrored parts (rightSide for leftSide).
          joinPanel                       part, with (both panel:n): the panel moves with the other one from now on, and
                                          is copied and mirrored with it. Its group is the panel and all panels that
                                          move with it. "movesWith" in "panels" shows it.
          leavePanel                      part (panel:n): it no longer moves with anything; it stays where it is.
          createRoom                      width, depth, and optionally height (2600) and thickness (100): replaces the room
                                          with a rectangular one of this inner size. A room does not change the cabinet.
                                          The walls go around the room counterclockwise seen from above, the room on the
                                          left of each wall; wall 1 starts at x 0, y 0 and runs along x. "show" lists the
                                          room under "room", with the start and end of every wall.
          removeRoom                      removes the room
          setRoom                         any of height, wallColor, floorColor, ceilingColor ("#RRGGBB")
          setWall                         wall (number from 1), and any of length (of the inner face), angle (the corner at
                                          the start of the wall, inside the room, 90 for a square corner, 270 for a corner
                                          that points into the room) and thickness. The last wall closes the room: its
                                          length and its two corners are calculated. Its given length is only compared:
                                          "lastWallDifference" is calculated minus measured. Enter the measured walls in
                                          order and check this difference.
          splitWall                       wall: makes two walls of half the length in a line, to set them apart. Doors,
                                          windows and obstacles in the second half move to the new wall.
          removeWall                      wall: removes it with its doors, windows and obstacles. At least 3 walls.
          addOpening                      wall, kind (door or window), offset (from the start of the wall to the
                                          opening), width, height, and sill (from the floor, 0 if missing)
          setOpening                      opening (number from 1), and any of wall, kind, offset, width, height, sill
          removeOpening                   opening
          addObstacle                     wall, kind (socket, switch, pipe, radiator or other), offset, elevation (from
                                          the floor to its bottom), width, height, depth (out of the wall into the room)
          setObstacle                     obstacle (number from 1), and any of the fields of addObstacle
          removeObstacle                  obstacle
          addDesign                       name, and optionally template (as in "new") or width, height and depth (800, 720,
                                          560): a new design of a cabinet in this project, which becomes the current one.
                                          A project has one or more designs; they share the standards. Commands of the
                                          cabinet change the current design. In every "apply", design 1 is current first.
          useDesign                       design (number from 1, or name): the following commands change this design
          renameDesign                    value: the new name of the current design. Names are unique.
          removeDesign                    design: removes it, unless it is placed in the room or is the only one
          copyDesign                      name: a copy of the current design with new part IDs, which becomes current
          addInstance                     places a design in the room: optionally design (the current one if missing),
                                          then either wall, along (from the start of the wall to the side of the piece
                                          nearer to it) and gap (from the wall to its back, 0 if missing): the piece
                                          stands with its back to the wall and follows it when the wall changes; or x, y
                                          (where the front left corner of the body is) and angle (0: the front looks to
                                          -y; 180: to +y, as against wall 1). elevation: from the floor to its lowest
                                          point, base included, 0 if missing. "show" lists room.instances with the
                                          footprint (corners on the plan), bottom and top of each. room.warnings
                                          reports pieces that overlap each other (where their heights overlap too), that
                                          reach into a wall, or that meet an obstacle. Touching is not overlapping.
          setInstance                     instance (number from 1), and any of design, wall, along, gap, x, y, angle,
                                          elevation. Giving wall or x/y changes the kind of placement.
          removeInstance                  instance
          makeUnique                      instance, name: the instance gets its own copy of its design, which becomes
                                          the current design. Other instances keep the original.
          setStandard                     name, value: doorGap, doorMargin (distance of the doors to the outside of the
                                          body), shelfWidthClearance and shelfDepthReduction (how much a loose shelf is
                                          narrower and shallower), backMargin (how much the back is smaller on every
                                          side), preMilling (what the banding machine removes from an edge),
                                          sheetLength and sheetWidth (the grain runs along the length), kerf
                                          (width of the saw cut), sheetTrim (cut off every edge of a sheet first),
                                          bandAllowance (added to the band of every edge in "totals"), and the
                                          measurements of joints, which "show" lists under standards.joints: jointFront,
                                          jointBack, jointMaxSpacing, jointOppositeShift, dowelDiameter, dowelFaceDepth,
                                          dowelEdgeDepth, confirmatFaceDiameter, confirmatEdgeDiameter,
                                          confirmatEdgeDepth, camDiameter, camDepth, camDistance, camEdgeDiameter,
                                          camBoltDiameter, camBoltDepth, camDowelOffset. Those of back, pins and base are
                                          under standards.fittings: backDepth, backClearance, backGrooveDistance,
                                          backGrooveWidth, pinDiameter, pinDepth, pinFront, pinBack, pinSpacing, pinOffset,
                                          pinEndDistance, pinExtra, pinRowStart, baseHeight, plinthSetback, plinthGap,
                                          legInset, legMaxSpacing, legDiameter. Those of inset doors and hinges are under
                                          standards.hinges: doorInsetGap, hingeCupDiameter, hingeCupDepth,
                                          hingeCupDistance, hingeScrewDiameter, hingeScrewDepth, hingeScrewSpacing,
                                          hingeScrewOffset, hingePlateDiameter, hingePlateDepth, hingePlateFront,
                                          hingePlateSpacing, hingeEnd, hingeMaxSpacing, hingeClearance. Those of drawers are
                                          under standards.drawers: drawerBelow, drawerAbove, drawerInnerSetback,
                                          drawerGrooveDistance, drawerGrooveDepth, drawerGrooveExtra,
                                          drawerBottomClearance, cornerDowelEnd, cornerDowelMaxSpacing, slideWidth, slideHeight, slideFront, slideBackGap,
                                          slideMinLength, slideLengthStep, slideMaxLength, slideFirstHole,
                                          slideBoxFirstHole, slideHoleSpacing, slideHoleDiameter, slideHoleDepth,
                                          frontScrewDistance, frontScrewDiameter, frontPilotDiameter, frontPilotDepth

          JOINTS
          Joints drill matching holes into both parts. They follow every change. Loose shelves, doors and the back have
          none. The measurements of a new workshop are only EXAMPLES. Never choose or change joints unless the user asks
          for it, and remind the user to check the measurements against the fittings before drilling.
          "jointHoles" of a part lists them; they cannot be changed one by one. "jointWarnings" must be passed on.

          BACK, SHELF PINS AND BASE
          Their measurements are EXAMPLES as well, with the same rules as joints. The height of the cabinet is that of the
          body; a base is below it. A back in a rebate or groove makes shelves and dividers less deep. Full rows have a
          fixed grid, so "fittingNotices" says which shelves will sit higher or lower than drawn: pass it on. "hardware"
          counts what must be bought. "calculated" of a part lists its grooves and pin holes.

          DOORS AND HINGES
          The measurements of hinges are EXAMPLES, with the same rules as joints: never choose hinges unless the user asks.
          An overlay door covers the outer boards up to doorMargin, and an inner board up to its middle, less half of the
          doorGap. The kinds in "hardware": hingeFull covers a side, hingeHalf half of a divider, hingeInset is for inset
          doors. "fittingNotices" names doors without a board to hang on, and shelves in the way of a hinge: pass it on.

          DRAWERS
          The measurements of drawers and slides are EXAMPLES: never choose slides unless the user asks, and say that the
          boxes are sized for these examples. A box is as long as the longest slide that fits. The corners of the box are
          not drilled. "hardware" lists pairs of slides with their length. Their parts are drawer:1:front, drawer:1:left,
          drawer:1:right, drawer:1:boxFront, drawer:1:boxBack and drawer:1:bottom, numbered from the bottom of each section.

          WARNINGS
          "warnings" lists what can be built but is probably a mistake: partsOverlap, largerThanSheet, operationsMeet (a
          hole or groove added by hand meets another). Pass them on; they never stop a command.

          HOLES AND GROOVES
          Measured on the finished part. A face is named by where it is in the cabinet. The faces of a part are its two
          large faces (sides and dividers: left, right; top, bottom and shelves: bottom, top; doors and back: front, back)
          and its four edges. Holes can be in all six, grooves only in the large ones.
          "at" is the center of a hole: two distances from two sides of the face that meet. "from" is the side of the face
          that a groove is parallel to, and "distance" goes to its near edge; 0 makes a rebate. "stops" lets a groove end
          before the sides of the face that it runs to. Positions stay correct when the part is resized.
          A change that leaves a hole or groove outside its part is refused.

          More examples:
            {"do": "addHole", "part": "leftSide", "face": "right", "diameter": 5, "depth": 12,
             "at": [{"from": "front", "distance": 37}, {"from": "bottom", "distance": 100}]}
            {"do": "addGroove", "part": "leftSide", "face": "right", "from": "back", "distance": 10, "width": 4, "depth": 8,
             "stops": [{"from": "bottom", "distance": 20}]}
            {"do": "setPartMaterial", "part": "leftSide", "value": "White 18", "thickness": 18}
            {"do": "setPartBand", "part": "leftSide", "side": "back", "value": "Band 2"}
            {"do": "setShelfFixed", "part": "inside/2#1", "value": true}
            {"do": "setStandard", "name": "doorGap", "value": 4}

          Where a material is named, "thickness" can be added if several have the same name.
          Materials and bands to choose from are listed by "show".

        A project that is open in the furniture program cannot be changed. Ask the user to close it there first.
        The tool checks that a cabinet can be built, not that it is sensible: it does not judge long unsupported shelves.
        There is no undo. Use --try first when you are not sure, and tell the user what you changed.
        """;
}
