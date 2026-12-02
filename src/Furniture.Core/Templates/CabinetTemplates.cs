using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Sections;

namespace Furniture.Core.Templates;

/// <summary>A starting point for a new cabinet. Only its shape: the standards stay those of the workshop.</summary>
/// <param name="Id">Stable name, for the tool and the interface.</param>
/// <param name="Width">Width of the body.</param>
/// <param name="Height">Height of the body.</param>
/// <param name="Depth">Depth of the body.</param>
/// <param name="Steps">The changes that make it, one after another. Each may look at the cabinet so far.</param>
public sealed record CabinetTemplate(
    string Id, decimal Width, decimal Height, decimal Depth, Func<Func<CabinetParameters>, IEnumerable<ICabinetCommand>> Steps)
{
    public static IReadOnlyList<CabinetTemplate> All { get; } =
    [
        new("baseCabinet", 800m, 720m, 560m, _ => [new SetShelfCount(1), new SetDoorCount(2)]),
        new("wallCabinet", 800m, 720m, 320m, _ => [new SetShelfCount(2), new SetDoorCount(2)]),
        new("bookcase", 800m, 2000m, 300m, _ => [new SetShelfCount(5)]),
        new("chestOfDrawers", 800m, 900m, 500m, p => [new SetDrawerCount(p().Interior.Id, 4)]),
        new("wardrobe", 1000m, 2200m, 580m, Wardrobe),
    ];

    /// <summary>The cabinet. The standards decide sizes, so a template can fail with standards that do not allow it.</summary>
    /// <exception cref="CabinetCommandException">The template cannot be built with these standards.</exception>
    public CabinetParameters Create(WorkshopStandards standards)
    {
        var p = new CabinetParameters(Width, Height, Depth, DoorCount: 0) { Interior = Space.New() };
        foreach (var step in Steps(() => p)) p = Apply(p, step, standards);

        // Sizes alone are not enough: joints, pins and hinges must fit as well.
        CabinetBuilder.Build(p, standards);
        return p;

        CabinetParameters Apply(CabinetParameters current, ICabinetCommand step, WorkshopStandards s)
        {
            var next = step.Apply(current, s);
            return CabinetValidator.Validate(next, s) is { } error ? throw new CabinetCommandException(error) : next;
        }
    }

    /// <summary>Shelves at the left. Hanging room at the right, with three inner drawers below a fixed shelf.</summary>
    /// <remarks>New sections get new IDs, so every step looks them up in the cabinet as it is by then.</remarks>
    private static IEnumerable<ICabinetCommand> Wardrobe(Func<CabinetParameters> p)
    {
        Split Columns() => (Split)p().Interior;
        Split Right() => (Split)Columns().Children[1].Section;
        yield return new SetDividerCount(p().Interior.Id, 1);
        yield return new SetShelfCount(5, Columns().Children[0].Section.Id);
        yield return new SetShelfCount(1, Columns().Children[1].Section.Id);
        yield return new SetSectionSize(Right().Children[0].Section.Id, 700m);
        yield return new SetShelfFixed(Right().Separators[0].Id, true);
        yield return new SetDrawerCount(Right().Children[0].Section.Id, 3);
        yield return new SetDoorCount(1, Columns().Children[0].Section.Id);
        yield return new SetDoorCount(1, Right().Id);
        yield return new SetDoorHinges(Right().Id, DoorSide.Right);
    }
}
