namespace Furniture.Core.Parts;

/// <summary>
/// Bands on the four edges of a panel. Start and End are the two ends of the length.
/// Front and Back are the long sides: Front is at width 0, Back is at full width.
/// </summary>
public sealed record EdgeBanding(
    EdgeBand? Start = null,
    EdgeBand? End = null,
    EdgeBand? Front = null,
    EdgeBand? Back = null)
{
    public EdgeBand? this[PartEdge edge] => edge switch
    {
        PartEdge.Start => Start,
        PartEdge.End => End,
        PartEdge.Front => Front,
        _ => Back,
    };

    public static EdgeBanding None { get; } = new();

    public static EdgeBanding FrontOnly(EdgeBand band) => new(Front: band);

    public static EdgeBanding All(EdgeBand band) => new(band, band, band, band);
}
