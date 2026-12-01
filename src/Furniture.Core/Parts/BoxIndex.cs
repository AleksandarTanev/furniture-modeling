namespace Furniture.Core.Parts;

/// <summary>
/// Finds boxes that overlap another one without comparing with all of them. A part can have hundreds of holes.
/// </summary>
public sealed class BoxIndex
{
    private const decimal CellSize = 64m;

    /// <summary>Every box is in all cells that it touches, by depth and height. In those, few boxes are together.</summary>
    private readonly Dictionary<(int, int), List<(Box Box, int Group)>> _cells = [];

    /// <param name="box">The box.</param>
    /// <param name="group">Boxes of the same group do not count as overlapping.</param>
    public void Add(Box box, int group)
    {
        foreach (var cell in CellsOf(box))
        {
            if (!_cells.TryGetValue(cell, out var list)) _cells.Add(cell, list = []);
            list.Add((box, group));
        }
    }

    public bool Overlaps(Box box, int group)
    {
        foreach (var cell in CellsOf(box))
        {
            if (!_cells.TryGetValue(cell, out var list)) continue;
            foreach (var other in list)
                if (other.Group != group && other.Box.Overlaps(box)) return true;
        }

        return false;
    }

    private static IEnumerable<(int, int)> CellsOf(Box box)
    {
        var (y1, y2) = (Cell(box.Min.Y), Cell(box.Max.Y));
        var (z1, z2) = (Cell(box.Min.Z), Cell(box.Max.Z));
        for (var y = y1; y <= y2; y++)
            for (var z = z1; z <= z2; z++)
                yield return (y, z);
    }

    private static int Cell(decimal value) => (int)Math.Floor(value / CellSize);
}
