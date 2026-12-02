using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

/// <summary>Whether standards make sense by themselves, without a cabinet.</summary>
public static class StandardsValidator
{
    public const decimal MaxGap = 1000m;
    public const decimal MaxThickness = 100m;
    public const decimal MaxCabinet = 100_000m;
    public const int MaxNameLength = 60;
    public const decimal MaxKerf = 20m;

    public static bool IsValid(WorkshopStandards s) =>
        IsValid(s.Board) && IsValid(s.BackPanel) && IsValid(s.DrawerBoard) && IsValid(s.DrawerBottom) && IsValid(s.Band)
        && s.Materials.All(IsValid) && s.Bands.All(IsValid)
        && IsGap(s.BackMargin) && IsGap(s.ShelfWidthClearance) && IsGap(s.ShelfDepthReduction)
        && IsGap(s.BandAllowance) && IsGap(s.DoorMargin) && IsGap(s.DoorGap) && IsGap(s.PreMilling)
        && s.Joints.IsValid && s.Fittings.IsValid && s.Hinges.IsValid && s.Drawers.IsValid
        && s.SheetLength is > 0m and <= MaxCabinet && s.SheetWidth is > 0m and <= MaxCabinet
        && HasTwoDecimals(s.SheetLength) && HasTwoDecimals(s.SheetWidth)
        && s.Kerf is >= 0m and <= MaxKerf && HasTwoDecimals(s.Kerf)
        && s.SheetTrim >= 0m && HasTwoDecimals(s.SheetTrim) && s.UsableSheetLength > 0m && s.UsableSheetWidth > 0m
        && s.SizeStep is >= 0.01m and <= 10m && s.MaxDimension is > 0m and <= MaxCabinet;

    public static bool IsValid(Material m) => IsName(m.Name) && IsThickness(m.Thickness);

    public static bool IsValid(EdgeBand b) => IsName(b.Name) && IsThickness(b.Thickness);

    public static bool IsThickness(decimal value) => value is > 0m and <= MaxThickness && HasTwoDecimals(value);

    public static bool IsName(string name) =>
        name.Length is > 0 and <= MaxNameLength && name.Trim() == name;

    private static bool IsGap(decimal value) => value is >= 0m and <= MaxGap && HasTwoDecimals(value);

    private static bool HasTwoDecimals(decimal value) => value * 100m % 1m == 0m;
}
