using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

/// <summary>Construction rules of the workshop. All sizes in millimeters.</summary>
public sealed record WorkshopStandards
{
    public required Material Board { get; init; }
    public required Material BackPanel { get; init; }
    public required EdgeBand Band { get; init; }

    /// <summary>How much smaller the back is than the body, on every side.</summary>
    public required decimal BackMargin { get; init; }

    /// <summary>How much narrower a shelf is than the opening, in total.</summary>
    public required decimal ShelfWidthClearance { get; init; }

    /// <summary>How much shallower a shelf is than the body.</summary>
    public required decimal ShelfDepthReduction { get; init; }

    /// <summary>Distance from the doors to the outside of the body, on every side.</summary>
    public required decimal DoorMargin { get; init; }

    /// <summary>Distance between two doors.</summary>
    public required decimal DoorGap { get; init; }

    /// <summary>Material the banding machine removes from each banded edge.</summary>
    public required decimal PreMilling { get; init; }

    /// <summary>Smallest size difference the workshop works with. Calculated sizes round down to it.</summary>
    public required decimal SizeStep { get; init; }

    /// <summary>Largest accepted width, height or depth.</summary>
    public required decimal MaxDimension { get; init; }

    /// <summary>Materials to choose from for single parts. Examples until the libraries of step 1.7.</summary>
    public ValueList<Material> Materials { get; init; } = new(
    [
        new Material("Board 18", 18m, HasGrain: true),
        new Material("Back 3", 3m, HasGrain: false),
        new Material("White 18", 18m, HasGrain: false),
        new Material("Oak 18", 18m, HasGrain: true),
        new Material("White 3", 3m, HasGrain: false),
    ]);

    /// <summary>Bands to choose from for single edges. Examples until the libraries of step 1.7.</summary>
    public ValueList<EdgeBand> Bands { get; init; } = new(
        [new EdgeBand("Band 1", 1m), new EdgeBand("Band 0.4", 0.4m), new EdgeBand("Band 2", 2m)]);

    /// <summary>How panels are joined. No joints unless the workshop has chosen them.</summary>
    public JointStandards Joints { get; init; } = new();

    /// <summary>Back panel, shelf pins and what is below the cabinet.</summary>
    public FittingStandards Fittings { get; init; } = new();

    /// <summary>Inset doors and hinges. No hinges unless the workshop has chosen them.</summary>
    public HingeStandards Hinges { get; init; } = new();

    /// <summary>Added to the band of every edge in the totals, for what is trimmed off.</summary>
    public decimal BandAllowance { get; init; }

    /// <summary>Length of the sheets that parts are cut from. The grain runs along it.</summary>
    public decimal SheetLength { get; init; } = 2800m;

    /// <summary>Width of the sheets that parts are cut from.</summary>
    public decimal SheetWidth { get; init; } = 2070m;

    /// <summary>Width of the saw cut. Example until the workshop gives its own.</summary>
    public decimal Kerf { get; init; } = 4m;

    /// <summary>What is cut off every edge of a sheet before parts are cut from it. Example until the workshop gives its own.</summary>
    public decimal SheetTrim { get; init; } = 10m;

    /// <summary>The length of a sheet that parts can be cut from: without the trim at both ends.</summary>
    public decimal UsableSheetLength => SheetLength - 2 * SheetTrim;

    /// <summary>The width of a sheet that parts can be cut from: without the trim at both sides.</summary>
    public decimal UsableSheetWidth => SheetWidth - 2 * SheetTrim;

    /// <summary>The boxes of drawers.</summary>
    public Material DrawerBoard { get; init; } = new("Drawer 16", 16m, HasGrain: false);

    /// <summary>The bottoms of drawers.</summary>
    public Material DrawerBottom { get; init; } = new("Drawer bottom 8", 8m, HasGrain: false);

    /// <summary>Drawers and slides. No slides unless the workshop has chosen them.</summary>
    public DrawerStandards Drawers { get; init; } = new();

    /// <summary>The rules of section 5.3 of the design document.</summary>
    public static WorkshopStandards Default { get; } = new()
    {
        Board = new Material("Board 18", 18m, HasGrain: true),
        BackPanel = new Material("Back 3", 3m, HasGrain: false),
        Band = new EdgeBand("Band 1", 1m),
        BackMargin = 2m,
        ShelfWidthClearance = 2m,
        ShelfDepthReduction = 20m,
        DoorMargin = 2m,
        DoorGap = 3m,
        PreMilling = 0m,
        SizeStep = 0.1m,
        MaxDimension = 5000m,
    };
}
