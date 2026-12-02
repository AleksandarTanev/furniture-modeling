namespace Furniture.Output.Drawings;

/// <summary>A color with red, green and blue from 0 to 255.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Black { get; } = new(0, 0, 0);

    public static Rgb Gray(byte level) => new(level, level, level);
}

/// <param name="Width">Line width in millimeters on paper.</param>
/// <param name="Dashed">Dashes for hidden lines.</param>
public readonly record struct Pen(decimal Width, Rgb Color, bool Dashed = false)
{
    public static Pen Thin { get; } = new(0.18m, Rgb.Black);

    public static Pen Normal { get; } = new(0.35m, Rgb.Black);
}

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Something drawn on a page. Positions are millimeters from the top left corner of the paper.</summary>
public abstract record Shape;

public sealed record LineShape(decimal X1, decimal Y1, decimal X2, decimal Y2, Pen Pen) : Shape;

/// <param name="Pen">The outline, or null for none.</param>
/// <param name="Fill">The fill, or null for none.</param>
public sealed record RectShape(decimal X, decimal Y, decimal Width, decimal Height, Pen? Pen, Rgb? Fill = null) : Shape;

public sealed record CircleShape(decimal X, decimal Y, decimal Radius, Pen? Pen, Rgb? Fill = null) : Shape;

/// <summary>A line of text.</summary>
/// <param name="X">Where the text starts, is centered or ends, depending on the alignment.</param>
/// <param name="Y">The base line.</param>
/// <param name="Size">Font size in millimeters (the em).</param>
/// <param name="Upward">
/// Turned to read from bottom to top. X is then the base line, the letters stand to the left of it, and the alignment
/// is along Y: the text starts at Y and goes up, is centered on Y, or ends at Y.
/// </param>
public sealed record TextShape(
    decimal X, decimal Y, string Text, decimal Size, bool Bold = false, TextAlign Align = TextAlign.Left,
    bool Upward = false, Rgb Color = default) : Shape;

/// <summary>A page. Sizes in millimeters.</summary>
public sealed record DrawingPage(decimal Width, decimal Height, IReadOnlyList<Shape> Shapes);

/// <summary>Paper sizes, landscape.</summary>
public enum PaperSize
{
    A4,
    A3,
}

public static class Paper
{
    public static (decimal Width, decimal Height) Of(PaperSize size) => size switch
    {
        PaperSize.A3 => (420m, 297m),
        _ => (297m, 210m),
    };
}
