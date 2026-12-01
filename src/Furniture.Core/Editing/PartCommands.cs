using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>Changes one part. Null always means the default of the cabinet.</summary>
public abstract record PartCommand(PartId Part) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with
    {
        Overrides = current.Overrides.With(Part, Change(current.Overrides[Part])),
    };

    protected abstract PartOverride Change(PartOverride current);
}

public sealed record SetPartName(PartId Part, string? Name) : PartCommand(Part)
{
    protected override PartOverride Change(PartOverride current)
    {
        var name = Name?.Trim();
        if (name?.Length > PartOverride.MaxNameLength) throw new CabinetCommandException(CabinetError.NameTooLong);
        return current with { Name = string.IsNullOrEmpty(name) ? null : name };
    }
}

public sealed record SetPartMaterial(PartId Part, Material? Material) : PartCommand(Part)
{
    protected override PartOverride Change(PartOverride current) => current with { Material = Material };
}

public sealed record SetPartGrain(PartId Part, GrainDirection? Grain) : PartCommand(Part)
{
    protected override PartOverride Change(PartOverride current) => current with { Grain = Grain };
}

public sealed record SetPartBand(PartId Part, PartEdge Edge, BandChoice? Band) : PartCommand(Part)
{
    protected override PartOverride Change(PartOverride current) => current.WithBand(Edge, Band);
}

/// <summary>Removes all changes of one part.</summary>
public sealed record ResetPart(PartId Part) : PartCommand(Part)
{
    protected override PartOverride Change(PartOverride current) => PartOverride.None;
}
