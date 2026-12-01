using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

public class BoxIndexTests
{
    [Fact]
    public void Finds_exactly_what_a_comparison_with_every_box_finds()
    {
        var random = new Random(6);
        decimal Next(int max) => random.Next(-max, max) / 4m;
        for (var run = 0; run < 100; run++)
        {
            var index = new BoxIndex();
            var boxes = new List<(Box Box, int Group)>();
            for (var i = 0; i < 120; i++)
            {
                var min = new Point3(Next(100), Next(1200), Next(1200));
                var size = random.Next(10) == 0 ? 2000 : 60;
                var box = new Box(min, new(min.X + random.Next(1, 60) / 4m, min.Y + random.Next(1, size) / 4m, min.Z + random.Next(1, size) / 4m));
                var group = random.Next(40);
                Assert.Equal(boxes.Any(b => b.Group != group && b.Box.Overlaps(box)), index.Overlaps(box, group));
                index.Add(box, group);
                boxes.Add((box, group));
            }
        }
    }
}
