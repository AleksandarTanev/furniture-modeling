# Implementation Plan

This file records the order of work and its progress. What to build, and why, is in the design document, `FurnitureProgram_Design.md`. Section numbers below refer to that document.

**Current step: check that every P1 feature of the design document is covered, before version 1.0. 4.3 only if a CNC or cutting service is used. Stop point C is still open: build a real cabinet using only the output; drill the samples of joint, hinge and slide first**

## Approach

Build in small vertical slices. Each step adds one capability through calculation, tests and, where it applies, the screen. It ends with something that can be run and checked.

## Rules

- All sizes are in millimeters.
- `Furniture.Core` never references UI or 3D code.
- The model is the source of truth. 3D views, drawings and lists are generated from it.
- Construction rules come from workshop standards (section 3.6), never from fixed values in code.
- From step 1.1, every change to the model is a command that can be undone.
- From step 1.2, a part that still exists after a recalculation keeps its ID.
- From step 1.3, new model data must be covered by save and open.

## How to do each step

1. Start a new session and name the step, for example "Implement step 0.2".
2. Agree on a plan: files, rules, and what is left out.
3. Collect the expected numbers. They come from the user, the design document or a datasheet, not from the code being tested.
4. For calculations, write the tests first, then the code.
5. Build, run all tests, and try the result in the app.
6. Document the feature in `docs`, and correct the pages whose behavior changed.
7. Tick the step, update "Current step", and add any decision to the log below.
8. Commit. Update the design document if a decision changed it.

A step should fit in one session. If it does not, split it. Do not start the next step while a test is failing.

## Definition of done

- [ ] The "done when" condition of the step is met
- [ ] The solution builds and all tests pass
- [ ] The user has tried it in the app, where there is something to see
- [ ] The feature is documented in `docs` (index: `docs/README.md`): how to use it, its rules and its limits
- [ ] This file is updated and the work is committed

(This is a checklist to apply to every step. Leave it unticked.)

## Phase 0: Prototype

- [x] **0.1 Project setup:** solution, libraries, CLAUDE.md, test project.
  Done when it builds, tests run and an empty window opens.
- [x] **0.2 Parts:** part, material, edge banding, finished and cut size.
  Done when unit tests pass, including the pre-milling allowance (section 5.2).
- [x] **0.3 Parametric cabinet:** built from W, H, D and workshop standards, with doors as plain panels.
  Done when all sizes match section 5.3.
- [x] **0.4 3D view:** show the cabinet.
  Done when it displays correctly and rotates smoothly.
- [x] **0.5 Inputs and part list:** W, H and D fields with a live part list.
  Done when changing the width updates the list and the 3D view.

> **Stop point A.** Does the technology feel right? Changing it is still cheap.

## Phase 1: Core modeler

- [x] **1.1 Undo and redo:** all model changes go through commands.
  Done when every existing edit can be undone and redone.
- [x] **1.2 Permanent part IDs.**
  Done when IDs survive a resize.
- [x] **1.3 Save and open:** project file with a format version, autosave and crash recovery.
  Done when a reopened project is identical and work survives a forced close.
- [x] **1.4 Sections and shelves:** split a space into columns and rows.
  Done when a bookcase can be designed.
- [x] **1.5 Selection and properties:** click selection, object tree, property panel.
  Done when a part can be selected and edited.
- [x] **1.6c View tools:** front, top and side views, dimensions, measuring, hiding, isolating, transparent display.
  Done when a distance in the cabinet can be measured exactly, and every inner part can be seen and clicked.
- [x] **1.7 Libraries and standards:** materials, banding and a standards editor.
  Done when changing a gap recalculates the cabinet, and a library change does not alter a saved project.

### Design by prompt

The user describes a change in words, and an AI applies it to the design. The AI only chooses commands. It never calculates sizes and never edits a project file directly. The program itself keeps working fully offline.

- [x] **1.8 Stored section IDs:** sections keep their ID in the project file, so that they can be referred to from outside. Needs a new format version. Do it earlier if another step changes the format first.
  Done when a section has the same ID after save and open, and files of every older version still open.
- [x] **1.9 Command-line tool:** show a project (structure, IDs, part list, materials), apply commands, export the part list. Uses `Core` and `Storage`, with machine-readable input and output.
  Done when:
  - an AI builds the bookcase of step 1.4 from a prompt, using only the tool and its help text, and all sizes match;
  - several commands are applied together or not at all, and can be tried without saving;
  - an error says what is wrong and changes nothing;
  - a project that is open in the app is not overwritten without warning, in either direction.
- [ ] **1.10 MCP server for the running app:** the same commands, on the project that is open.
  Done when a prompt in Claude changes the cabinet on the screen, one prompt is one Ctrl+Z, typing in the app at the same time loses nothing, and the server accepts connections only from this computer and only after the user turns it on.

A command that is added in a later step (drilling, joints, doors, drawers, room) must also be added to the tool and the server.

## Phase 2: Components and drilling

- [x] **2.1 Operations:** holes, grooves and rebates on parts.
  Done when they appear in 3D and their positions are tested.
- [x] **2.2 Joints:** screws, dowels and cams between panels.
  Done when the holes line up on both parts.

> **Stop point B.** Drill a real sample joint and check it before continuing. **Open:** on 2026-12-01 the user accepted 2.2 and continued, without reporting a drilled sample. It must be done before stop point C.

- [x] **2.3 Back panels, shelf pins, plinth and legs.**
  Done when overlay, rebate and groove backs give correct sizes, and shelf pin rows follow the 32 mm system.
- [x] **2.3a Visual representation:** colors of holes by purpose, simple shapes of fittings, edge bands, grain, selecting a hole in the list or in 3D.
  Done when every joint, pin and leg can be seen and found in 3D.
- [x] **2.4 Doors and hinges:** overlay and inset.
  Done when the drilling matches the hinge datasheet.
- [x] **2.5 Drawers and slides.**
  Done when sizes and drilling match the slide datasheet.
- [x] **2.6 Templates and warnings:** overlapping parts, oversized parts, conflicting holes.
  Done when a wardrobe with drawers can be designed and deliberate errors are reported.

## Phase 3: Schemes

- [x] **3.1 Cut list:** on screen, Excel and CSV, with hardware and banding totals.
  Done when it matches a hand calculation.
- [x] **3.2 Part drawings:** PDF and printing, with drilling, grooves, grain and banded edges.
  Done when a part can be drilled using only the page.
- [x] **3.3 Overall and assembly drawings.**
  Done when a person who did not design the piece can assemble it.
- [x] **3.4 Labels.**
  Done when every label matches its drawing and cut list entry.

> **Stop point C.** Build a real cabinet using only the program's output. Fix every error found before phase 4.

### Editing tools, moved here from phase 1

- [x] **1.6a Free panels:** add a panel of any size, move it by typing or dragging, snap to faces, edges and centers. A panel stays attached to the part it was snapped to when the cabinet is resized.
  Done when a free panel can be placed exactly without typing every coordinate.
- [x] **1.6b Copy, mirror, array and group** for free panels.
  Done when copies have their own permanent IDs and stay exact.

## Phase 4: Cutting

- [x] **4.1 Sheet layout:** kerf, edge trim, grain and guillotine cuts.
  Done when every part is placed, nothing overlaps and grain is correct.
- [x] **4.2 Printed plan and material totals** for one piece or the whole project.
  Done when a real project is cut from the plan.
- [ ] **4.3 DXF export.** Only if a CNC or cutting service is used.
  Done when the machine or service accepts the file.

The program can be used for production from here.

### Moved here from phase 2

- [x] **2.5a Models of manufacturers:** exact 3D models instead of the simple shapes. Source and file format of the models are still to be decided.
  Done when a fitting of the library is drawn with its model, at the right place.

## Phase 5: Room

- [x] **5.1 Room:** walls, openings, obstacles, basic materials.
  Done when a real measured room can be drawn.
- [x] **5.2a Designs and instances:** several designs in a project; instances against a wall or free, with exact distances; edit in place; "Make unique".
  Done when that room is furnished with own designs and editing a design updates its instances.
- [x] **5.2b Dragging, snapping and collision warning** of instances in the plan.
  Done when a piece can be dragged to a wall or another piece exactly, and overlaps with pieces, walls and obstacles are reported.

**Version 1.0.** Before release, check that every P1 feature in the design document is covered.

## Later

- **Prompt box inside the app.** Not decided. Needs an API key, internet access and usage costs.

P2 and P3 features are planned after version 1.0, according to what the workshop needs most.

## Information needed from the workshop

| Before step | Needed | Status |
|---|---|---|
| 0.3 | Real gaps and banding rules (optional, section 5.3 is enough) | Open |
| 2.2 | Joint types, hole diameters, depths and spacing | Open |
| 2.3 | Back panel rules, shelf pin and leg types | Open |
| 2.4 | Hinge datasheets | Open |
| 2.5 | Drawer slide datasheets | Open |
| 3.4 | Label size and printer type | A4 sheets of sticky labels in a normal printer (2026-12-02); the exact sheet is chosen when printing |
| 4.1 | Sheet sizes, saw kerf, edge trim | Open: examples 2800 × 2070, kerf 4, trim 10 are used until then |
| 4.3 | CNC or cutting service, and its file format | Open |
| 1.10 | Which AI program will be used (Claude or another), and whether a prompt box inside the app is wanted | Open |

## Decision log

| Date | Decision |
|---|---|
| 2026-12-01 | Internal workshop tool, without clients, orders or pricing |
| 2026-12-01 | C# on .NET 10 with WPF, Windows only |
| 2026-12-01 | Working assumption, not confirmed: panel furniture first |
| 2026-12-01 | Phase 0 was implemented in one session at the user's request, instead of one step per session |
| 2026-12-01 | HelixToolkit.Wpf.SharpDX 3.1.2 (MIT). Its own ZoomExtents misplaces the view, so `CabinetView.ZoomToFit` replaces it |
| 2026-12-01 | Assumption, accepted with phase 0: a shelf is flush with the rear of the body, and openings are equal |
| 2026-12-01 | Assumption, accepted with phase 0: sizes are in steps of 0.1 mm and calculated sizes round down. Doors that do not divide evenly leave the remainder at the right margin |
| 2026-12-01 | Assumption, accepted with phase 0: width, height and depth are at most 5000 mm |
| 2026-12-01 | Stop point A passed: the user accepted phase 0 and the technology |
| 2026-12-01 | One visit to a field is one undo step. Leaving a field with invalid text restores the value from before the visit |
| 2026-12-01 | History stores immutable states, not reverse operations. View settings (show doors, camera) are not in the history |
| 2026-12-01 | Undo with invalid text in a field first discards that text, as a step of its own |
| 2026-12-01 | Commit locally after each step. Push only when the user asks |
| 2026-12-01 | Step 1.1 accepted by the user |
| 2026-12-01 | A part is the same part while its slot exists (role and index; shelves from the bottom, doors from the left). Undo and redo restore IDs. A part removed and added again in a later edit is a new part with a new ID |
| 2026-12-01 | Part numbers are only positions in the list and may change. Labels and drawings must use the permanent ID to identify a part |
| 2026-12-01 | Step 1.2 has nothing to see in the app, so it was ticked on tests alone |
| 2026-12-01 | Project files (.furn) are a ZIP with project.json and its checksum, format version 1. A changed or damaged file is refused rather than opened with wrong sizes |
| 2026-12-01 | A project file stores the standards it was made with. Undo history is not stored |
| 2026-12-01 | Autosave every 60 seconds to a recovery file in %LocalAppData%/Furniture/Recovery, never to the project file itself |
| 2026-12-01 | Saving while typing finishes the typing first. Invalid text is discarded, so a half-typed value is never saved |
| 2026-12-01 | Step 1.3 accepted by the user |
| 2026-12-01 | Any space can be divided into rows (shelves) or columns (dividers), up to 12 levels. Spaces share the size equally unless one is fixed, and at least one next to each other stays automatic. The last automatic one takes the rounding rest |
| 2026-12-01 | Shelves are loose by default and can be fixed (full width and depth). A shelf that a divider touches is always fixed, because a divider cannot stand on a loose shelf |
| 2026-12-01 | Confirmed with step 1.4: dividers have the full depth of the body, a band on the front edge, and vertical grain |
| 2026-12-01 | Shelves and dividers carry their own permanent ID in the section tree. This replaces the rule that shelves are identified by position. A copy of a cabinet must get new IDs |
| 2026-12-01 | Inside one visit to a field, each command starts from the state before the visit, so a half-typed number cannot destroy content |
| 2026-12-01 | Project file format 2 stores the section tree. Version 1 files are upgraded when opened |
| 2026-12-01 | Step 1.4 accepted by the user |
| 2026-12-01 | One part can only get a material of the same thickness. The thickness of the whole cabinet changes with the standards (1.7) |
| 2026-12-01 | Changes of single parts (name, material, grain, bands) are stored by part ID as differences from the default, so unchanged properties still follow the cabinet and the standards. They disappear with the part and return with undo |
| 2026-12-01 | The materials and bands to choose from are examples until the libraries of step 1.7 |
| 2026-12-01 | Project file format 3 stores changes of single parts and the materials and bands to choose from |
| 2026-12-01 | In WPF, lists and trees change their selection by themselves. Use ChoiceBox instead of ComboBox, and test selection with the real control, not only the view model |
| 2026-12-01 | Designs must be editable by AI prompt. Order: stored section IDs (1.8), command-line tool (1.9), MCP server (1.10), after the libraries of 1.7. Changes always go through the commands of `Core` |
| 2026-12-01 | Privacy: with a cloud AI, the design data that it reads goes to the AI provider. Nothing is sent unless the user connects one |
| 2026-12-01 | Step 1.5 accepted by the user |
| 2026-12-01 | Step 1.6 is split. Order: 1.6c (view tools), 1.7, 1.8 to 1.10, phase 2, phase 3, then 1.6a and 1.6b (free panels) |
| 2026-12-01 | A free panel stays attached to the part it was snapped to when the cabinet is resized |
| 2026-12-01 | Views, hidden parts, dimensions and measurements are view settings: not saved and not in the history. Any change of the cabinet discards the measurement, because it would be wrong |
| 2026-12-01 | Measuring uses the exact model points (corners and edge centers), never screen positions. Helix uses a vertical field of view |
| 2026-12-01 | If the app is running while the code is built, build with `--artifacts-path` into another folder. Never close an app that the user may be using |
| 2026-12-01 | Step 1.6c accepted by the user |
| 2026-12-01 | Libraries: one PC, copied to others by export and import. The example materials and gaps stay until the user enters the real ones |
| 2026-12-01 | The standards of a project are part of its history and can be undone like the cabinet |
| 2026-12-01 | The library (SQLite, %LocalAppData%/Furniture/library.db) holds materials, bands and the standards for new projects. A project keeps its own copy of everything it uses, so a library change never changes a project |
| 2026-12-01 | If the library cannot be read, the program works with the examples and never writes to the library file |
| 2026-12-01 | Two windows can use one library. A save fails if another window has changed it since, so nothing is overwritten |
| 2026-12-01 | Project file format 4 stores section IDs (step 1.8). It has nothing to see in the app, so it was ticked on tests alone |
| 2026-12-01 | Microsoft.Data.Sqlite 10.0.15 (MIT) |
| 2026-12-01 | Step 1.7 accepted by the user |
| 2026-12-01 | The command-line tool refuses to change a project that is open in the app. The app asks before it overwrites a file that was changed outside |
| 2026-12-01 | Command-line tool `furn` (src/Furniture.Cli). It only executes commands of `Core`, all or none. Its help is the only documentation an AI gets, so every new command must be in it |
| 2026-12-01 | A project file is locked while the app has it open or the tool changes it (%LocalAppData%/Furniture/Locks). Works between programs of one user on one PC |
| 2026-12-01 | An independent AI built the bookcase of step 1.4 and a wardrobe from a prompt, with only the tool and its help. All sizes matched the hand calculation. Its criticism was used to improve the help (--brief, board paths such as inside/1#2, total size). Not done yet: numbers in error messages, keeping the other boards in place when one is removed |
| 2026-12-01 | Step 1.9 accepted by the user. Phase 2 comes before 1.10, which will support Claude Code first |
| 2026-12-01 | Removing a shelf or divider keeps the others in place: the joined space becomes automatic, and the other spaces of the group keep their current sizes as fixed sizes |
| 2026-12-01 | Holes and grooves are measured on the finished part, from a named edge, so they stay right when the part is resized. A rebate is a groove at distance 0 |
| 2026-12-01 | A change that would leave a hole or groove outside its part is refused, rather than losing it silently |
| 2026-12-01 | Holes and grooves belong to the part like its other changes: they have permanent IDs, and parts that are drilled differently get separate rows in the part list |
| 2026-12-01 | Project file format 5 stores holes and grooves |
| 2026-12-01 | The plan has the step "conflicting holes" in 2.6. Until then, holes may overlap |
| 2026-12-01 | Every feature is documented in `docs` in the same step, for the people who use the program. The pages for all features up to 2.1 were written afterwards |
| 2026-12-01 | Isolate moves the camera to the part, and rotating turns around it. Inertia of the camera is off, because a coasting camera would keep its old turning point. Show all returns to the whole cabinet. Hide does not move the camera |
| 2026-12-01 | Step 2.1 accepted by the user. 2.2 starts with example measurements, because the workshop's own are not known yet |
| 2026-12-01 | Joints are calculated from the standards and never stored one by one. Both holes of a joint are calculated from one point, so they always line up |
| 2026-12-01 | Joints are off until a type is chosen, because the measurements are examples. Older projects have none |
| 2026-12-01 | Panels on both sides of a board: the joints of one are moved, so that the holes do not meet. Of two opposite screwed panels, one gets dowels |
| 2026-12-01 | Assumptions, not confirmed: cams are below the bottom and shelves, above the top, right of dividers. Positions count from the body front, and are the same for every panel |
| 2026-12-01 | A joint that does not fit refuses the change, instead of being left out silently |
| 2026-12-01 | Joints do not split rows of the part list, because mirrored sides are cut equally. Drawings (3.2) must show both |
| 2026-12-01 | Project file format 6 stores joints. Library schema 2 makes older programs refuse the library, because they would lose the joints |
| 2026-12-01 | Step 2.2 accepted by the user. 2.3 starts with example measurements |
| 2026-12-01 | Back panel: behind the body, in a rebate or in a groove. Shelves and dividers end before the rebate or groove |
| 2026-12-01 | Shelf pins: around each shelf (exact), or full rows on a fixed grid. With full rows the drawing is not changed; the program says how much a shelf moves |
| 2026-12-01 | The height is that of the body. A base (legs, plinth, sides to the floor) is below it, at negative z |
| 2026-12-01 | An additional pin hole that would meet something is left out. A hole that a shelf rests on is never left out: the change is refused |
| 2026-12-01 | Hardware (dowels, screws, cams, pins, legs) is counted, not stored |
| 2026-12-01 | Assumptions, not confirmed: grooves run through, plinth without bands, no drilling for legs, 4 pins for each loose shelf |
| 2026-12-01 | Project file format 7, library schema 3 |
| 2026-12-01 | Step 2.3 accepted by the user, before its last checks were finished. They found missing tests, but no fault |
| 2026-12-02 | Step 2.3a added by the user: show joints, pins, legs, bands and grain in 3D. Models of manufacturers are added later (2.5a; the place in the order is a proposal) |
| 2026-12-02 | Shapes of fittings are calculated from the standards and not stored, so the project file does not change |
| 2026-12-02 | Doors are set per section (2.4): recommendation accepted |
| 2026-12-02 | Fault of 2.3 corrected: with full rows, the hole a shelf rests on could be left out. The change is now refused |
| 2026-12-02 | Step 2.3a accepted by the user. Recommendation accepted: front legs are placed behind the plinth, with a leg diameter in the standards. Built together with 2.4 |
| 2026-12-02 | Doors belong to the whole front or to a section. Doors of a section replace those around it and inside it |
| 2026-12-02 | A door of a section is the same part as long as its section and its place in it exist |
| 2026-12-02 | Hinges: cup in the door, plate with two holes one above the other, off until chosen. The measurements are examples |
| 2026-12-02 | Plates on both sides of a divider are moved apart with the same shift as joints |
| 2026-12-02 | Shelves near a hinge are reported, not moved. A door without a board to hang on is reported and not drilled |
| 2026-12-02 | Front legs are behind the plinth. Legs of older projects with a plinth move |
| 2026-12-02 | Project file format 8, library schema 4 |
| 2026-12-02 | Background builds of an editor have their own folder (Directory.Build.props). They could break a normal build at the same time |
| 2026-12-02 | Step 2.4 accepted by the user, before its last checks were finished. The hinge measurements are not compared with a datasheet yet. It must be done before stop point C |
| 2026-12-02 | Drawers belong to an undivided space. Fronts: overlay, inset, or none (inner drawers behind doors) |
| 2026-12-02 | Drawers with fronts replace doors in front of them. Doors that are set later turn drawers into inner ones |
| 2026-12-02 | Box: ends between the sides, bottom in grooves on all four sides, own materials. It is as long as the longest slide that fits |
| 2026-12-02 | Slides at the sides of the box only, off until chosen. The measurements are examples. Undermount slides and the corners of the box are open |
| 2026-12-02 | Project file format 9, library schema 5 |
| 2026-12-02 | 2.4: deliberate-break checks stopped early, after one of them used up the memory of the PC. 2.5: none, by decision of the user. Such checks need a memory limit and a timeout |
| 2026-12-02 | Step 2.5 accepted by the user. Recommendations accepted: box corners with dowels, and 2.6 before 2.5a. The slide measurements are not compared with a datasheet yet |
| 2026-12-02 | Warnings never stop a change. What the program makes itself is refused instead, so warnings are about what the user changed by hand and about sizes |
| 2026-12-02 | One sheet size in the standards (example 2800 x 2070), with the grain along its length. Kerf and trim come with phase 4 |
| 2026-12-02 | Templates are only shapes; the standards stay those of the library. A template is refused if the standards do not allow it, also because of drilling |
| 2026-12-02 | Box corners: dowels with the dowel measurements of joints, off until chosen. Project file format 10, library schema 6 |
| 2026-12-02 | Step 2.6 accepted by the user. Recommendations accepted: hinges move away from shelf pins (built with 3.1), and real samples of joint, hinge and slide before part drawings (3.2). Stop point B is still open |
| 2026-12-02 | Hinges move away from the pins that shelves rest on, by whole millimeters up to the hinge clearance. A notice says how far |
| 2026-12-02 | Excel files are written directly as Office Open XML (Furniture.Output), without a package. ClosedXML was not used: it needs a font package with its own license |
| 2026-12-02 | Cut list totals: area of the cut sizes per material, finished edge length per band with an extra per edge (standard, example 0). No prices |
| 2026-12-02 | The CSV of the tool changed: columns in the order of the cut list, and totals and hardware after the parts |
| 2026-12-02 | Project file format 11 (extra per edge), library schema 7 |
| 2026-12-02 | Step 2.5a moved after phase 4 by the user: models of manufacturers only change the look, and production does not depend on them. Proposal for later: STL or OBJ per fitting in the library, never in the repository; STEP only if a manufacturer offers nothing else |
| 2026-12-02 | Step 3.1 accepted by the user |
| 2026-12-02 | Step 3.2 started by the user before the real samples of joint, hinge and slide. They must be drilled before stop point C |
| 2026-12-02 | PDF files are written directly (Furniture.Output), without a package. PDFsharp is AGPL from its newer versions (6.5); 6.2.4 is the last MIT version |
| 2026-12-02 | Drawings use Arial of Windows, embedded in PDF files with only the letters used. Its license allows embedding. Screen, printer and PDF draw the same shapes |
| 2026-12-02 | A drawing for each row of the cut list. Parts of a row that are drilled differently get a drawing each (3a, 3b), such as the mirrored sides |
| 2026-12-02 | A view shows a large face from outside, with up in the cabinet up on the page; faces that look up or down have the back at the top. A view for each drilled or grooved large face; holes in edges are dashed in the first view |
| 2026-12-02 | Positions are measured from the left and bottom edge of the view, on the finished part. The table has every position; dimensions on the drawing leave out those that would overlap |
| 2026-12-02 | Paper A4 or A3, landscape, at the largest standard scale that fits. The window shows the cabinet as it was when it opened |
| 2026-12-02 | Holes have the same colors on paper as in the 3D view |
| 2026-12-02 | Step 3.2 accepted by the user |
| 2026-12-02 | Overall drawing: front with doors, right side and top, with outside, body and base sizes. Assembly drawing: front without doors and drawer fronts, side without the right side, part numbers, clear sizes, parts and hardware. Both come before the part drawings and are numbered with them |
| 2026-12-02 | Part numbers on the whole cabinet are those of the part drawings (1a, 1b), placed on a point that no nearer part covers |
| 2026-12-02 | The dashed lines on a door meet at the side of its hinges; the note on the page says so |
| 2026-12-02 | Clear heights are given for each column between sides and dividers, from board to board. No exploded view or assembly steps (P2, P3) |
| 2026-12-02 | The menu is now File > Drawings...; furn drawings has --only cabinet or parts |
| 2026-12-02 | Step 3.3 accepted by the user |
| 2026-12-02 | Labels on A4 sheets, the user's choice. Five common sheets are built in (default 3 × 8 of 70 × 37 mm) and chosen when printing; nothing is stored in the project or the library |
| 2026-12-02 | One label for each part, with the number of its part drawing, name, finished size with thickness, cut size, material, project, short ID and "n of m", and a diagram of banded edges and grain |
| 2026-12-02 | Labels can start at any label of the first sheet, and can be printed with outlines to test on plain paper |
| 2026-12-02 | Step 3.4 accepted by the user. Phase 3 is complete |
| 2026-12-02 | Step 1.6a started by the user before stop point C |
| 2026-12-02 | A free panel has length, width, how it lies (like a shelf, a side or a back) and any material. Along each axis it is anchored: a point of the panel (low side, middle, high side) at a distance from a point of a part or of the body. It moves with that part |
| 2026-12-02 | A change that would remove a part a panel is attached to is refused. A panel can be attached to panels before it only, so that none depends on itself |
| 2026-12-02 | Dragging moves a panel in the plane that faces the camera most. A side or the middle snaps to a side or middle of a part within 14 pixels; of equal choices the part nearest to the panel wins. Without a snap the position is rounded to whole mm from the body. One drag is one undo step |
| 2026-12-02 | Free panels may overlap other parts (a warning, never refused) and get no joints or fittings. They are parts in the cut list, drawings and labels |
| 2026-12-02 | Project file format 12 stores free panels. furn has addPanel, setPanel and removePanel, and "panels" in show |
| 2026-12-02 | Step 1.6a accepted by the user |
| 2026-12-02 | A group is a panel and the panels attached to it. "Moves with" attaches a panel to the lead on all axes where it is, and moves it with its group to the end of the list. Leaving a group attaches it to the body where it is. No new data, so the file format stays 12 |
| 2026-12-02 | Copies of a panel and its group get new IDs and are attached like the originals, further along one axis, so they stay exact. Names, materials, bands and holes are copied, with new IDs for the holes |
| 2026-12-02 | Mirror images only left to right, across the middle of the body. A panel attached to a part is attached to the part at the mirrored place, or else to the body. Holes, grooves and bands are mirrored |
| 2026-12-02 | A dragged panel that does not snap stays attached to what it was attached to (before: the body), so that a member of a group stays in it |
| 2026-12-02 | Step 1.6b accepted by the user. All steps before phase 4 are done |
| 2026-12-02 | Step 4.1 started by the user before stop point C |
| 2026-12-02 | Saw kerf and trim on every edge of a sheet are standards (examples 4 and 10). Parts are cut from the sheet without its trim; the warning "larger than a sheet" uses that size too. Project file format 13, library schema 8. Older files get the examples |
| 2026-12-02 | Still one sheet size for all materials. Each material (name and thickness) has its own sheets |
| 2026-12-02 | The cutting plan is calculated, not stored, in the new project Furniture.Cutting. Guillotine cuts: each cut runs from edge to edge of the piece it divides, and the cuts are listed in an order a panel saw can make them. A part with grain keeps it along the sheet; one without may be turned |
| 2026-12-02 | Layout: several orders and rules are tried; fewest sheets wins, then the largest offcut, then the fewest cuts. A good approximation, not proven best. 400 parts take about 0.4 s, so it runs when the window opens, not in the background |
| 2026-12-02 | Waste is everything of the used sheets that is not a part: trim, kerf, offcuts and the rest of the last sheet |
| 2026-12-02 | File > Cutting plan... shows a page for each sheet, with print and PDF from the drawing pages. furn cutting gives JSON or PDF. Cut order on paper, totals and the whole project remain for 4.2 |
| 2026-12-02 | Step 4.1 accepted by the user |
| 2026-12-02 | Cut order: the cuts of a sheet are in the order of the saw. After each cut the lower or left piece is cut into its parts, then the rest. Each cut has the size to set, from the cut to the left or lower edge of the piece that is cut |
| 2026-12-02 | The plan starts with a page of totals: pieces, sheets, parts and waste of each material, edge bands and hardware of all pieces |
| 2026-12-02 | A project file still holds one cabinet. "The whole project" is done by adding other project files to the plan: all share the sheets, the same file twice is two cabinets. Sheet, kerf and trim are those of the open project (first file); others are named if theirs differ. Part numbers get the piece first (2-3a) when there are several |
| 2026-12-02 | furn cutting takes several project files, then an optional PDF file. notPlaced lists objects with piece and part. Cuts have "size" |
| 2026-12-02 | Step 4.2 accepted by the user. The program can be used for production; a real project cut from the plan is still to be done |
| 2026-12-02 | Step 2.5a started by the user. Recommendation of 3.1 applied: STL (binary or text) and OBJ, read without a package. STEP is not read |
| 2026-12-02 | Every fitting has a frame: a point and three directions (docs/fitting-models.md). A model is scaled from its unit, turned in quarter turns about X, then Y, then Z, moved, and drawn in the frame. Right slides are mirrored; everything else is turned, not mirrored |
| 2026-12-02 | Models are kept in the library only (schema 9, table models), at most one for each kind of fitting. Not in projects, because they only change the look, and not in the library export, because of their size |
| 2026-12-02 | Library > Fitting models... is a window beside the cabinet: Apply saves to the library and shows the models at once. The view draws a model once for each frame on the graphics card (instancing); a model that cannot be read keeps the simple shape |
| 2026-12-02 | Limits: 32 MB and 200 000 triangles for each model |
| 2026-12-02 | Step 2.5a accepted by the user |
| 2026-12-02 | Step 5.1 started by the user |
| 2026-12-02 | The room is kept in the document state (in CabinetParameters for now), so that it is undone and saved with the project. It does not change the cabinet. Step 5.2 will restructure the project for several pieces in a room |
| 2026-12-02 | Walls go counterclockwise with the room on the left, wall 1 from 0, 0 along X. Each wall has its measured inner length and the corner at its start; the last wall closes the room, so its length and both of its corners are calculated, and the measured last length is only compared |
| 2026-12-02 | Doors, windows and obstacles belong to a wall, measured from its start along the inner face. Obstacles are boxes on a wall. Wall thickness is only for drawing, outward, with mitred corners. Splitting a wall keeps the room; removing one closes it again |
| 2026-12-02 | Colors of walls, floor and ceiling from presets (#RRGGBB in the file). The ceiling is not drawn in 3D, so that the room can be seen from above |
| 2026-12-02 | Room > Edit room... is a window beside the cabinet with plan and 3D, on the same document: one undo history. furn has the room commands; walls, openings and obstacles are numbered from 1. Project file format 14 |
| 2026-12-02 | Known: the UI test MarkTests.A_real_click_finds_the_hole_the_part_or_nothing fails in about half of the full runs, and also on the commit before 2.5a (3 of 3 runs), so it is not caused by 2.5a or 5.1. It passes alone. It hit-tests the real 3D view; to be investigated |
| 2026-12-02 | Step 5.1 accepted by the user. A real measured room is still to be drawn |
| 2026-12-02 | Step 5.2 started by the user. Split in 5.2a (designs, instances, distances, edit in place, make unique) and 5.2b (dragging with snapping, collision warning), because it does not fit in one session |
| 2026-12-02 | A project has one or more designs and one set of standards for all of them. The document state is the whole project: designs with their parts, standards and room. Which design is current is not part of the history; undo and redo show the design they change |
| 2026-12-02 | The room moved from the cabinet to the project. Room commands are commands of the room (IRoomCommand), checked with the designs of the project |
| 2026-12-02 | An instance stands against a wall (wall, distance from its start to the near side, gap behind) and follows that wall, or free (front left corner of the body and an angle). Its elevation is that of its lowest point, base included. Its size is that of all its parts and fittings, doors and back included |
| 2026-12-02 | Against a wall a piece is turned so that its front looks into the room; seen from the front, its right side is at the start of the wall |
| 2026-12-02 | A copy of a design ("Copy", "Make unique") gets new part IDs, also for shelves and dividers; changes of single parts and free panels follow. Make unique is one undo step. A design in the room, the last design, and a wall with a piece against it cannot be removed |
| 2026-12-02 | Project file format 15: the first design stays where version 14 had the cabinet, with its ID and name; the others follow; the room is part of the project. Older files open with one design, "Cabinet 1" |
| 2026-12-02 | furn: addDesign, useDesign, renameDesign, removeDesign, copyDesign, addInstance, setInstance, removeInstance, makeUnique. Every apply starts with design 1 |
| 2026-12-02 | The cutting plan can cut all designs of the project, each as often as it stands in the room and at least once; added project files bring all their designs |
| 2026-12-02 | Step 5.2a accepted by the user. A real room furnished with own designs is still to be done |
| 2026-12-02 | Dragging a piece in the plan: near a wall (14 pixels) it stands against it and snaps along it to the ends of the wall and the sides of the pieces there; elsewhere it stands free, turned as it was, on whole mm. One drag is one undo step |
| 2026-12-02 | Warnings, never refusals: pieces that overlap (outline and height), a piece in or through a wall or outside the room, a piece that meets an obstacle. Overlaps under 0.5 mm do not count, so touching is allowed. Shown in the room window, red in the plan, and in furn show (room.warnings) |
| 2026-12-02 | Clearance of doors, drawers and walkways (P2) and turning by dragging are left out |
| 2026-12-02 | Step 5.2b accepted by the user. Phase 5 is built; a real room furnished with own designs is still to be done |
