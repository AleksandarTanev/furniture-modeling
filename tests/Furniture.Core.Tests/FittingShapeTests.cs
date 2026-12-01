using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Worked out by hand for 800 x 720 x 560, 18 mm board, with the example measurements.</summary>
public class FittingShapeTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private IReadOnlyList<FittingShape> Shapes =>
        FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards);

    private void SetTopBottom(JointType type) => SetJoints(new() { TopBottom = type });

    private void SetJoints(JointStandards joints) =>
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Joints = joints })));

    private void Set(FittingStandards fittings) =>
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = fittings })));

    private List<FittingShape> Between(PartRole a, PartRole b) =>
        Shapes.Where(s => s.Parts.Contains(Of(a).Id) && s.Parts.Contains(Of(b).Id)).ToList();

    private static Cylinder X(decimal x, decimal y, decimal z, decimal length, decimal diameter) =>
        new(new(x, y, z), Axis.X, length, diameter);

    [Fact]
    public void Nothing_is_shown_without_fittings() => Assert.Empty(Shapes);

    [Fact]
    public void A_dowel_fills_both_holes()
    {
        SetTopBottom(JointType.Dowel);
        Assert.Equal([X(6m, 37m, 9m, 32m, 8m), X(6m, 280m, 9m, 32m, 8m), X(6m, 523m, 9m, 32m, 8m)],
            Between(PartRole.Bottom, PartRole.LeftSide).Select(s => Assert.Single(s.Cylinders)));

        // The right end of the bottom is at 782: 20 to the left, 12 to the right.
        Assert.Equal(X(762m, 37m, 9m, 32m, 8m), Between(PartRole.Bottom, PartRole.RightSide)[0].Cylinders[0]);
        Assert.Equal(X(6m, 37m, 711m, 32m, 8m), Between(PartRole.Top, PartRole.LeftSide)[0].Cylinders[0]);
    }

    [Fact]
    public void A_screw_goes_through_the_board_and_into_the_end()
    {
        SetTopBottom(JointType.Confirmat);
        Assert.Equal([X(0m, 37m, 9m, 18m, 7m), X(18m, 37m, 9m, 40m, 5m)],
            Between(PartRole.Bottom, PartRole.LeftSide)[0].Cylinders);
        Assert.Equal([X(782m, 37m, 9m, 18m, 7m), X(742m, 37m, 9m, 40m, 5m)],
            Between(PartRole.Bottom, PartRole.RightSide)[0].Cylinders);
    }

    [Fact]
    public void A_cam_has_a_bolt_up_to_its_center()
    {
        SetTopBottom(JointType.Cam);
        Assert.Equal([X(6m, 37m, 9m, 46m, 5m), new Cylinder(new(52m, 37m, 0m), Axis.Z, 13.5m, 15m)],
            Between(PartRole.Bottom, PartRole.LeftSide)[0].Cylinders);

        // The top has its cams above: 720 - 13.5 = 706.5. At the right: 782 - 34 = 748, and to 782 + 12.
        Assert.Equal([X(748m, 37m, 711m, 46m, 5m), new Cylinder(new(748m, 37m, 706.5m), Axis.Z, 13.5m, 15m)],
            Between(PartRole.Top, PartRole.RightSide)[0].Cylinders);
    }

    [Fact]
    public void Dowels_are_next_to_the_first_and_the_last_cam()
    {
        SetTopBottom(JointType.CamAndDowel);
        Assert.Equal([69m, 491m], Between(PartRole.Bottom, PartRole.LeftSide)
            .Where(s => s.Kind == HardwareKind.Dowel).Select(s => s.Cylinders[0].From.Y));
    }

    [Fact]
    public void A_shelf_rests_on_four_pins()
    {
        // The shelf is at 351. 351 - 2.5 = 348.5. 10 in the board and 10 under the shelf.
        Set(new() { Pins = PinMode.Around });
        Assert.Equal([X(8m, 37m, 348.5m, 20m, 5m), X(8m, 523m, 348.5m, 20m, 5m),
                X(772m, 37m, 348.5m, 20m, 5m), X(772m, 523m, 348.5m, 20m, 5m)],
            Shapes.Select(s => Assert.Single(s.Cylinders)));
        Assert.Contains(Of(PartRole.Shelf).Id, Shapes[0].Parts);
        Assert.Contains(Of(PartRole.LeftSide).Id, Shapes[0].Parts);
    }

    [Fact]
    public void With_full_rows_the_pins_are_in_the_nearest_hole()
    {
        // Grid: 64 + n * 32. The nearest to 348.5 is 352.
        Set(new() { Pins = PinMode.Row });
        Assert.Equal(4, Shapes.Count);
        Assert.All(Shapes, s => Assert.Equal(352m, s.Cylinders[0].From.Z));
    }

    [Fact]
    public void With_full_rows_the_hole_a_shelf_rests_on_is_never_left_out()
    {
        // Left of the divider is a fixed shelf in the middle (351 to 369), so its dowels are at 360, 37 from the front
        // and 12 deep. The grid is moved so that the loose shelf at the right rests on 72 + 9 * 32 = 360, and the pin
        // is 10 deep: together more than the 18 of the divider.
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        foreach (var child in ((Split)_document.Parameters.Interior).Children.ToList())
            Assert.Null(_document.Execute(new SetShelfCount(1, child.Section.Id)));
        var left = (Split)((Split)_document.Parameters.Interior).Children[0].Section;
        Assert.Null(_document.Execute(new SetDividerCount(left.Children[1].Section.Id, 1)));
        SetJoints(new() { Shelf = JointType.Dowel });
        Assert.Equal(CabinetError.PinsDoNotFit, _document.Execute(new SetStandards(_document.Standards with
        {
            Fittings = new() { Pins = PinMode.Row, PinRowStart = 72m },
        })));

        // On the normal grid the nearest hole is 352, which is free.
        Set(new() { Pins = PinMode.Row });
        Assert.Equal(4, Shapes.Count(x => x.Kind == HardwareKind.ShelfPin));
    }

    [Fact]
    public void A_hole_that_is_also_an_additional_one_of_another_shelf_is_never_left_out()
    {
        // As above, the dowels of the fixed shelf are at 360. The upper shelf at the right is at 362.5, so it rests on
        // 360. The lower one is 32 below (14 and 18), so an additional hole of it is at the same place.
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        var columns = (Split)_document.Parameters.Interior;
        Assert.Null(_document.Execute(new SetShelfCount(1, columns.Children[0].Section.Id)));
        Assert.Null(_document.Execute(new SetShelfCount(2, columns.Children[1].Section.Id)));
        Split Column(int i) => (Split)((Split)_document.Parameters.Interior).Children[i].Section;
        Assert.Null(_document.Execute(new SetDividerCount(Column(0).Children[1].Section.Id, 1)));
        Assert.Null(_document.Execute(new SetSectionSize(Column(1).Children[0].Section.Id, 312.5m)));
        Assert.Null(_document.Execute(new SetSectionSize(Column(1).Children[1].Section.Id, 14m)));
        Assert.Equal([330.5m, 362.5m], _document.Parts.Where(p => p.Kind == PartKind.Shelf && p.Bounds.Min.X > 400m)
            .Select(p => p.Bounds.Min.Z).Order());
        SetJoints(new() { Shelf = JointType.Dowel });
        Assert.Equal(CabinetError.PinsDoNotFit, _document.Execute(new SetStandards(_document.Standards with
        {
            Fittings = new() { Pins = PinMode.Around, PinEndDistance = 0m },
        })));
    }

    [Fact]
    public void Legs_reach_the_floor()
    {
        Set(new() { Base = BaseType.Legs });
        Assert.Equal([(50m, 50m), (50m, 510m), (750m, 50m), (750m, 510m)],
            Shapes.Select(s => (s.Cylinders[0].From.X, s.Cylinders[0].From.Y)));
        Assert.All(Shapes, s => Assert.Equal((-100m, 0m), (s.Cylinders[0].From.Z, s.Cylinders[0].To.Z)));
        Set(new() { Base = BaseType.SidesToFloor });
        Assert.Empty(Shapes);
    }

    [Theory]
    [InlineData(JointType.Dowel)]
    [InlineData(JointType.Confirmat)]
    [InlineData(JointType.Cam)]
    [InlineData(JointType.CamAndDowel)]
    public void As_many_are_shown_as_are_counted(JointType type)
    {
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        foreach (var child in ((Split)_document.Parameters.Interior).Children.ToList())
            Assert.Null(_document.Execute(new SetShelfCount(2, child.Section.Id)));
        SetJoints(new() { TopBottom = type, Divider = type, Shelf = type });
        Set(new() { Pins = PinMode.Around, Base = BaseType.Legs });
        Assert.Equal(
            FittingBuilder.Hardware(_document.Parts, _document.Parameters, _document.Standards)
                .ToDictionary(h => h.Kind, h => h.Quantity),
            Shapes.GroupBy(s => s.Kind).ToDictionary(g => g.Key, g => g.Count()));
    }

    // --- Purpose

    [Theory]
    [InlineData(JointType.Dowel, "Dowel")]
    [InlineData(JointType.Confirmat, "Screw")]
    [InlineData(JointType.Cam, "Cam")]
    [InlineData(JointType.CamAndDowel, "Dowel, Cam")]
    public void Every_joint_hole_knows_its_purpose(JointType type, string expected)
    {
        SetTopBottom(type);
        foreach (var role in new[] { PartRole.LeftSide, PartRole.Bottom })
            Assert.Equal(expected, string.Join(", ", Of(role).JointHoles.Select(h => h.Purpose).Distinct().Order()));
    }

    [Fact]
    public void A_cam_joint_has_three_holes_for_cams_and_a_dowel_two_for_dowels()
    {
        SetTopBottom(JointType.CamAndDowel);

        // 3 cams and 2 dowels at each end of the bottom.
        Assert.Equal((12, 4), (Of(PartRole.Bottom).JointHoles.Count(h => h.Purpose == HolePurpose.Cam),
            Of(PartRole.Bottom).JointHoles.Count(h => h.Purpose == HolePurpose.Dowel)));
        Assert.Equal((6, 4), (Of(PartRole.LeftSide).JointHoles.Count(h => h.Purpose == HolePurpose.Cam),
            Of(PartRole.LeftSide).JointHoles.Count(h => h.Purpose == HolePurpose.Dowel)));
    }

    [Fact]
    public void Pin_holes_and_own_holes_know_their_purpose()
    {
        Set(new() { Pins = PinMode.Around });
        Assert.All(Of(PartRole.LeftSide).Calculated.OfType<Hole>(), h => Assert.Equal(HolePurpose.ShelfPin, h.Purpose));
        Assert.Equal(HolePurpose.Own, new Hole(OperationId.New(), PartFace.Low, new(1m), new(1m), 5m, 5m).Purpose);
    }

    // --- What is at a point. The hole: on the right face of the left side (x = 18), 100 up, 37 from the front, 8 wide.

    private Operation? At(decimal x, decimal y, decimal z, decimal? depth = 12m, PartFace face = PartFace.High)
    {
        var id = Of(PartRole.LeftSide).Id;
        Assert.Null(_document.Execute(new SetOperation(id,
            new Hole(OperationId.New(), face, new(100m), new(37m), 8m, depth))));
        return OperationGeometry.FindAt(Of(PartRole.LeftSide), new(x, y, z), 0.5m, _ => true);
    }

    [Theory]
    [InlineData(18, 37, 100, true)]
    [InlineData(18, 41.4, 100, true)]
    [InlineData(18, 41.6, 100, false)]
    [InlineData(18, 37, 95.4, false)]
    [InlineData(18, 40.3, 103.3, false)] // 4.67 from the center, although inside the square
    [InlineData(0, 37, 100, false)]
    [InlineData(10, 37, 100, false)]
    [InlineData(30, 37, 100, false)]
    public void A_hole_is_found_at_its_mouth(double x, double y, double z, bool found) =>
        Assert.Equal(found, At((decimal)x, (decimal)y, (decimal)z) is not null);

    [Theory]
    [InlineData(0, true)]
    [InlineData(18, true)]
    [InlineData(9, false)]
    public void A_hole_through_the_part_has_two_mouths(double x, bool found) =>
        Assert.Equal(found, At((decimal)x, 37m, 100m, null) is not null);

    [Fact]
    public void A_hole_on_the_other_face_is_found_there()
    {
        Assert.NotNull(At(0m, 37m, 100m, 12m, PartFace.Low));
        Assert.Null(OperationGeometry.FindAt(Of(PartRole.LeftSide), new(18m, 37m, 100m), 0.5m, _ => true));
    }

    [Fact]
    public void A_groove_is_found_inside_and_a_hole_in_it_comes_first()
    {
        var id = Of(PartRole.LeftSide).Id;
        var groove = new Groove(OperationId.New(), PartFace.High, true, new(30m), 14m, 8m);
        Assert.Null(_document.Execute(new SetOperation(id, groove)));
        Operation? Find(decimal x, decimal y) =>
            OperationGeometry.FindAt(Of(PartRole.LeftSide), new(x, y, 100m), 0.5m, _ => true);
        Assert.Equal(groove.Id, Find(10m, 37m)?.Id);
        Assert.Equal(groove.Id, Find(14m, 30m)?.Id);
        Assert.Null(Find(18m, 28m));
        Assert.Null(Find(5m, 37m));
        Assert.IsType<Hole>(At(18m, 37m, 100m));
    }

    [Fact]
    public void What_is_not_shown_is_not_found()
    {
        Assert.NotNull(At(18m, 37m, 100m));
        Assert.Null(OperationGeometry.FindAt(Of(PartRole.LeftSide), new(18m, 37m, 100m), 0.5m, o => o is Groove));
    }
}
