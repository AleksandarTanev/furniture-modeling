using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Panels;

/// <summary>
/// Groups, copies and mirror images of free panels. A group is a panel and the panels attached to it, directly or
/// through each other: they move with it.
/// </summary>
public static class PanelGroups
{
    private static readonly Axis[] Axes = [Axis.X, Axis.Y, Axis.Z];

    /// <summary>The panel and every panel attached to it, directly or through others, in the order of the list.</summary>
    public static IReadOnlyList<FreePanel> GroupOf(IReadOnlyList<FreePanel> panels, PartId leader)
    {
        var members = new HashSet<PartId> { leader };
        foreach (var panel in panels.SkipWhile(p => p.Id != leader).Skip(1))
            if (Axes.Any(a => panel[a].Part is { } id && members.Contains(id)))
                members.Add(panel.Id);
        return panels.Where(p => members.Contains(p.Id)).ToList();
    }

    /// <summary>The panels that a panel is attached to, directly or through others.</summary>
    public static IReadOnlySet<PartId> Above(IReadOnlyList<FreePanel> panels, PartId panel)
    {
        var byId = panels.ToDictionary(p => p.Id);
        var found = new HashSet<PartId>();
        var todo = new Stack<PartId>([panel]);
        while (todo.TryPop(out var id))
            if (byId.TryGetValue(id, out var p))
                foreach (var a in Axes)
                    if (p[a].Part is { } to && byId.ContainsKey(to) && found.Add(to))
                        todo.Push(to);
        return found;
    }

    /// <summary>
    /// Copies of the group of a panel, each moved by distance along the axis from the one before. The copies are
    /// attached as the originals: to the copies of their group, and otherwise to the same parts.
    /// </summary>
    public static CabinetParameters Copy(CabinetParameters p, PartId leader, Axis axis, decimal distance, int count)
    {
        if (count < 1 || p.FreePanels.Count + count * GroupOf(p.FreePanels, leader).Count > FreePanel.MaxCount)
            throw new CabinetCommandException(CabinetError.PanelInvalid);

        var group = Group(p, leader);
        var (panels, overrides) = (p.FreePanels.ToList(), p.Overrides);
        for (var n = 1; n <= count; n++)
        {
            var ids = group.ToDictionary(x => x.Id, _ => PartId.New());
            foreach (var original in group)
            {
                var copy = original with { Id = ids[original.Id] };
                foreach (var a in Axes)
                {
                    var anchor = original[a];
                    copy = copy.With(a, anchor.Part is { } to && ids.TryGetValue(to, out var copied)
                        ? anchor with { Part = copied }
                        : a == axis ? anchor with { Offset = anchor.Offset + n * distance } : anchor);
                }

                panels.Add(copy);
                overrides = overrides.With(copy.Id, NewOperationIds(p.Overrides[original.Id]));
            }
        }

        return p with { FreePanels = new(panels), Overrides = overrides };
    }

    /// <summary>
    /// A mirror image of the group of a panel, left to right across the middle of the body. A panel attached to a part
    /// is attached to the part at the mirrored place, such as the right side for the left side, or else to the body.
    /// Holes, grooves and bands are mirrored as well.
    /// </summary>
    /// <param name="parts">The parts of the cabinet now.</param>
    public static CabinetParameters Mirror(CabinetParameters p, PartId leader, IReadOnlyList<Part> parts)
    {
        var group = Group(p, leader);
        if (p.FreePanels.Count + group.Count > FreePanel.MaxCount) throw new CabinetCommandException(CabinetError.PanelInvalid);

        var ids = group.ToDictionary(x => x.Id, _ => PartId.New());
        var (panels, overrides) = (p.FreePanels.ToList(), p.Overrides);
        foreach (var original in group)
        {
            var copy = original with { Id = ids[original.Id] };
            foreach (var a in new[] { Axis.Y, Axis.Z })
                if (original[a].Part is { } to && ids.TryGetValue(to, out var copied))
                    copy = copy.With(a, original[a] with { Part = copied });

            var x = original.X;
            var target = x.Part is not { } part ? null
                : ids.TryGetValue(part, out var inGroup) ? inGroup
                : MirrorOf(parts.FirstOrDefault(q => q.Id == part), parts, p.Width)?.Id;
            copy = copy with
            {
                X = x.Part is not null && target is null
                    // The part has no counterpart: the same place, mirrored, measured from the body.
                    ? MirroredFromBody(parts.First(q => q.Id == original.Id).Bounds, p.Width)
                    : new AxisAnchor(target, Flip(x.Target), Flip(x.Own), -x.Offset),
            };
            panels.Add(copy);
            var source = parts.First(q => q.Id == original.Id);
            overrides = overrides.With(copy.Id, Mirrored(NewOperationIds(p.Overrides[original.Id]), source));
        }

        return p with { FreePanels = new(panels), Overrides = overrides };
    }

    /// <summary>Attaches a panel to the lead of a group on all axes, where it is now.</summary>
    /// <param name="parts">The parts of the cabinet now.</param>
    public static CabinetParameters Join(CabinetParameters p, PartId member, PartId leader, IReadOnlyList<Part> parts)
    {
        if (member == leader || p.FreePanels.All(x => x.Id != member) || p.FreePanels.All(x => x.Id != leader))
            throw new CabinetCommandException(CabinetError.PanelNotFound);

        // The lead must not move with the panel, or each would move the other.
        if (Above(p.FreePanels, leader).Contains(member)) throw new CabinetCommandException(CabinetError.PanelPartMissing);

        var (at, lead) = (parts.First(x => x.Id == member).Bounds.Min, parts.First(x => x.Id == leader).Bounds.Min);
        var panel = p.FreePanels.First(x => x.Id == member);
        panel = panel with
        {
            X = new AxisAnchor(leader, AnchorPoint.Low, AnchorPoint.Low, at.X - lead.X),
            Y = new AxisAnchor(leader, AnchorPoint.Low, AnchorPoint.Low, at.Y - lead.Y),
            Z = new AxisAnchor(leader, AnchorPoint.Low, AnchorPoint.Low, at.Z - lead.Z),
        };

        // A panel can only be attached to panels before it: the panel and its group go to the end of the list.
        var moved = GroupOf(p.FreePanels, member).Select(x => x.Id).ToHashSet();
        var list = p.FreePanels.Where(x => !moved.Contains(x.Id))
            .Concat(p.FreePanels.Where(x => moved.Contains(x.Id)).Select(x => x.Id == member ? panel : x));
        return p with { FreePanels = new(list) };
    }

    /// <summary>Attaches a panel to the body on all axes, where it is now. The panels attached to it stay with it.</summary>
    public static CabinetParameters Leave(CabinetParameters p, PartId member, IReadOnlyList<Part> parts)
    {
        var panel = p.FreePanels.FirstOrDefault(x => x.Id == member) ?? throw new CabinetCommandException(CabinetError.PanelNotFound);
        var at = parts.First(x => x.Id == member).Bounds.Min;
        panel = panel with { X = AxisAnchor.Body(at.X), Y = AxisAnchor.Body(at.Y), Z = AxisAnchor.Body(at.Z) };
        return p with { FreePanels = new(p.FreePanels.Select(x => x.Id == member ? panel : x)) };
    }

    private static IReadOnlyList<FreePanel> Group(CabinetParameters p, PartId leader) =>
        p.FreePanels.Any(x => x.Id == leader) ? GroupOf(p.FreePanels, leader) : throw new CabinetCommandException(CabinetError.PanelNotFound);

    /// <summary>The part at the mirrored place: the same in depth and height, and mirrored across the width.</summary>
    private static Part? MirrorOf(Part? part, IReadOnlyList<Part> parts, decimal width)
    {
        if (part is null) return null;
        var b = part.Bounds;
        return parts.FirstOrDefault(q => q.Bounds == new Box(b.Min with { X = width - b.Max.X }, b.Max with { X = width - b.Min.X }));
    }

    private static AxisAnchor MirroredFromBody(Box bounds, decimal width) => AxisAnchor.Body(width - bounds.Max.X);

    private static AnchorPoint Flip(AnchorPoint point) => point switch
    {
        AnchorPoint.Low => AnchorPoint.High,
        AnchorPoint.High => AnchorPoint.Low,
        _ => AnchorPoint.Center,
    };

    private static PartOverride NewOperationIds(PartOverride change) => change with
    {
        Operations = new(change.Operations.Select(o => o switch
        {
            Hole h => (Operation)(h with { Id = OperationId.New() }),
            Groove g => g with { Id = OperationId.New() },
            _ => o,
        })),
    };

    /// <summary>Holes, grooves and bands as they are on the other side of the mirror, which is across X.</summary>
    private static PartOverride Mirrored(PartOverride change, Part part)
    {
        var length = part.Placement.LengthAxis;
        var width = part.Placement.WidthAxis;
        var result = change with
        {
            Start = length == Axis.X ? change.End : change.Start,
            End = length == Axis.X ? change.Start : change.End,
            Front = width == Axis.X ? change.Back : change.Front,
            Back = width == Axis.X ? change.Front : change.Back,
        };

        PartFace Face(PartFace face) => OperationGeometry.FrameOf(part, face).Normal != Axis.X ? face : face switch
        {
            PartFace.Low => PartFace.High,
            PartFace.High => PartFace.Low,
            PartFace.Start => PartFace.End,
            PartFace.End => PartFace.Start,
            PartFace.Front => PartFace.Back,
            _ => PartFace.Front,
        };

        return result with
        {
            Operations = new(change.Operations.Select(o =>
            {
                var f = OperationGeometry.FrameOf(part, o.Face);
                switch (o)
                {
                    case Hole h:
                        return (Operation)(h with
                        {
                            Face = Face(h.Face),
                            U = f.U == Axis.X ? h.U with { FromEnd = !h.U.FromEnd } : h.U,
                            V = f.V == Axis.X ? h.V with { FromEnd = !h.V.FromEnd } : h.V,
                        });
                    case Groove g:
                        var (along, across) = g.AlongU ? (f.U, f.V) : (f.V, f.U);
                        return g with
                        {
                            Face = Face(g.Face),
                            Distance = across == Axis.X ? g.Distance with { FromEnd = !g.Distance.FromEnd } : g.Distance,
                            StopLow = along == Axis.X ? g.StopHigh : g.StopLow,
                            StopHigh = along == Axis.X ? g.StopLow : g.StopHigh,
                        };
                    default:
                        return o;
                }
            })),
        };
    }
}
