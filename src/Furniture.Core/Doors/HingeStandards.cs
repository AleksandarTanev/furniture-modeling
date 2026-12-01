namespace Furniture.Core.Doors;

public enum HingeType
{
    None,

    /// <summary>A cup in the door and a plate on the board.</summary>
    Cup,
}

/// <summary>
/// Inset doors and hinges. The measurements are EXAMPLES, like those of joints. No hinge is drilled unless chosen.
/// </summary>
public sealed record HingeStandards
{
    public HingeType Type { get; init; }

    /// <summary>Between an inset door and the boards around it.</summary>
    public decimal InsetGap { get; init; } = 2m;

    public decimal CupDiameter { get; init; } = 35m;

    public decimal CupDepth { get; init; } = 12.5m;

    /// <summary>From the edge of the door to the edge of the cup.</summary>
    public decimal CupDistance { get; init; } = 5m;

    /// <summary>The two holes next to the cup.</summary>
    public decimal ScrewDiameter { get; init; } = 8m;

    public decimal ScrewDepth { get; init; } = 11m;

    /// <summary>Between the two holes, along the edge of the door.</summary>
    public decimal ScrewSpacing { get; init; } = 45m;

    /// <summary>How much farther from the edge of the door than the center of the cup.</summary>
    public decimal ScrewOffset { get; init; } = 9.5m;

    /// <summary>The two holes of the plate, in the board.</summary>
    public decimal PlateDiameter { get; init; } = 5m;

    public decimal PlateDepth { get; init; } = 12m;

    /// <summary>From the front edge of the board. With inset doors, from the rear of the door.</summary>
    public decimal PlateFront { get; init; } = 37m;

    public decimal PlateSpacing { get; init; } = 32m;

    /// <summary>From the lower and upper edge of the door to the center of a hinge.</summary>
    public decimal End { get; init; } = 100m;

    public decimal MaxSpacing { get; init; } = 700m;

    /// <summary>A shelf closer than this to the center of a hinge is reported.</summary>
    public decimal Clearance { get; init; } = 35m;

    /// <summary>Every measurement by name, for the editor, the project file and the command-line tool.</summary>
    public static IReadOnlyList<HingeField> Fields { get; } =
    [
        new("doorInsetGap", false, s => s.InsetGap, (s, v) => s with { InsetGap = v }),
        new("hingeCupDiameter", true, s => s.CupDiameter, (s, v) => s with { CupDiameter = v }),
        new("hingeCupDepth", true, s => s.CupDepth, (s, v) => s with { CupDepth = v }),
        new("hingeCupDistance", false, s => s.CupDistance, (s, v) => s with { CupDistance = v }),
        new("hingeScrewDiameter", true, s => s.ScrewDiameter, (s, v) => s with { ScrewDiameter = v }),
        new("hingeScrewDepth", true, s => s.ScrewDepth, (s, v) => s with { ScrewDepth = v }),
        new("hingeScrewSpacing", true, s => s.ScrewSpacing, (s, v) => s with { ScrewSpacing = v }),
        new("hingeScrewOffset", false, s => s.ScrewOffset, (s, v) => s with { ScrewOffset = v }),
        new("hingePlateDiameter", true, s => s.PlateDiameter, (s, v) => s with { PlateDiameter = v }),
        new("hingePlateDepth", true, s => s.PlateDepth, (s, v) => s with { PlateDepth = v }),
        new("hingePlateFront", false, s => s.PlateFront, (s, v) => s with { PlateFront = v }),
        new("hingePlateSpacing", true, s => s.PlateSpacing, (s, v) => s with { PlateSpacing = v }),
        new("hingeEnd", true, s => s.End, (s, v) => s with { End = v }),
        new("hingeMaxSpacing", true, s => s.MaxSpacing, (s, v) => s with { MaxSpacing = v }),
        new("hingeClearance", false, s => s.Clearance, (s, v) => s with { Clearance = v }),
    ];

    public bool IsValid => Fields.All(f => f.Read(this) is var v
        && v is >= 0m and <= 1000m && (v > 0m || !f.IsPositive) && v * 100m % 1m == 0m)
        && MaxSpacing >= 50m && Enum.IsDefined(Type);
}

/// <param name="Name">Stored in project files. Never change it.</param>
/// <param name="IsPositive">Zero is not possible.</param>
/// <param name="Read">Reads the measurement.</param>
/// <param name="Write">Returns standards with another measurement.</param>
public sealed record HingeField(
    string Name, bool IsPositive, Func<HingeStandards, decimal> Read, Func<HingeStandards, decimal, HingeStandards> Write);
