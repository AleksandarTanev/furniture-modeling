namespace Furniture.Core.Joints;

public enum JointType
{
    None,
    Dowel,
    Confirmat,
    Cam,
    CamAndDowel,
}

/// <summary>
/// How panels are joined. The measurements are EXAMPLES until the workshop has entered its own, and must be checked
/// against the fittings. Therefore no joint is made unless a type is chosen.
/// </summary>
public sealed record JointStandards
{
    /// <summary>Top and bottom to the sides.</summary>
    public JointType TopBottom { get; init; }

    /// <summary>Fixed shelves to sides and dividers.</summary>
    public JointType Shelf { get; init; }

    /// <summary>Dividers to top, bottom and shelves.</summary>
    public JointType Divider { get; init; }

    /// <summary>From the front edge to the first joint.</summary>
    public decimal Front { get; init; } = 37m;

    /// <summary>From the rear edge to the last joint.</summary>
    public decimal Back { get; init; } = 37m;

    public decimal MaxSpacing { get; init; } = 300m;

    /// <summary>How far joints are moved when there is a panel on the other side of the board.</summary>
    public decimal OppositeShift { get; init; } = 16m;

    public decimal DowelDiameter { get; init; } = 8m;

    public decimal DowelFaceDepth { get; init; } = 12m;

    public decimal DowelEdgeDepth { get; init; } = 20m;

    /// <summary>The hole through the board that the screw is put into.</summary>
    public decimal ConfirmatFaceDiameter { get; init; } = 7m;

    public decimal ConfirmatEdgeDiameter { get; init; } = 5m;

    public decimal ConfirmatEdgeDepth { get; init; } = 40m;

    /// <summary>The large hole for the cam, in the large face of the panel that ends at the joint.</summary>
    public decimal CamDiameter { get; init; } = 15m;

    public decimal CamDepth { get; init; } = 13.5m;

    /// <summary>From the end of the panel to the center of the cam.</summary>
    public decimal CamDistance { get; init; } = 34m;

    /// <summary>The hole in the end of the panel, up to the center of the cam.</summary>
    public decimal CamEdgeDiameter { get; init; } = 8m;

    /// <summary>The hole for the bolt, in the large face of the other board.</summary>
    public decimal CamBoltDiameter { get; init; } = 5m;

    public decimal CamBoltDepth { get; init; } = 12m;

    /// <summary>From a cam to the dowel next to it.</summary>
    public decimal CamDowelOffset { get; init; } = 32m;

    /// <summary>Every measurement by name, for the editor, the project file and the command-line tool.</summary>
    public static IReadOnlyList<JointField> Fields { get; } =
    [
        new("jointFront", false, s => s.Front, (s, v) => s with { Front = v }),
        new("jointBack", false, s => s.Back, (s, v) => s with { Back = v }),
        new("jointMaxSpacing", true, s => s.MaxSpacing, (s, v) => s with { MaxSpacing = v }),
        new("jointOppositeShift", false, s => s.OppositeShift, (s, v) => s with { OppositeShift = v }),
        new("dowelDiameter", true, s => s.DowelDiameter, (s, v) => s with { DowelDiameter = v }),
        new("dowelFaceDepth", true, s => s.DowelFaceDepth, (s, v) => s with { DowelFaceDepth = v }),
        new("dowelEdgeDepth", true, s => s.DowelEdgeDepth, (s, v) => s with { DowelEdgeDepth = v }),
        new("confirmatFaceDiameter", true, s => s.ConfirmatFaceDiameter, (s, v) => s with { ConfirmatFaceDiameter = v }),
        new("confirmatEdgeDiameter", true, s => s.ConfirmatEdgeDiameter, (s, v) => s with { ConfirmatEdgeDiameter = v }),
        new("confirmatEdgeDepth", true, s => s.ConfirmatEdgeDepth, (s, v) => s with { ConfirmatEdgeDepth = v }),
        new("camDiameter", true, s => s.CamDiameter, (s, v) => s with { CamDiameter = v }),
        new("camDepth", true, s => s.CamDepth, (s, v) => s with { CamDepth = v }),
        new("camDistance", true, s => s.CamDistance, (s, v) => s with { CamDistance = v }),
        new("camEdgeDiameter", true, s => s.CamEdgeDiameter, (s, v) => s with { CamEdgeDiameter = v }),
        new("camBoltDiameter", true, s => s.CamBoltDiameter, (s, v) => s with { CamBoltDiameter = v }),
        new("camBoltDepth", true, s => s.CamBoltDepth, (s, v) => s with { CamBoltDepth = v }),
        new("camDowelOffset", true, s => s.CamDowelOffset, (s, v) => s with { CamDowelOffset = v }),
    ];

    public bool IsValid => Fields.All(f => f.Read(this) is var v
        && v is >= 0m and <= 1000m && (v > 0m || !f.IsPositive) && v * 100m % 1m == 0m)
        && Enum.IsDefined(TopBottom) && Enum.IsDefined(Shelf) && Enum.IsDefined(Divider);
}

/// <param name="Name">Stored in project files. Never change it.</param>
/// <param name="IsPositive">Zero is not possible.</param>
/// <param name="Read">Reads the measurement.</param>
/// <param name="Write">Returns standards with another measurement.</param>
public sealed record JointField(
    string Name, bool IsPositive, Func<JointStandards, decimal> Read, Func<JointStandards, decimal, JointStandards> Write);
