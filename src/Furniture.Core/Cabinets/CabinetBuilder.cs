using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

public static class CabinetBuilder
{
    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
    public static IReadOnlyList<Part> Build(CabinetParameters p, WorkshopStandards s)
    {
        if (CabinetValidator.Validate(p, s) is { } error)
            throw new ArgumentException($"Cabinet cannot be built: {error}", nameof(p));

        var layout = CabinetLayout.From(p, s);
        var t = s.Board.Thickness;
        var front = EdgeBanding.FrontOnly(s.Band);
        var parts = new List<Part>();

        void Add(PartKind kind, PanelSize size, Material material, EdgeBanding banding, Placement placement) =>
            parts.Add(new Part(parts.Count + 1, kind, size, material, banding,
                material.HasGrain ? GrainDirection.AlongLength : GrainDirection.None, placement));

        foreach (var x in new[] { 0m, p.Width - t })
            Add(PartKind.Side, layout.Side, s.Board, front, new(new(x, 0m, 0m), Axis.Z, Axis.Y));

        foreach (var z in new[] { 0m, p.Height - t })
            Add(PartKind.TopBottom, layout.TopBottom, s.Board, front, new(new(t, 0m, z), Axis.X, Axis.Y));

        for (var i = 0; i < p.ShelfCount; i++)
        {
            // Flush with the rear of the body, with equal openings between shelves.
            var z = t + layout.ShelfOpening + i * (layout.ShelfOpening + t);
            Add(PartKind.Shelf, layout.Shelf, s.Board, front,
                new(new(t + s.ShelfWidthClearance / 2, s.ShelfDepthReduction, z), Axis.X, Axis.Y));
        }

        for (var i = 0; i < p.DoorCount; i++)
        {
            var x = s.DoorMargin + i * (layout.Door.Width + s.DoorGap);
            Add(PartKind.Door, layout.Door, s.Board, EdgeBanding.All(s.Band),
                new(new(x, -t, s.DoorMargin), Axis.Z, Axis.X));
        }

        Add(PartKind.Back, layout.Back, s.BackPanel, EdgeBanding.None,
            new(new(s.BackMargin, p.Depth, s.BackMargin), Axis.X, Axis.Z));

        return parts;
    }
}
