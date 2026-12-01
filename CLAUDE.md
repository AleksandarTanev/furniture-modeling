# Furniture program

Internal furniture workshop tool: parametric modeling, drilling, drawings, cut lists, cutting plans, room fit.
No clients, orders, quotes or pricing.

Read `IMPLEMENTATION_PLAN.md` first: it holds the current step, the rules and the decision log.
The design document is `FurnitureProgram_Design.md`, in the parent folder of this repository.

## Commands

- Build: `dotnet build Furniture.slnx` (warnings are errors)
- Test: `dotnet test --solution Furniture.slnx`
- Run: `dotnet run --project src/Furniture.App/Furniture.App.csproj`
- If the app is running, its files are locked. It may be the user's: never close it, and build with `--artifacts-path <folder>` instead.
- For UI tests, set `FURNITURE_DATA_DIR` so the real recovery folder is not touched

## Rules

- Sizes are `decimal` millimeters. Only Rendering converts to `float`.
- `Furniture.Core` never references UI or 3D code and has no packages.
- The model is the source of truth; views, drawings and lists are generated from it.
- Construction rules come from `WorkshopStandards`, never from values in code.
- A new command of `Core` must also get into the tool: `CommandReader` and the help in `Messages`. Check `docs/furn-guide.md` and `docs/furn-for-ai.md` as well. The help is the reference.
- Library: `LibraryStore`. Project and library never change each other without a user action.
- Project file format: `ProjectFormat`. When it changes, increase the version, keep reading old versions, and never edit the test files of older versions.
- A part's modeled size is its finished size, including banding. Cut size is calculated.
- Axes: X width, Y depth (0 at the body front, positive to the back), Z height.
- Expected numbers in tests come from the design document, the user or a datasheet, not from the code.
- Interface text goes in `Strings.resx`.
- Package versions go in `Directory.Packages.props`. Check the license before adding a package.
- Use `ChoiceBox`, never `ComboBox`. Test lists and trees with the real control (see `PartTreeTests`).
- Document every feature in `docs` in the same step, for the workshop people who use it: how, rules, limits. Correct pages whose behavior changed. Index: `docs/README.md`.
- Build and run all tests before calling a step done.
