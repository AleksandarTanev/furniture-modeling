namespace Furniture.Core.Fittings;

public enum BackType
{
    /// <summary>Behind the body.</summary>
    Overlay,

    /// <summary>In a rebate at the rear edges of the body.</summary>
    Rebate,

    /// <summary>In a groove in the body.</summary>
    Groove,
}

public enum PinMode
{
    None,

    /// <summary>Holes for every loose shelf, at its exact height, and a few above and below.</summary>
    Around,

    /// <summary>Full rows on the grid of the cabinet. Shelves sit at the nearest hole.</summary>
    Row,
}

public enum BaseType
{
    None,
    Legs,
    LegsAndPlinth,

    /// <summary>The sides are longer and reach the floor, with a plinth between them.</summary>
    SidesToFloor,
}

/// <summary>Back panel, shelf pins and what is below the cabinet. The measurements are EXAMPLES, like those of joints.</summary>
public sealed record FittingStandards
{
    public BackType Back { get; init; }

    public PinMode Pins { get; init; }

    public BaseType Base { get; init; }

    /// <summary>How deep the rebate or groove goes into the board.</summary>
    public decimal BackDepth { get; init; } = 8m;

    /// <summary>How much smaller the back is than its rebate or groove, on every side.</summary>
    public decimal BackClearance { get; init; } = 1m;

    /// <summary>From the rear edge to the groove.</summary>
    public decimal BackGrooveDistance { get; init; } = 10m;

    public decimal BackGrooveWidth { get; init; } = 4m;

    public decimal PinDiameter { get; init; } = 5m;

    public decimal PinDepth { get; init; } = 10m;

    /// <summary>From the front edge of the body to the front row.</summary>
    public decimal PinFront { get; init; } = 37m;

    /// <summary>From the rear end of the shelves to the rear row.</summary>
    public decimal PinBack { get; init; } = 37m;

    public decimal PinSpacing { get; init; } = 32m;

    /// <summary>From the center of the hole to the lower face of the shelf.</summary>
    public decimal PinOffset { get; init; } = 2.5m;

    /// <summary>Additional holes are at least this far from the boards above and below.</summary>
    public decimal PinEndDistance { get; init; } = 60m;

    /// <summary>Number of additional holes above, and as many below.</summary>
    public decimal PinExtra { get; init; } = 2m;

    /// <summary>Height of the grid of full rows, from the lower edge of the body.</summary>
    public decimal PinRowStart { get; init; } = 64m;

    public decimal BaseHeight { get; init; } = 100m;

    /// <summary>From the front edge of the body to the plinth.</summary>
    public decimal PlinthSetback { get; init; } = 50m;

    /// <summary>From the floor to the plinth.</summary>
    public decimal PlinthGap { get; init; }

    /// <summary>From the edges of the body to the center of a leg.</summary>
    public decimal LegInset { get; init; } = 50m;

    public decimal LegMaxSpacing { get; init; } = 800m;

    public decimal LegDiameter { get; init; } = 30m;

    public bool HasPlinth => Base is BaseType.LegsAndPlinth or BaseType.SidesToFloor;

    /// <summary>Every measurement by name, for the editor, the project file and the command-line tool.</summary>
    public static IReadOnlyList<FittingField> Fields { get; } =
    [
        new("backDepth", true, s => s.BackDepth, (s, v) => s with { BackDepth = v }),
        new("backClearance", false, s => s.BackClearance, (s, v) => s with { BackClearance = v }),
        new("backGrooveDistance", true, s => s.BackGrooveDistance, (s, v) => s with { BackGrooveDistance = v }),
        new("backGrooveWidth", true, s => s.BackGrooveWidth, (s, v) => s with { BackGrooveWidth = v }),
        new("pinDiameter", true, s => s.PinDiameter, (s, v) => s with { PinDiameter = v }),
        new("pinDepth", true, s => s.PinDepth, (s, v) => s with { PinDepth = v }),
        new("pinFront", false, s => s.PinFront, (s, v) => s with { PinFront = v }),
        new("pinBack", false, s => s.PinBack, (s, v) => s with { PinBack = v }),
        new("pinSpacing", true, s => s.PinSpacing, (s, v) => s with { PinSpacing = v }),
        new("pinOffset", false, s => s.PinOffset, (s, v) => s with { PinOffset = v }),
        new("pinEndDistance", false, s => s.PinEndDistance, (s, v) => s with { PinEndDistance = v }),
        new("pinExtra", false, s => s.PinExtra, (s, v) => s with { PinExtra = v }),
        new("pinRowStart", false, s => s.PinRowStart, (s, v) => s with { PinRowStart = v }),
        new("baseHeight", true, s => s.BaseHeight, (s, v) => s with { BaseHeight = v }),
        new("plinthSetback", false, s => s.PlinthSetback, (s, v) => s with { PlinthSetback = v }),
        new("plinthGap", false, s => s.PlinthGap, (s, v) => s with { PlinthGap = v }),
        new("legInset", false, s => s.LegInset, (s, v) => s with { LegInset = v }),
        new("legMaxSpacing", true, s => s.LegMaxSpacing, (s, v) => s with { LegMaxSpacing = v }),
        new("legDiameter", true, s => s.LegDiameter, (s, v) => s with { LegDiameter = v }),
    ];

    public bool IsValid => Fields.All(f => f.Read(this) is var v
        && v is >= 0m and <= 1000m && (v > 0m || !f.IsPositive) && v * 100m % 1m == 0m)
        && PinExtra % 1m == 0m && PinExtra <= 20m && PinSpacing >= 5m && LegMaxSpacing >= 100m
        && Enum.IsDefined(Back) && Enum.IsDefined(Pins) && Enum.IsDefined(Base);
}

/// <param name="Name">Stored in project files. Never change it.</param>
/// <param name="IsPositive">Zero is not possible.</param>
/// <param name="Read">Reads the measurement.</param>
/// <param name="Write">Returns standards with another measurement.</param>
public sealed record FittingField(
    string Name, bool IsPositive, Func<FittingStandards, decimal> Read, Func<FittingStandards, decimal, FittingStandards> Write);
