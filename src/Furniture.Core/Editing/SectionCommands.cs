using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <param name="Count">Number of shelves. Zero joins the rows and keeps the lowest one.</param>
/// <param name="Section">The section to change, or null for the whole inside.</param>
public sealed record SetShelfCount(int Count, SectionId? Section = null) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with
    {
        Interior = SectionTree.SetCount(current.Interior, Section ?? current.Interior.Id, SplitDirection.Rows, Count),
    };
}

/// <param name="Section">The section to change.</param>
/// <param name="Count">Number of dividers. Zero joins the columns and keeps the left one.</param>
public sealed record SetDividerCount(SectionId Section, int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with
    {
        Interior = SectionTree.SetCount(current.Interior, Section, SplitDirection.Columns, Count),
    };
}

/// <param name="Section">A column or row.</param>
/// <param name="Size">Width of a column or height of a row, or null for automatic.</param>
public sealed record SetSectionSize(SectionId Section, decimal? Size) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        current with { Interior = SectionTree.SetSize(current.Interior, Section, Size) };
}

public sealed record SetShelfFixed(PartId Shelf, bool IsFixed) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) =>
        current with { Interior = SectionTree.SetFixed(current.Interior, Shelf, IsFixed) };
}

/// <summary>Removes one shelf or divider and joins the spaces next to it. The other boards stay in place.</summary>
public sealed record RemoveSeparator(PartId Separator) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with
    {
        Interior = SectionTree.Remove(current, Separator, standards),
    };
}
