using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

public static class CabinetBuilder
{
    /// <param name="idFor">Gives the permanent ID of the part in a slot. By default every part is new.</param>
    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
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
            parts.Add(new Part(idFor(slot), slot, parts.Count + 1, kind, size, material, banding,
                material.HasGrain ? GrainDirection.AlongLength : GrainDirection.None, placement));

        foreach (var (role, x) in new[] { (PartRole.LeftSide, 0m), (PartRole.RightSide, p.Width - t) })
            Add(new(role), PartKind.Side, layout.Side, s.Board, front, new(new(x, 0m, 0m), Axis.Z, Axis.Y));

        foreach (var (role, z) in new[] { (PartRole.Bottom, 0m), (PartRole.Top, p.Height - t) })
            Add(new(role), PartKind.TopBottom, layout.TopBottom, s.Board, front, new(new(t, 0m, z), Axis.X, Axis.Y));

        for (var i = 0; i < p.ShelfCount; i++)
        {
            // Flush with the rear of the body, with equal openings between shelves.
            var z = t + layout.ShelfOpening + i * (layout.ShelfOpening + t);
            Add(new(PartRole.Shelf, i), PartKind.Shelf, layout.Shelf, s.Board, front,
                new(new(t + s.ShelfWidthClearance / 2, s.ShelfDepthReduction, z), Axis.X, Axis.Y));
        }

        for (var i = 0; i < p.DoorCount; i++)
        {
            var x = s.DoorMargin + i * (layout.Door.Width + s.DoorGap);
            Add(new(PartRole.Door, i), PartKind.Door, layout.Door, s.Board, EdgeBanding.All(s.Band),
                new(new(x, -t, s.DoorMargin), Axis.Z, Axis.X));
        }

        Add(new(PartRole.Back), PartKind.Back, layout.Back, s.BackPanel, EdgeBanding.None,
            new(new(s.BackMargin, p.Depth, s.BackMargin), Axis.X, Axis.Z));

        return parts;
    }
}
