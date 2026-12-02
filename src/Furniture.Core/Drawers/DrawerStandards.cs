namespace Furniture.Core.Drawers;

public enum SlideType
{
    None,

    /// <summary>One slide at each side of the box, in the middle of the space between box and board.</summary>
    Side,
}

public enum BoxCorners
{
    /// <summary>Not drilled: joined as the workshop is used to.</summary>
    None,

    /// <summary>Dowels from the sides into the ends of the box front and back, with the dowel measurements of the joints.</summary>
    Dowels,
}

/// <summary>Drawers and slides. The measurements are EXAMPLES, like those of joints. No slide is drilled unless chosen.</summary>
public sealed record DrawerStandards
{
    public SlideType Type { get; init; }

    public BoxCorners Corners { get; init; }

    /// <summary>From the lower and upper edge of the box to the nearest dowel of a corner.</summary>
    public decimal CornerDowelEnd { get; init; } = 30m;

    public decimal CornerDowelMaxSpacing { get; init; } = 150m;

    /// <summary>From the lower edge of the front, or of the opening, to the box.</summary>
    public decimal Below { get; init; } = 15m;

    /// <summary>From the box to the upper edge of the front, or of the opening.</summary>
    public decimal Above { get; init; } = 25m;

    /// <summary>From the front edge of the body to the box of an inner drawer.</summary>
    public decimal InnerSetback { get; init; } = 30m;

    /// <summary>From the lower edge of the box to the groove of the bottom.</summary>
    public decimal GrooveDistance { get; init; } = 10m;

    public decimal GrooveDepth { get; init; } = 8m;

    /// <summary>How much wider the groove is than the bottom is thick.</summary>
    public decimal GrooveExtra { get; init; } = 0.2m;

    /// <summary>How much smaller the bottom is than its grooves, on every side.</summary>
    public decimal BottomClearance { get; init; } = 1m;

    /// <summary>Between the box and the board, on each side.</summary>
    public decimal SlideWidth { get; init; } = 13m;

    /// <summary>From the lower edge of the box to the middle of the slide.</summary>
    public decimal SlideHeight { get; init; } = 37m;

    /// <summary>From the front of the box to the slide.</summary>
    public decimal SlideFront { get; init; } = 3m;

    /// <summary>Room that must stay behind the slide.</summary>
    public decimal SlideBackGap { get; init; } = 5m;

    public decimal SlideMinLength { get; init; } = 250m;

    public decimal SlideLengthStep { get; init; } = 50m;

    public decimal SlideMaxLength { get; init; } = 600m;

    /// <summary>From the front of the slide to its first hole in the board.</summary>
    public decimal SlideFirstHole { get; init; } = 34m;

    /// <summary>From the front of the slide to its first hole in the box.</summary>
    public decimal SlideBoxFirstHole { get; init; } = 45m;

    public decimal SlideHoleSpacing { get; init; } = 224m;

    public decimal SlideHoleDiameter { get; init; } = 3m;

    public decimal SlideHoleDepth { get; init; } = 8m;

    /// <summary>From the ends of the box front to the screws that hold the front.</summary>
    public decimal FrontScrewDistance { get; init; } = 50m;

    /// <summary>The hole through the box front.</summary>
    public decimal FrontScrewDiameter { get; init; } = 4m;

    public decimal FrontPilotDiameter { get; init; } = 2.5m;

    public decimal FrontPilotDepth { get; init; } = 10m;

    /// <summary>Every measurement by name, for the editor, the project file and the command-line tool.</summary>
    public static IReadOnlyList<DrawerField> Fields { get; } =
    [
        new("drawerBelow", false, s => s.Below, (s, v) => s with { Below = v }),
        new("drawerAbove", false, s => s.Above, (s, v) => s with { Above = v }),
        new("drawerInnerSetback", false, s => s.InnerSetback, (s, v) => s with { InnerSetback = v }),
        new("drawerGrooveDistance", true, s => s.GrooveDistance, (s, v) => s with { GrooveDistance = v }),
        new("drawerGrooveDepth", true, s => s.GrooveDepth, (s, v) => s with { GrooveDepth = v }),
        new("drawerGrooveExtra", false, s => s.GrooveExtra, (s, v) => s with { GrooveExtra = v }),
        new("drawerBottomClearance", false, s => s.BottomClearance, (s, v) => s with { BottomClearance = v }),
        new("slideWidth", false, s => s.SlideWidth, (s, v) => s with { SlideWidth = v }),
        new("slideHeight", true, s => s.SlideHeight, (s, v) => s with { SlideHeight = v }),
        new("slideFront", false, s => s.SlideFront, (s, v) => s with { SlideFront = v }),
        new("slideBackGap", false, s => s.SlideBackGap, (s, v) => s with { SlideBackGap = v }),
        new("slideMinLength", true, s => s.SlideMinLength, (s, v) => s with { SlideMinLength = v }),
        new("slideLengthStep", true, s => s.SlideLengthStep, (s, v) => s with { SlideLengthStep = v }),
        new("slideMaxLength", true, s => s.SlideMaxLength, (s, v) => s with { SlideMaxLength = v }),
        new("slideFirstHole", false, s => s.SlideFirstHole, (s, v) => s with { SlideFirstHole = v }),
        new("slideBoxFirstHole", false, s => s.SlideBoxFirstHole, (s, v) => s with { SlideBoxFirstHole = v }),
        new("slideHoleSpacing", true, s => s.SlideHoleSpacing, (s, v) => s with { SlideHoleSpacing = v }),
        new("slideHoleDiameter", true, s => s.SlideHoleDiameter, (s, v) => s with { SlideHoleDiameter = v }),
        new("slideHoleDepth", true, s => s.SlideHoleDepth, (s, v) => s with { SlideHoleDepth = v }),
        new("frontScrewDistance", true, s => s.FrontScrewDistance, (s, v) => s with { FrontScrewDistance = v }),
        new("frontScrewDiameter", true, s => s.FrontScrewDiameter, (s, v) => s with { FrontScrewDiameter = v }),
        new("frontPilotDiameter", true, s => s.FrontPilotDiameter, (s, v) => s with { FrontPilotDiameter = v }),
        new("cornerDowelEnd", true, s => s.CornerDowelEnd, (s, v) => s with { CornerDowelEnd = v }),
        new("cornerDowelMaxSpacing", true, s => s.CornerDowelMaxSpacing, (s, v) => s with { CornerDowelMaxSpacing = v }),
        new("frontPilotDepth", true, s => s.FrontPilotDepth, (s, v) => s with { FrontPilotDepth = v }),
    ];

    public bool IsValid => Fields.All(f => f.Read(this) is var v
        && v is >= 0m and <= 2000m && (v > 0m || !f.IsPositive) && v * 100m % 1m == 0m)
        && SlideMaxLength >= SlideMinLength && SlideLengthStep >= 5m && SlideHoleSpacing >= 10m && CornerDowelMaxSpacing >= 10m && Enum.IsDefined(Type) && Enum.IsDefined(Corners);
}

/// <param name="Name">Stored in project files. Never change it.</param>
/// <param name="IsPositive">Zero is not possible.</param>
/// <param name="Read">Reads the measurement.</param>
/// <param name="Write">Returns standards with another measurement.</param>
public sealed record DrawerField(
    string Name, bool IsPositive, Func<DrawerStandards, decimal> Read, Func<DrawerStandards, decimal, DrawerStandards> Write);
