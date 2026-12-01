namespace Furniture.Core.Parts;

public static class CutSizeCalculator
{
    /// <param name="preMilling">Material the banding machine removes from each banded edge.</param>
    public static PanelSize Calculate(PanelSize finished, EdgeBanding banding, decimal preMilling)
    {
        decimal Reduction(EdgeBand? band) => band is null ? 0m : band.Thickness - preMilling;

        return new PanelSize(
            finished.Length - Reduction(banding.Start) - Reduction(banding.End),
            finished.Width - Reduction(banding.Front) - Reduction(banding.Back));
    }
}
