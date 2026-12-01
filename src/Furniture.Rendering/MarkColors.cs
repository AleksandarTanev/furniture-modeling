using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using System.Windows.Media;

namespace Furniture.Rendering;

/// <summary>The colors of everything that is drawn on and in the parts. The legend uses the same.</summary>
public static class MarkColors
{
    public static Color Band { get; } = Color.FromRgb(230, 140, 20);

    public static Color Grain { get; } = Color.FromRgb(110, 70, 30);

    public static Color Highlight { get; } = Color.FromRgb(255, 0, 200);

    public static Color Of(HolePurpose purpose) => purpose switch
    {
        HolePurpose.Dowel => Color.FromRgb(40, 140, 60),
        HolePurpose.Screw => Color.FromRgb(190, 50, 40),
        HolePurpose.Cam => Color.FromRgb(120, 60, 160),
        HolePurpose.ShelfPin => Color.FromRgb(0, 130, 150),
        HolePurpose.Hinge => Color.FromRgb(140, 140, 0),
        HolePurpose.Slide => Color.FromRgb(50, 70, 170),
        _ => Color.FromRgb(31, 26, 20),
    };

    /// <summary>The color of its holes, but lighter.</summary>
    public static Color Of(HardwareKind kind)
    {
        if (PurposeOf(kind) is not { } purpose) return Color.FromRgb(90, 90, 95);

        var c = Of(purpose);
        return Color.FromRgb(Lighter(c.R), Lighter(c.G), Lighter(c.B));
        static byte Lighter(byte x) => (byte)(x + (255 - x) * 2 / 5);
    }

    /// <summary>What the holes of a fitting are for, or null if it has none.</summary>
    public static HolePurpose? PurposeOf(HardwareKind kind) => kind switch
    {
        HardwareKind.Dowel => HolePurpose.Dowel,
        HardwareKind.Confirmat => HolePurpose.Screw,
        HardwareKind.Cam => HolePurpose.Cam,
        HardwareKind.ShelfPin => HolePurpose.ShelfPin,
        HardwareKind.HingeFull or HardwareKind.HingeHalf or HardwareKind.HingeInset => HolePurpose.Hinge,
        HardwareKind.Slides => HolePurpose.Slide,
        HardwareKind.FrontScrew => HolePurpose.Screw,
        _ => null,
    };
}

/// <summary>What is drawn on the parts.</summary>
public sealed record ViewMarks(IReadOnlySet<HolePurpose> HiddenPurposes, bool ShowBands, bool ShowGrain)
{
    public static ViewMarks Default { get; } = new(new HashSet<HolePurpose>(), true, false);

    public bool Shows(Operation operation) => operation is not Hole hole || !HiddenPurposes.Contains(hole.Purpose);

    public bool Shows(HardwareKind kind) => MarkColors.PurposeOf(kind) is not { } p || !HiddenPurposes.Contains(p);
}
