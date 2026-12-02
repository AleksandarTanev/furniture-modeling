using Furniture.Core.Cabinets;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>
/// Adds a free panel at the end of the list, or replaces the one with the same ID. A panel can be attached to the parts
/// of the cabinet and to panels before it in the list; anything else is refused when the cabinet is built.
/// </summary>
public sealed record SetFreePanel(FreePanel Panel) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        var panels = current.FreePanels;
        if (panels.Any(x => x.Id == Panel.Id))
            return current with { FreePanels = new(panels.Select(x => x.Id == Panel.Id ? Panel : x)) };
        if (panels.Count >= FreePanel.MaxCount) throw new CabinetCommandException(CabinetError.PanelInvalid);
        return current with { FreePanels = new(panels.Append(Panel)) };
    }
}

/// <summary>Removes a free panel. Refused while another panel is attached to it.</summary>
public sealed record RemoveFreePanel(PartId Panel) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        current.FreePanels.Any(x => x.Id == Panel)
            ? current with { FreePanels = new(current.FreePanels.Where(x => x.Id != Panel)) }
            : throw new CabinetCommandException(CabinetError.PanelNotFound);
}

/// <summary>Copies a panel and its group count times, each distance further along the axis.</summary>
public sealed record CopyFreePanels(PartId Panel, Axis Axis, decimal Distance, int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        PanelGroups.Copy(current, Panel, Axis, Distance, Count);
}

/// <summary>A mirror image of a panel and its group, left to right.</summary>
/// <param name="Parts">The parts of the cabinet now.</param>
public sealed record MirrorFreePanels(PartId Panel, IReadOnlyList<Part> Parts) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        PanelGroups.Mirror(current, Panel, Parts);
}

/// <summary>Attaches a panel to the lead of a group, where it is, so that it moves with it.</summary>
/// <param name="Parts">The parts of the cabinet now.</param>
public sealed record JoinPanelGroup(PartId Panel, PartId Leader, IReadOnlyList<Part> Parts) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        PanelGroups.Join(current, Panel, Leader, Parts);
}

/// <summary>Attaches a panel to the body, where it is, so that it no longer moves with anything.</summary>
/// <param name="Parts">The parts of the cabinet now.</param>
public sealed record LeavePanelGroup(PartId Panel, IReadOnlyList<Part> Parts) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        PanelGroups.Leave(current, Panel, Parts);
}
