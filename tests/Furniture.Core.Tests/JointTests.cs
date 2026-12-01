using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Worked out by hand for 800 x 720 x 560, 18 mm board, with the example measurements.</summary>
public class JointTests
{
    private readonly CabinetDocument _document = new(
        new CabinetParameters(800m, 720m, 560m) { Interior = SectionTree.WithShelves(0) }, WorkshopStandards.Default);

    private static JointStandards All(JointType type) => new() { TopBottom = type, Shelf = type, Divider = type };

    private CabinetError? Set(JointStandards joints) =>
        _document.Execute(new SetStandards(_document.Standards with { Joints = joints }));

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private List<PlacedHole> Holes(PartRole role, int index = 0) =>
        Of(role, index).JointHoles.Select(h => OperationGeometry.Place(Of(role, index), h)).ToList();

    private static Point3 P(decimal x, decimal y, decimal z) => new(x, y, z);

    private SectionId Inside => _document.Parameters.Interior.Id;

    private SectionId Child(int index) => ((Split)_document.Parameters.Interior).Children[index].Section.Id;

    [Fact]
    public void Without_a_type_nothing_is_drilled() =>
        Assert.All(_document.Parts, p => Assert.Empty(p.JointHoles));

    // Contact y 0-560: first 37, last 523, 486 between them needs two spaces of 243, so 37, 280, 523.
    [Fact]
    public void Dowels_of_top_and_bottom()
    {
        Assert.Null(Set(All(JointType.Dowel)));
        Assert.Equal(
            [
                new(P(18m, 37m, 9m), Axis.X, false, 12m, 8m, false), new(P(18m, 280m, 9m), Axis.X, false, 12m, 8m, false),
                new(P(18m, 523m, 9m), Axis.X, false, 12m, 8m, false), new(P(18m, 37m, 711m), Axis.X, false, 12m, 8m, false),
                new(P(18m, 280m, 711m), Axis.X, false, 12m, 8m, false), new(P(18m, 523m, 711m), Axis.X, false, 12m, 8m, false),
            ], Holes(PartRole.LeftSide));
        Assert.Equal(
            [
                new(P(18m, 37m, 9m), Axis.X, true, 20m, 8m, false), new(P(18m, 280m, 9m), Axis.X, true, 20m, 8m, false),
                new(P(18m, 523m, 9m), Axis.X, true, 20m, 8m, false), new(P(782m, 37m, 9m), Axis.X, false, 20m, 8m, false),
                new(P(782m, 280m, 9m), Axis.X, false, 20m, 8m, false), new(P(782m, 523m, 9m), Axis.X, false, 20m, 8m, false),
            ], Holes(PartRole.Bottom));
        Assert.Equal(6, Holes(PartRole.RightSide).Count);
        Assert.Empty(Holes(PartRole.Door));
        Assert.Empty(Holes(PartRole.Back));
    }

    [Fact]
    public void Screws_of_the_bottom()
    {
        Assert.Null(Set(new JointStandards { TopBottom = JointType.Confirmat }));
        Assert.Contains(new PlacedHole(P(18m, 37m, 9m), Axis.X, false, 18m, 7m, true), Holes(PartRole.LeftSide));
        Assert.Contains(new PlacedHole(P(18m, 37m, 9m), Axis.X, true, 40m, 5m, false), Holes(PartRole.Bottom));
    }

    [Fact]
    public void Cams_of_top_and_bottom()
    {
        Assert.Null(Set(new JointStandards { TopBottom = JointType.Cam }));
        Assert.Contains(new PlacedHole(P(18m, 37m, 9m), Axis.X, false, 12m, 5m, false), Holes(PartRole.LeftSide));
        Assert.Contains(new PlacedHole(P(18m, 37m, 9m), Axis.X, true, 34m, 8m, false), Holes(PartRole.Bottom));
        Assert.Contains(new PlacedHole(P(52m, 37m, 0m), Axis.Z, true, 13.5m, 15m, false), Holes(PartRole.Bottom)); // below
        Assert.Contains(new PlacedHole(P(748m, 523m, 0m), Axis.Z, true, 13.5m, 15m, false), Holes(PartRole.Bottom));
        Assert.Contains(new PlacedHole(P(52m, 37m, 720m), Axis.Z, false, 13.5m, 15m, false), Holes(PartRole.Top)); // above
        Assert.Equal(12, Holes(PartRole.Bottom).Count); // 3 at each end, 2 holes each
    }

    [Fact]
    public void Cams_of_shelves_are_below_and_of_dividers_at_the_right()
    {
        TwoFixedShelvesAtOneDivider();
        Assert.Null(Set(new JointStandards { Shelf = JointType.Cam, Divider = JointType.Cam }));
        var shelf = Of(PartRole.Shelf).Bounds;
        Assert.All(Holes(PartRole.Shelf).Where(h => h.Diameter == 15m),
            h => Assert.Equal((shelf.Min.Z, true, Axis.Z), (h.Start.Z, h.IsPositive, h.Axis)));
        var divider = Of(PartRole.Divider).Bounds;
        Assert.All(Holes(PartRole.Divider).Where(h => h.Diameter == 15m),
            h => Assert.Equal((divider.Max.X, false, Axis.X), (h.Start.X, h.IsPositive, h.Axis)));
        Assert.Equal((6, 6), (Holes(PartRole.Shelf).Count(h => h.Diameter == 15m), Holes(PartRole.Divider).Count(h => h.Diameter == 15m)));
    }

    [Fact]
    public void Cams_with_dowels()
    {
        Assert.Null(Set(new JointStandards { TopBottom = JointType.CamAndDowel }));
        var dowels = Holes(PartRole.LeftSide).Where(h => h.Diameter == 8m && h.Start.Z == 9m).Select(h => h.Start.Y);
        Assert.Equal([69m, 491m], dowels); // 37 + 32, 523 - 32
        Assert.Equal(3, Holes(PartRole.LeftSide).Count(h => h.Diameter == 5m && h.Start.Z == 9m));
    }

    [Fact]
    public void Fixed_shelves_are_joined_and_loose_ones_are_not()
    {
        Assert.Null(_document.Execute(new SetShelfCount(1)));
        Assert.Null(Set(new JointStandards { Shelf = JointType.Dowel }));
        Assert.Empty(Holes(PartRole.Shelf));
        Assert.Null(_document.Execute(new SetShelfFixed(Of(PartRole.Shelf).Id, true)));
        Assert.Equal(6, Holes(PartRole.Shelf).Count);
        Assert.Contains(new PlacedHole(P(782m, 280m, 360m), Axis.X, true, 12m, 8m, false), Holes(PartRole.RightSide));
    }

    [Fact]
    public void A_loose_shelf_without_clearance_is_still_not_joined()
    {
        Assert.Null(_document.Execute(new SetShelfCount(1)));
        Assert.Null(_document.Execute(new SetStandards(WorkshopStandards.Default with
        {
            ShelfWidthClearance = 0m, ShelfDepthReduction = 0m, Joints = All(JointType.Dowel),
        })));
        Assert.Empty(Holes(PartRole.Shelf));
    }

    [Fact]
    public void A_divider_is_joined_to_top_and_bottom()
    {
        Assert.Null(_document.Execute(new SetDividerCount(Inside, 1)));
        Assert.Null(Set(new JointStandards { Divider = JointType.Dowel }));
        // The divider is at x 391-409.
        Assert.Contains(new PlacedHole(P(400m, 37m, 18m), Axis.Z, false, 12m, 8m, false), Holes(PartRole.Bottom));
        Assert.Contains(new PlacedHole(P(400m, 37m, 18m), Axis.Z, true, 20m, 8m, false), Holes(PartRole.Divider));
        Assert.Contains(new PlacedHole(P(400m, 523m, 702m), Axis.Z, true, 12m, 8m, false), Holes(PartRole.Top));
        Assert.Empty(Holes(PartRole.LeftSide));
    }

    private void TwoFixedShelvesAtOneDivider()
    {
        Assert.Null(_document.Execute(new SetDividerCount(Inside, 1)));
        foreach (var i in new[] { 0, 1 })
        {
            Assert.Null(_document.Execute(new SetShelfCount(1, Child(i))));
            Assert.Null(_document.Execute(new SetShelfFixed(Of(PartRole.Shelf, i).Id, true)));
        }
    }

    [Fact]
    public void Shelves_on_both_sides_of_a_divider_do_not_drill_into_each_other()
    {
        TwoFixedShelvesAtOneDivider();
        Assert.Null(Set(new JointStandards { Shelf = JointType.Dowel }));
        var divider = Holes(PartRole.Divider);
        Assert.Equal([37m, 280m, 523m], divider.Where(h => h.IsPositive == false).Select(h => h.Start.Y)); // right face
        Assert.Equal([53m, 296m, 507m], divider.Where(h => h.IsPositive).Select(h => h.Start.Y));          // left face: moved by 16
    }

    [Fact]
    public void Only_one_of_two_opposite_shelves_is_screwed()
    {
        TwoFixedShelvesAtOneDivider();
        Assert.Null(Set(new JointStandards { Shelf = JointType.Confirmat, OppositeShift = 20m }));
        Assert.Equal([7m, 8m], Holes(PartRole.Divider).Select(h => h.Diameter).Distinct().Order());
        var warnings = JointBuilder.FindWarnings(_document.Parts, CabinetBuilder.LooseShelves(_document.Parameters, _document.Standards), _document.Standards.Joints);
        Assert.Equal([JointWarningKind.DowelsInsteadOfScrews, JointWarningKind.ScrewFirst], warnings.Select(w => w.Kind).Order().ToArray());
        Assert.Equal((PartFace.Low, PartFace.High), (
            warnings.Single(w => w.Kind == JointWarningKind.DowelsInsteadOfScrews).Connection.BoardFace,
            warnings.Single(w => w.Kind == JointWarningKind.ScrewFirst).Connection.BoardFace));
    }

    [Theory]
    [InlineData(JointType.Dowel)]
    [InlineData(JointType.Confirmat)]
    [InlineData(JointType.Cam)]
    [InlineData(JointType.CamAndDowel)]
    public void Opposite_panels_work_with_every_type_and_depth(JointType type)
    {
        TwoFixedShelvesAtOneDivider();
        Assert.Null(Set(All(type)));
        for (var depth = 240m; depth <= 900m; depth += 30m)
        {
            Assert.Null(_document.Execute(new SetDepth(depth)));
            AssertMatching(_document);
        }
    }

    [Fact]
    public void Holes_that_meet_inside_the_board_are_noticed()
    {
        // Without a shift, all three are at the same place on both sides: 13 + 13 mm in 18 mm.
        TwoFixedShelvesAtOneDivider();
        Assert.Equal(CabinetError.JointDoesNotFit, Set(new JointStandards { Shelf = JointType.Dowel, DowelFaceDepth = 13m, OppositeShift = 0m }));
    }

    [Theory]
    [InlineData(560, 300, "37 280 523")]
    [InlineData(560, 500, "37 523")]
    [InlineData(560, 486, "37 523")]
    [InlineData(560, 485, "37 280 523")]
    [InlineData(560, 200, "37 199 361 523")]
    [InlineData(74, 300, "37")]
    [InlineData(60, 300, "30")]
    [InlineData(1000, 300, "37 268.5 500 731.5 963")]
    public void Joints_are_spread_over_the_depth(decimal depth, decimal spacing, string expected)
    {
        Assert.Null(_document.Execute(new SetDoorCount(0)));
        Assert.Null(_document.Execute(new SetDepth(depth)));
        Assert.Null(Set(new JointStandards { TopBottom = JointType.Dowel, MaxSpacing = spacing }));
        Assert.Equal(expected, string.Join(" ", Holes(PartRole.LeftSide).Where(h => h.Start.Z == 9m)
            .Select(h => h.Start.Y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Theory]
    [InlineData(JointType.Dowel)]
    [InlineData(JointType.Confirmat)]
    [InlineData(JointType.Cam)]
    [InlineData(JointType.CamAndDowel)]
    public void Joints_follow_every_change(JointType type)
    {
        Assert.Null(Set(new JointStandards { TopBottom = type }));
        Assert.Null(_document.Execute(new SetWidth(1000m)));
        Assert.Null(_document.Execute(new SetDepth(400m)));
        Assert.Null(_document.Execute(new SetHeight(900m)));
        Assert.Contains(Holes(PartRole.Bottom), h => h.Start == P(982m, 363m, 9m));
        Assert.Contains(Holes(PartRole.RightSide), h => h.Start == P(982m, 363m, 891m));
        AssertMatching(_document);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(19)]
    [InlineData(16.45)]
    [InlineData(25)]
    public void Holes_line_up_for_every_board(double thickness)
    {
        Assert.Null(_document.Execute(new SetDividerCount(Inside, 2)));
        Assert.Null(_document.Execute(new SetStandards(WorkshopStandards.Default with
        {
            Board = new Material("B", (decimal)thickness, true), Joints = All(JointType.Dowel),
        })));
        AssertMatching(_document);
    }

    [Theory]
    [InlineData("dowelFaceDepth", 18.5)]
    [InlineData("dowelDiameter", 19)]
    [InlineData("dowelEdgeDepth", 800)]
    public void A_joint_that_does_not_fit_is_rejected(string field, double value)
    {
        var f = JointStandards.Fields.Single(x => x.Name == field);
        Assert.Equal(CabinetError.JointDoesNotFit, Set(f.Write(new JointStandards { TopBottom = JointType.Dowel }, (decimal)value)));
        Assert.All(_document.Parts, p => Assert.Empty(p.JointHoles));
    }

    [Fact]
    public void A_resize_that_makes_a_joint_impossible_is_rejected()
    {
        Assert.Null(Set(new JointStandards { TopBottom = JointType.Dowel }));
        Assert.Null(_document.Execute(new SetDepth(30m)));
        Assert.Equal(CabinetError.JointDoesNotFit, _document.Execute(new SetWidth(70m))); // 34 wide: 20 + 20 deep
    }

    [Theory]
    [InlineData("jointFront", 0, null)]
    [InlineData("jointFront", -1, CabinetError.StandardInvalid)]
    [InlineData("dowelDiameter", 0, CabinetError.StandardInvalid)]
    [InlineData("jointMaxSpacing", 0, CabinetError.StandardInvalid)]
    [InlineData("camDepth", 1001, CabinetError.StandardInvalid)]
    [InlineData("camDepth", 13.555, CabinetError.StandardInvalid)]
    public void Measurements_are_checked(string field, double value, CabinetError? expected) =>
        Assert.Equal(expected, Set(JointStandards.Fields.Single(f => f.Name == field).Write(new JointStandards(), (decimal)value)));

    [Fact]
    public void Every_field_reads_and_writes_its_own_measurement()
    {
        Assert.Equal(17, JointStandards.Fields.Select(f => f.Name).Distinct().Count());
        foreach (var field in JointStandards.Fields)
        {
            var changed = field.Write(new JointStandards(), 7.25m);
            Assert.Equal(7.25m, field.Read(changed));
            Assert.Equal([field.Name], JointStandards.Fields.Where(f => f.Read(changed) == 7.25m).Select(f => f.Name));
        }
    }

    [Fact]
    public void Joints_can_be_undone_and_keep_ids_and_the_part_list()
    {
        var (parts, rows) = (_document.Parts, PartList.From(_document.Parts, _document.Standards));
        Assert.Null(Set(All(JointType.CamAndDowel)));
        Assert.Equal(parts.Select(p => p.Id), _document.Parts.Select(p => p.Id));
        Assert.Equal(rows, PartList.From(_document.Parts, _document.Standards)); // left and right stay one row
        _document.Undo();
        Assert.Equal(parts, _document.Parts);
    }

    [Fact]
    public void The_same_cabinet_always_gets_the_same_holes()
    {
        Assert.Null(Set(All(JointType.CamAndDowel)));
        var before = _document.Parts;
        Assert.Null(_document.Execute(new SetWidth(900m)));
        Assert.Null(_document.Execute(new SetWidth(800m)));
        Assert.Equal(before, _document.Parts);
        Assert.All(_document.Parts, p => Assert.Equal(p.JointHoles.Count, p.JointHoles.Select(h => h.Id).Distinct().Count()));
    }

    [Theory]
    [InlineData(JointType.Dowel)]
    [InlineData(JointType.Confirmat)]
    [InlineData(JointType.Cam)]
    [InlineData(JointType.CamAndDowel)]
    public void Random_cabinets_always_have_matching_holes(JointType type)
    {
        var random = new Random(4);
        var accepted = 0;
        for (var run = 0; run < 60; run++)
        {
            var document = new CabinetDocument(new(1800m, 2000m, 500m), WorkshopStandards.Default with { Joints = All(type) });
            for (var step = 0; step < 25; step++)
            {
                var layout = SectionLayout.For(document.Parameters, document.Standards);
                var section = layout.Sections[random.Next(layout.Sections.Count)].Section.Id;
                var separator = layout.Separators.Count == 0 ? PartId.New()
                    : layout.Separators[random.Next(layout.Separators.Count)].Separator.Id;
                ICabinetCommand command = random.Next(5) switch
                {
                    0 => new SetShelfCount(random.Next(0, 4), section),
                    1 => new SetDividerCount(section, random.Next(0, 3)),
                    2 => new SetShelfFixed(separator, true),
                    3 => new SetDepth(random.Next(200, 700)),
                    _ => new SetWidth(random.Next(900, 2400)),
                };
                if (document.Execute(command) is not null) continue;

                accepted++;
                AssertMatching(document);
            }
        }

        Assert.True(accepted > 400, $"{accepted}");
    }

    /// <summary>Every hole in a face has a hole in the end of a panel at exactly the same point, and the other way round.</summary>
    private static void AssertMatching(CabinetDocument document)
    {
        var all = document.Parts.SelectMany(p => p.JointHoles.Select(h => (Part: p, Hole: h, Placed: OperationGeometry.Place(p, h)))).ToList();
        var ends = all.Where(h => !OperationGeometry.IsLarge(h.Hole.Face)).ToList();
        var cams = all.Where(h => OperationGeometry.IsLarge(h.Hole.Face) && h.Hole.Diameter == document.Standards.Joints.CamDiameter).ToList();
        var faces = all.Where(h => OperationGeometry.IsLarge(h.Hole.Face) && !cams.Contains(h)).ToList();
        Assert.Equal(ends.Count, faces.Count);
        foreach (var end in ends)
        {
            var partner = Assert.Single(faces, f => f.Placed.Start == end.Placed.Start
                && f.Placed.Axis == end.Placed.Axis && f.Placed.IsPositive != end.Placed.IsPositive);
            Assert.NotEqual(end.Part.Id, partner.Part.Id);
            Assert.Null(OperationGeometry.Check(end.Part, end.Hole));
            Assert.Null(OperationGeometry.Check(partner.Part, partner.Hole));
        }

        // The hole in the end leads exactly to the center of the cam.
        foreach (var cam in cams)
        {
            Assert.Single(ends, e =>
            {
                var axis = e.Placed.Axis;
                var depth = e.Placed.IsPositive ? e.Placed.Depth : -e.Placed.Depth;
                return e.Part.Id == cam.Part.Id
                    && OperationGeometry.At(e.Placed.Start, axis) + depth == OperationGeometry.At(cam.Placed.Start, axis)
                    && e.Placed.Start.Y == cam.Placed.Start.Y;
            });
        }
    }
}
