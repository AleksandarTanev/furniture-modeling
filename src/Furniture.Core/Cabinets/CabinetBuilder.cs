using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

public static class CabinetBuilder
{
    /// <param name="idFor">Gives the permanent ID of the part in a slot, except shelves and dividers, which have their own. By default it is new.</param>
    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
    /// <exception cref="CabinetCommandException">A change of a single part is not possible.</exception>
    public static IReadOnlyList<Part> Build(
        CabinetParameters p, WorkshopStandards s, Func<PartSlot, PartId>? idFor = null)
    {
        if (CabinetValidator.Validate(p, s) is { } error)
            throw new ArgumentException($"Cabinet cannot be built: {error}", nameof(p));

        var layout = CabinetLayout.From(p, s);
        var t = s.Board.Thickness;
        var front = EdgeBanding.FrontOnly(s.Band);
        var parts = new List<Part>();
        idFor ??= _ => PartId.New();

        void Add(PartSlot slot, PartKind kind, PanelSize size, Material material, EdgeBanding banding, Placement placement) =>
            AddPart(idFor(slot), slot, kind, size, material, banding, placement);

        void AddPart(PartId id, PartSlot slot, PartKind kind, PanelSize size, Material material, EdgeBanding banding,
            Placement placement, DoorInfo? door = null, DrawerInfo? drawer = null) =>
            parts.Add(Finish(new Part(id, slot, parts.Count + 1, kind, size, material, banding,
                material.HasGrain ? GrainDirection.AlongLength : GrainDirection.None, placement) { Door = door, Drawer = drawer }, p, s));

        foreach (var (role, x) in new[] { (PartRole.LeftSide, 0m), (PartRole.RightSide, p.Width - t) })
            Add(new(role), PartKind.Side, layout.Side, s.Board, front,
                new(new(x, 0m, p.Height - layout.Side.Length), Axis.Z, Axis.Y));

        foreach (var (role, z) in new[] { (PartRole.Bottom, 0m), (PartRole.Top, p.Height - t) })
            Add(new(role), PartKind.TopBottom, layout.TopBottom, s.Board, front, new(new(t, 0m, z), Axis.X, Axis.Y));

        var (shelves, dividers) = (0, 0);
        foreach (var x in SectionLayout.For(p, s).Separators)
        {
            var size = CabinetLayout.SeparatorSize(x, p, s);
            if (x.Direction == SplitDirection.Columns)
            {
                AddPart(x.Separator.Id, new(PartRole.Divider, dividers++), PartKind.Divider, size, s.Board, front,
                    new(new(x.Area.X, 0m, x.Area.Z), Axis.Z, Axis.Y));
            }
            else
            {
                // A loose shelf is flush with the rear of the body and has clearance at both sides.
                var origin = x.IsFixed
                    ? new Point3(x.Area.X, 0m, x.Area.Z)
                    : new Point3(x.Area.X + s.ShelfWidthClearance / 2, s.ShelfDepthReduction, x.Area.Z);
                AddPart(x.Separator.Id, new(PartRole.Shelf, shelves++), PartKind.Shelf, size, s.Board, front,
                    new(origin, Axis.X, Axis.Y));
            }
        }

        foreach (var door in DoorLayout.For(p, s))
            AddPart(idFor(door.Slot), door.Slot, PartKind.Door, door.Size, s.Board, EdgeBanding.All(s.Band),
                new(door.Origin, Axis.Z, Axis.X), new DoorInfo(door.Number, door.Set.Mount, DoorLayout.HingesOf(door)));

        foreach (var drawer in DrawerLayout.For(p, s))
            foreach (var panel in DrawerBuilder.Panels(drawer, s))
                AddPart(idFor(drawer.Slot(panel.Role)), drawer.Slot(panel.Role), panel.Kind, panel.Size, panel.Material, panel.Banding,
                    panel.Placement, drawer: new DrawerInfo(drawer.Number, drawer.Set.Front));

        Add(new(PartRole.Back), PartKind.Back, layout.Back, s.BackPanel, EdgeBanding.None,
            new(layout.BackOrigin, Axis.X, Axis.Z));

        var f = s.Fittings;
        if (f.HasPlinth)
        {
            // Between the sides if they reach the floor, or else over the full width in front of the legs.
            var x = f.Base == BaseType.SidesToFloor ? t : 0m;
            Add(new(PartRole.Plinth), PartKind.Plinth, new(p.Width - 2 * x, f.BaseHeight - f.PlinthGap), s.Board, EdgeBanding.None,
                new(new(x, f.PlinthSetback, f.PlinthGap - f.BaseHeight), Axis.X, Axis.Z));
        }

        // An inset door needs the room in front of shelves and dividers.
        foreach (var door in parts.Where(x => x.Door?.Mount == DoorMount.Inset))
            if (parts.Any(x => x.Id != door.Id && x.Bounds.Overlaps(door.Bounds)))
                throw new CabinetCommandException(CabinetError.DoorsDoNotFit);

        // Not within a drawer: its bottom is in the grooves of its sides.
        foreach (var part in parts.Where(x => x.Drawer is not null))
            if (parts.Any(x => x.Drawer?.Number != part.Drawer!.Number && x.Bounds.Overlaps(part.Bounds)))
                throw new CabinetCommandException(CabinetError.DrawersDoNotFit);

        // Free panels, each attached to a part before it. They may overlap anything: that is a warning, not an error.
        var body = FreePanels.Body(p);
        foreach (var (panel, index) in p.FreePanels.Select((x, i) => (x, i)))
        {
            var origin = FreePanels.Origin(panel, body, id => parts.FirstOrDefault(x => x.Id == id)?.Bounds);
            var (length, width) = panel.Axes;
            AddPart(panel.Id, new PartSlot(PartRole.Panel, index), PartKind.Panel, new PanelSize(panel.Length, panel.Width),
                panel.Material, EdgeBanding.None, new Placement(origin, length, width));
        }

        var joined = JointBuilder.Attach(parts, LooseShelves(p, s), s.Joints);
        return FittingBuilder.Attach(DrawerBuilder.Attach(HingeBuilder.Attach(joined, p, s), p, s), p, s);
    }

    public static IReadOnlySet<PartId> LooseShelves(CabinetParameters p, WorkshopStandards s) =>
        SectionLayout.For(p, s).Separators
            .Where(x => x.Direction == SplitDirection.Rows && !x.IsFixed).Select(x => x.Separator.Id).ToHashSet();

    private static Part Finish(Part part, CabinetParameters p, WorkshopStandards s)
    {
        var change = p.Overrides[part.Id];
        if (change.Material is { } material && material.Thickness != part.Material.Thickness)
            throw new CabinetCommandException(CabinetError.MaterialThickness);

        part = change.ApplyTo(part);
        if (part.Operations.Count > OperationGeometry.MaxPerPart)
            throw new CabinetCommandException(CabinetError.TooManyOperations);
        foreach (var operation in part.Operations)
            if (OperationGeometry.Check(part, operation) is { } error)
                throw new CabinetCommandException(error);

        var cut = CutSizeCalculator.Calculate(part.Size, part.Banding, s.PreMilling);
        return cut is { Length: > 0, Width: > 0 } ? part : throw new CabinetCommandException(CabinetError.PartTooSmall);
    }
}
