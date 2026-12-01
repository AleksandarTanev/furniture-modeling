using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Expected values come from section 5.2 and 5.3 of the design document.</summary>
public class CutSizeTests
{
    private static readonly EdgeBand Band = new("1 mm", 1m);

    [Fact]
    public void Without_bands_the_cut_size_is_the_finished_size() =>
        Assert.Equal(new PanelSize(796m, 716m),
            CutSizeCalculator.Calculate(new(796m, 716m), EdgeBanding.None, 0.5m));

    [Fact]
    public void Front_band_reduces_the_width() =>
        Assert.Equal(new PanelSize(720m, 559m),
            CutSizeCalculator.Calculate(new(720m, 560m), EdgeBanding.FrontOnly(Band), 0m));

    [Fact]
    public void Bands_on_all_edges_reduce_both_sizes() =>
        Assert.Equal(new PanelSize(714m, 394.5m),
            CutSizeCalculator.Calculate(new(716m, 396.5m), EdgeBanding.All(Band), 0m));

    [Fact]
    public void Pre_milling_is_added_back_for_each_banded_edge() =>
        Assert.Equal(new PanelSize(715m, 395.5m),
            CutSizeCalculator.Calculate(new(716m, 396.5m), EdgeBanding.All(Band), 0.5m));

    [Fact]
    public void End_bands_of_different_thickness_reduce_the_length() =>
        Assert.Equal(new PanelSize(97.6m, 50m),
            CutSizeCalculator.Calculate(new(100m, 50m),
                new EdgeBanding(Start: new("2 mm", 2m), End: new("0.4 mm", 0.4m)), 0m));
}
