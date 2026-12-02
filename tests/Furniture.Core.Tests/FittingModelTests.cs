using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Where a model of a manufacturer goes. Frames worked out by hand for 800 x 720 x 560, 18 mm board, with the example
/// measurements (see FittingShapeTests for the holes).
/// </summary>
public class FittingModelTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static readonly Direction MinusX = new(Axis.X, false);
    private static readonly Direction MinusY = new(Axis.Y, false);
    private static readonly Direction MinusZ = new(Axis.Z, false);

    private Part Of(PartRole role) => _document.Parts.Single(p => p.Slot.Role == role);

    private IReadOnlyList<FittingShape> Shapes => FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards);

    private void Set(WorkshopStandards s) => Assert.Null(_document.Execute(new SetStandards(s)));

    private FittingFrame Frame(HardwareKind kind, PartRole a, PartRole b) => Assert.Single(Shapes
        .First(s => s.Kind == kind && s.Parts.Contains(Of(a).Id) && s.Parts.Contains(Of(b).Id)).Frames);

    private static FittingModel Model(ModelUnit unit = ModelUnit.Millimeter) =>
        new(HardwareKind.Dowel, "dowel.stl", ModelFormat.Stl, new ModelData([1, 2, 3])) { Unit = unit };

    private static readonly FittingFrame Plain =
        new(new(100m, 200m, 300m), Direction.PlusX, Direction.PlusY, Direction.PlusZ);

    // 1 cm along X is 10 mm. A quarter turn about Z takes X to Y: (0, 10, 0). With the offset 5 along Z: (0, 10, 5).
    [Fact]
    public void A_point_is_scaled_turned_moved_and_placed()
    {
        var model = Model(ModelUnit.Centimeter) with { TurnZ = 1, Offset = new(0m, 0m, 5m) };
        Assert.Equal(new Point3(100m, 210m, 305m), model.Place(Plain, 1m, 0m, 0m));
    }

    [Fact]
    public void Quarter_turns_are_counterclockwise_about_each_axis()
    {
        Assert.Equal(new Point3(100m, 200m, 301m), (Model() with { TurnX = 1 }).Place(Plain, 0m, 1m, 0m));
        Assert.Equal(new Point3(101m, 200m, 300m), (Model() with { TurnY = 1 }).Place(Plain, 0m, 0m, 1m));
        Assert.Equal(new Point3(100m, 201m, 300m), (Model() with { TurnZ = 1 }).Place(Plain, 1m, 0m, 0m));
        Assert.Equal(new Point3(99m, 200m, 300m), (Model() with { TurnZ = 2 }).Place(Plain, 1m, 0m, 0m));

        // First X, then Y: the Y of the model goes to Z, and then to X.
        Assert.Equal(new Point3(101m, 200m, 300m), (Model() with { TurnX = 1, TurnY = 1 }).Place(Plain, 0m, 1m, 0m));
    }

    [Theory]
    [InlineData(ModelUnit.Millimeter, 2)]
    [InlineData(ModelUnit.Centimeter, 20)]
    [InlineData(ModelUnit.Meter, 2000)]
    [InlineData(ModelUnit.Inch, 50.8)]
    public void Units_are_converted_to_millimeters(ModelUnit unit, decimal mm) =>
        Assert.Equal(new Point3(100m + mm, 200m, 300m), Model(unit).Place(Plain, 2m, 0m, 0m));

    // X of the model to the left, Y up, Z to the back: (1, 2, 3) is 1 left, 2 up and 3 back.
    [Fact]
    public void A_left_handed_frame_mirrors_the_model()
    {
        var frame = new FittingFrame(new(100m, 200m, 300m), MinusX, Direction.PlusZ, Direction.PlusY);
        Assert.Equal(new Point3(99m, 203m, 302m), Model().Place(frame, 1m, 2m, 3m));
        Assert.False(frame.Mirrored);
        Assert.True((frame with { X = Direction.PlusX }).Mirrored);
    }

    // Test failures print frames; this once recursed without end.
    [Fact]
    public void A_frame_can_be_written_as_text() =>
        Assert.Contains("X = Direction { Axis = X, Positive = True", Plain.ToString());

    [Fact]
    public void Model_data_is_equal_by_content_and_settings_are_checked()
    {
        Assert.Equal(new ModelData([1, 2, 3]), new ModelData([1, 2, 3]));
        Assert.NotEqual(new ModelData([1, 2, 3]), new ModelData([1, 2, 4]));
        Assert.Equal(Model(), Model());
        Assert.True(Model().IsValid);
        Assert.False((Model() with { TurnY = 4 }).IsValid);
        Assert.False((Model() with { TurnZ = -1 }).IsValid);
        Assert.False((Model() with { Offset = new(1000.01m, 0m, 0m) }).IsValid);
        Assert.False((Model() with { Offset = new(0m, 0.001m, 0m) }).IsValid);
        Assert.False((Model() with { Data = new ModelData([]) }).IsValid);
        Assert.False((Model() with { Name = "" }).IsValid);
    }

    // Dowels between bottom and left side: 6 to 38 (12 in the side, 20 in the bottom). The model starts at the end in the
    // side and points into the bottom. At the right: 762 to 794, from 794 to the left.
    [Fact]
    public void A_dowel_starts_in_the_board_and_points_into_the_panel()
    {
        Set(_document.Standards with { Joints = new() { TopBottom = JointType.Dowel } });
        var left = Frame(HardwareKind.Dowel, PartRole.Bottom, PartRole.LeftSide);
        Assert.Equal((new Point3(6m, 37m, 9m), Direction.PlusX), (left.Origin, left.Z));
        var right = Frame(HardwareKind.Dowel, PartRole.Bottom, PartRole.RightSide);
        Assert.Equal((new Point3(794m, 37m, 9m), MinusX), (right.Origin, right.Z));
        Assert.False(right.Mirrored);
    }

    // The head of a screw is on the outside of the side: at 0 and 800.
    [Fact]
    public void A_screw_starts_at_its_head()
    {
        Set(_document.Standards with { Joints = new() { TopBottom = JointType.Confirmat } });
        var left = Frame(HardwareKind.Confirmat, PartRole.Bottom, PartRole.LeftSide);
        Assert.Equal((new Point3(0m, 37m, 9m), Direction.PlusX), (left.Origin, left.Z));
        var right = Frame(HardwareKind.Confirmat, PartRole.Bottom, PartRole.RightSide);
        Assert.Equal((new Point3(800m, 37m, 9m), MinusX), (right.Origin, right.Z));
    }

    // The cam of the bottom is at 52 below it (z 0), drilled up, its bolt towards the left side. The top has it at 748 on
    // its upper face (z 720), drilled down, towards the right side.
    [Fact]
    public void A_cam_lies_on_the_face_of_the_panel_and_looks_towards_the_board()
    {
        Set(_document.Standards with { Joints = new() { TopBottom = JointType.Cam } });
        var bottom = Frame(HardwareKind.Cam, PartRole.Bottom, PartRole.LeftSide);
        Assert.Equal((new Point3(52m, 37m, 0m), MinusX, Direction.PlusZ), (bottom.Origin, bottom.X, bottom.Z));
        var top = Frame(HardwareKind.Cam, PartRole.Top, PartRole.RightSide);
        Assert.Equal((new Point3(748m, 37m, 720m), Direction.PlusX, MinusZ), (top.Origin, top.X, top.Z));
        Assert.False(bottom.Mirrored);
        Assert.False(top.Mirrored);
    }

    // Pins sit on the inner faces of the sides, at 18 and 782, pointing into the side.
    [Fact]
    public void A_shelf_pin_starts_on_the_face_and_points_into_the_board()
    {
        Set(_document.Standards with { Fittings = new() { Pins = PinMode.Around } });
        var frames = Shapes.Where(s => s.Kind == HardwareKind.ShelfPin).Select(s => Assert.Single(s.Frames)).ToList();
        Assert.Equal(4, frames.Count); // two on each side for the loose shelf
        Assert.All(frames, f => Assert.Equal(f.Origin.X == 18m ? MinusX : Direction.PlusX, f.Z));
        Assert.Equal([18m, 782m], frames.Select(f => f.Origin.X).Distinct().Order());
    }

    [Fact]
    public void A_leg_stands_on_the_floor()
    {
        Set(_document.Standards with { Fittings = new() { Base = BaseType.Legs } });
        var legs = Shapes.Where(s => s.Kind == HardwareKind.Leg).ToList();
        Assert.Equal(4, legs.Count);
        Assert.All(legs, l =>
        {
            var frame = Assert.Single(l.Frames);
            Assert.Equal(l.Cylinders[0].From, frame.Origin);
            Assert.Equal((Direction.PlusX, Direction.PlusY, Direction.PlusZ), (frame.X, frame.Y, frame.Z));
        });
    }

    // Doors in front of the body; the cup is drilled from the inner face of the door (y 0) to the front. A hinge of the
    // left door looks to the left side, one of the right door to the right side.
    [Fact]
    public void A_hinge_starts_at_its_cup_and_looks_towards_the_board()
    {
        Set(_document.Standards with { Hinges = new() { Type = HingeType.Cup } });
        var hinges = Shapes.Where(s => s.Kind == HardwareKind.HingeFull).ToList();
        Assert.Equal(4, hinges.Count);
        foreach (var hinge in hinges)
        {
            var frame = Assert.Single(hinge.Frames);
            Assert.Equal(0m, frame.Origin.Y);
            Assert.Equal(MinusY, frame.Z);
            Assert.Equal(frame.Origin.X < 400m ? MinusX : Direction.PlusX, frame.X);
            Assert.False(frame.Mirrored);
            Assert.Equal(hinge.Cylinders[0].Diameter, _document.Standards.Hinges.CupDiameter);
        }
    }

    // A pair of slides: each starts at its front end, X away from the box, Y up, Z to the back. The right one is the
    // mirror image of the left one.
    [Fact]
    public void Slides_are_a_left_and_a_mirrored_right_one()
    {
        Set(_document.Standards with { Drawers = new() { Type = SlideType.Side } });
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDoorCount(0)));
        Assert.Null(_document.Execute(new SetDrawerCount(_document.Parameters.Interior.Id, 1)));
        var slides = Assert.Single(Shapes, s => s.Kind == HardwareKind.Slides);
        Assert.Equal(2, slides.Frames.Count);
        var (left, right) = (slides.Frames[0], slides.Frames[1]);
        Assert.Equal((MinusX, Direction.PlusZ, Direction.PlusY, false), (left.X, left.Y, left.Z, left.Mirrored));
        Assert.Equal((Direction.PlusX, Direction.PlusZ, Direction.PlusY, true), (right.X, right.Y, right.Z, right.Mirrored));
        Assert.Equal(slides.Cylinders[0].From, left.Origin);
        Assert.Equal(slides.Cylinders[1].From, right.Origin);
    }
}
