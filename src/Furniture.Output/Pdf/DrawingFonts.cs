namespace Furniture.Output.Pdf;

/// <summary>
/// The fonts of drawings: Arial of Windows, regular and bold. The screen uses the same font, so text has the same width
/// on the screen, on paper and in the PDF file. Arial allows embedding, and it has Latin, Cyrillic and Greek letters.
/// </summary>
public sealed class DrawingFonts
{
    public const string Family = "Arial";

    private static readonly Lazy<DrawingFonts> System = new(() => Load(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)));

    public DrawingFonts(TrueTypeFont regular, TrueTypeFont bold)
    {
        Regular = regular;
        Bold = bold;
    }

    public TrueTypeFont Regular { get; }

    public TrueTypeFont Bold { get; }

    /// <summary>The fonts of this PC.</summary>
    /// <exception cref="FileNotFoundException">Arial is not installed.</exception>
    public static DrawingFonts Windows => System.Value;

    public static DrawingFonts Load(string folder)
    {
        TrueTypeFont Font(string file)
        {
            var path = Path.Combine(folder, file);
            if (!File.Exists(path)) throw new FileNotFoundException($"The font {Family} ({file}) is not installed.", path);
            var font = TrueTypeFont.Load(path);
            if ((font.EmbeddingFlags & 0x000F) == 2)
                throw new InvalidDataException($"The font {Family} ({file}) does not allow embedding in a PDF file.");
            return font;
        }

        return new DrawingFonts(Font("arial.ttf"), Font("arialbd.ttf"));
    }

    public TrueTypeFont Of(bool bold) => bold ? Bold : Regular;

    /// <summary>Width of a text in millimeters, for a font size in millimeters.</summary>
    public decimal Width(string text, decimal size, bool bold = false) => Of(bold).Width(text, size);
}
