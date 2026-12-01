using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Worked out by hand for 800 x 720 x 560, 18 mm board, 3 mm back, with the example measurements.</summary>
public class FittingTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private CabinetError? Set(FittingStandards fittings) =>
        _document.Execute(new SetStandards(_document.Standards with { Fittings = fittings }));

    private CabinetError? SetJoints(JointType type) => _document.Execute(new SetStandards(_document.Standards with
    {
        Joints = new() { TopBottom = type, Shelf = type, Divider = type },
    }));

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private Box Groove(PartRole role) =>
        OperationGeometry.Place(Of(role), Assert.Single(Of(role).Calculated.OfType<Groove>()));

    private List<PlacedHole> Pins(PartRole role, int index = 0) => Of(role, index).Calculated.OfType<Hole>()
        .Select(h => OperationGeometry.Place(Of(role, index), h)).ToList();

    private static Box B(decimal x1, decimal y1, decimal z1, decimal x2, decimal y2, decimal z2) => new(new(x1, y1, z1), new(x2, y2, z2));

    private IReadOnlyList<FittingNotice> Notices =>
        FittingBuilder.FindNotices(_document.Parts, _document.Parameters, _document.Standards);

    private string Hardware => string.Join(", ", FittingBuilder.Hardware(
        _document.Parts, _document.Parameters, _document.Standards).Select(h => $"{h.Kind} {h.Quantity}"));

    [Fact]
    public void By_default_nothing_is_different()
    {
        Assert.All(_document.Parts, p => Assert.Empty(p.Calculated));
        Assert.Equal(("", 8), (Hardware, _document.Parts.Count));
    }

    // --- Back

    // Inside 764 x 684. Back: 764 + 2 * 8 - 2 * 1 = 778, 684 + 16 - 2 = 698. From 18 - 8 + 1 = 11.
    [Fact]
    public void A_back_in_a_groove()
    {
        Assert.Null(Set(new() { Back = BackType.Groove }));
        Assert.Equal(B(10m, 546m, 0m, 18m, 550m, 720m), Groove(PartRole.LeftSide));
        Assert.Equal(B(782m, 546m, 0m, 790m, 550m, 720m), Groove(PartRole.RightSide));
        Assert.Equal(B(18m, 546m, 10m, 782m, 550m, 18m), Groove(PartRole.Bottom));
        Assert.Equal(B(18m, 546m, 702m, 782m, 550m, 710m), Groove(PartRole.Top));
        Assert.Equal(B(11m, 546.5m, 11m, 789m, 549.5m, 709m), Of(PartRole.Back).Bounds);
        Assert.Equal(new PanelSize(778m, 698m), Of(PartRole.Back).Size);
        Assert.Equal((526m, 20m), (Of(PartRole.Shelf).Size.Width, Of(PartRole.Shelf).Bounds.Min.Y)); // 546 - 20
        Assert.Empty(Of(PartRole.Door).Calculated);
    }

    [Fact]
    public void A_back_in_a_rebate()
    {
        Assert.Null(Set(new() { Back = BackType.Rebate }));
        Assert.Equal(B(10m, 557m, 0m, 18m, 560m, 720m), Groove(PartRole.LeftSide));
        Assert.Equal(B(18m, 557m, 702m, 782m, 560m, 710m), Groove(PartRole.Top));
        Assert.Equal(B(11m, 557m, 11m, 789m, 560m, 709m), Of(PartRole.Back).Bounds);
        Assert.Equal(537m, Of(PartRole.Shelf).Size.Width); // 557 - 20
    }

    [Theory]
    [InlineData(BackType.Groove, 546)]
    [InlineData(BackType.Rebate, 557)]
    [InlineData(BackType.Overlay, 560)]
    public void Dividers_and_fixed_shelves_end_before_the_back(BackType type, decimal depth)
    {
        Assert.Null(Set(new() { Back = type }));
        Assert.Null(_document.Execute(new SetDividerCount(((Split)_document.Parameters.Interior).Children[0].Section.Id, 1)));
        Assert.Equal((depth, depth), (Of(PartRole.Divider).Size.Width, Of(PartRole.Shelf).Size.Width));
    }

    /// <summary>The back may be inside the cut-outs of the body, and nowhere else inside a part.</summary>
    [Theory]
    [InlineData(BackType.Groove, 0)]
    [InlineData(BackType.Groove, 1)]
    [InlineData(BackType.Rebate, 0)]
    [InlineData(BackType.Rebate, 1)]
    public void The_back_is_only_in_its_cut_outs(BackType type, decimal clearance)
    {
        Assert.Null(Set(new() { Back = type, BackClearance = clearance, Base = BaseType.SidesToFloor }));
        Assert.Null(_document.Execute(new SetShelfCount(2)));
        var back = Of(PartRole.Back).Bounds;
        foreach (var part in _document.Parts.Where(p => p.Kind != PartKind.Back && p.Bounds.Overlaps(back)))
        {
            var cut = OperationGeometry.Place(part, Assert.Single(part.Calculated.OfType<Groove>()));
            var shared = new Box(
                new(Math.Max(part.Bounds.Min.X, back.Min.X), Math.Max(part.Bounds.Min.Y, back.Min.Y), Math.Max(part.Bounds.Min.Z, back.Min.Z)),
                new(Math.Min(part.Bounds.Max.X, back.Max.X), Math.Min(part.Bounds.Max.Y, back.Max.Y), Math.Min(part.Bounds.Max.Z, back.Max.Z)));
            Assert.True(shared.Min.X >= cut.Min.X && shared.Max.X <= cut.Max.X && shared.Min.Y >= cut.Min.Y
                && shared.Max.Y <= cut.Max.Y && shared.Min.Z >= cut.Min.Z && shared.Max.Z <= cut.Max.Z, $"{part.Slot}: {shared} {cut}");
        }
    }

    [Theory]
    [InlineData("backDepth", 18, CabinetError.BackDoesNotFit)]
    [InlineData("backGrooveWidth", 2.9, CabinetError.BackDoesNotFit)]
    [InlineData("backGrooveWidth", 3, null)]
    [InlineData("backGrooveDistance", 556, CabinetError.DepthTooSmall)]
    [InlineData("backClearance", 8.5, CabinetError.BackDoesNotFit)]
    public void A_back_that_does_not_fit_is_rejected(string field, double value, CabinetError? expected)
    {
        var f = FittingStandards.Fields.Single(x => x.Name == field);
        Assert.Equal(expected, Set(f.Write(new() { Back = BackType.Groove }, (decimal)value)));
    }

    [Fact]
    public void A_groove_through_the_hole_of_a_joint_is_rejected()
    {
        Assert.Null(SetJoints(JointType.Dowel)); // the last dowel of the bottom is at y 519-527
        Assert.Null(Set(new() { Back = BackType.Groove }));
        Assert.Equal(CabinetError.BackDoesNotFit, Set(new() { Back = BackType.Groove, BackGrooveDistance = 34m }));
    }

    [Fact]
    public void The_margin_of_an_overlay_back_does_not_change_a_back_in_a_groove()
    {
        Assert.Null(Set(new() { Back = BackType.Groove }));
        var size = Of(PartRole.Back).Size;
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { BackMargin = 5m })));
        Assert.Equal(size, Of(PartRole.Back).Size);
    }

    // --- Shelf pins

    // The shelf is at z 351, so the pin is at 348.5. Rows at y 37 and 560 - 37 = 523.
    [Fact]
    public void Pins_around_a_shelf()
    {
        Assert.Null(Set(new() { Pins = PinMode.Around }));
        var left = Pins(PartRole.LeftSide);
        Assert.Equal([284.5m, 316.5m, 348.5m, 380.5m, 412.5m], left.Select(h => h.Start.Z).Distinct().Order());
        Assert.Equal([37m, 523m], left.Select(h => h.Start.Y).Distinct().Order());
        Assert.Equal(10, left.Count);
        Assert.All(left, h => Assert.Equal((18m, false, 10m, 5m), (h.Start.X, h.IsPositive, h.Depth, h.Diameter)));
        Assert.All(Pins(PartRole.RightSide), h => Assert.Equal((782m, true), (h.Start.X, h.IsPositive)));
        Assert.Equal(left.Select(h => (h.Start.Y, h.Start.Z)).Order(), Pins(PartRole.RightSide).Select(h => (h.Start.Y, h.Start.Z)).Order());
        Assert.Equal("ShelfPin 4", Hardware);
        Assert.Empty(Notices);
    }

    // Grid 64 + 32 k between 18 + 60 = 78 and 702 - 60 = 642: 96 to 640, 18 holes.
    [Fact]
    public void Full_rows_follow_the_32_mm_system()
    {
        Assert.Null(Set(new() { Pins = PinMode.Row }));
        var row = Pins(PartRole.LeftSide).Where(h => h.Start.Y == 37m).Select(h => h.Start.Z).Order().ToList();
        Assert.Equal(Enumerable.Range(0, 18).Select(i => 96m + 32m * i), row);
        Assert.Equal(36, Pins(PartRole.LeftSide).Count);

        // 348.5 is wanted. The nearest hole is 64 + 9 * 32 = 352.
        Assert.Equal([new FittingNotice(FittingNoticeKind.ShelfMoves, Of(PartRole.Shelf), 3.5m)], Notices);
    }

    [Fact]
    public void Rows_at_both_sides_of_a_shelf_are_at_the_same_height()
    {
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        Assert.Null(_document.Execute(new SetShelfCount(1, ((Split)_document.Parameters.Interior).Children[0].Section.Id)));
        Assert.Null(Set(new() { Pins = PinMode.Row, Base = BaseType.SidesToFloor }));
        Assert.Equal(Pins(PartRole.LeftSide).Select(h => h.Start.Z).Distinct().Order(),
            Pins(PartRole.Divider).Select(h => h.Start.Z).Distinct().Order());
        Assert.Empty(Pins(PartRole.RightSide));
    }

    [Fact]
    public void A_shelf_without_a_hole_is_noticed()
    {
        Assert.Null(Set(new() { Pins = PinMode.Row, PinEndDistance = 340m }));
        Assert.Equal(FittingNoticeKind.NoPinHole, Assert.Single(Notices).Kind);
    }

    [Fact]
    public void Fixed_shelves_have_no_pins_and_limit_the_rows()
    {
        Assert.Null(_document.Execute(new SetShelfCount(2))); // openings 216, shelves at 234 and 468
        Assert.Null(_document.Execute(new SetShelfFixed(Of(PartRole.Shelf).Id, true)));
        Assert.Null(Set(new() { Pins = PinMode.Row }));
        // Above the fixed shelf: 252 + 60 = 312 to 642: 320 to 640.
        Assert.Equal(Enumerable.Range(0, 11).Select(i => 320m + 32m * i),
            Pins(PartRole.LeftSide).Where(h => h.Start.Y == 37m).Select(h => h.Start.Z).Order());
        Assert.Equal("ShelfPin 4", Hardware);
    }

    private void ShelvesOnBothSidesOfADivider()
    {
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        foreach (var i in new[] { 0, 1 })
            Assert.Null(_document.Execute(new SetShelfCount(1, ((Split)_document.Parameters.Interior).Children[i].Section.Id)));
    }

    [Theory]
    [InlineData(PinMode.Around)]
    [InlineData(PinMode.Row)]
    public void Pins_on_both_sides_of_a_divider_do_not_meet(PinMode mode)
    {
        ShelvesOnBothSidesOfADivider();
        Assert.Null(Set(new() { Pins = mode }));
        Assert.Equal([37m, 523m], Pins(PartRole.Divider).Where(h => !h.IsPositive).Select(h => h.Start.Y).Distinct().Order());
        Assert.Equal([53m, 507m], Pins(PartRole.Divider).Where(h => h.IsPositive).Select(h => h.Start.Y).Distinct().Order());
        AssertNoConflicts(_document);
    }

    [Fact]
    public void Pins_that_would_meet_inside_a_divider_are_rejected()
    {
        ShelvesOnBothSidesOfADivider();
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Joints = new() { OppositeShift = 0m } })));
        Assert.Equal(CabinetError.PinsDoNotFit, Set(new() { Pins = PinMode.Around }));
        Assert.Null(Set(new() { Pins = PinMode.Around, PinDepth = 9m }));
    }

    [Fact]
    public void Additional_holes_that_would_meet_a_joint_are_left_out()
    {
        Assert.Null(_document.Execute(new SetShelfCount(2)));
        Assert.Null(_document.Execute(new SetShelfFixed(Of(PartRole.Shelf, 1).Id, true)));
        Assert.Null(SetJoints(JointType.Dowel));
        Assert.Null(Set(new() { Pins = PinMode.Around, PinExtra = 10m, PinEndDistance = 0m }));
        AssertNoConflicts(_document);
        Assert.Contains(Pins(PartRole.LeftSide), h => h.Start.Z == 231.5m); // 234 - 2.5, the hole the shelf rests on
    }

    [Fact]
    public void The_hole_a_shelf_rests_on_comes_before_the_additional_holes_of_another_shelf()
    {
        // The shelves are 34 apart, so the additional hole 32 above the lower one would meet the hole of the upper one.
        Assert.Null(_document.Execute(new SetShelfCount(2)));
        Assert.Null(_document.Execute(new SetSectionSize(((Split)_document.Parameters.Interior).Children[1].Section.Id, 16m)));
        Assert.Null(Set(new() { Pins = PinMode.Around, PinEndDistance = 0m }));
        foreach (var i in new[] { 0, 1 })
            Assert.Contains(Pins(PartRole.LeftSide), h => h.Start.Z == Of(PartRole.Shelf, i).Bounds.Min.Z - 2.5m);
        AssertNoConflicts(_document);
    }

    [Theory]
    [InlineData(PinMode.Around)]
    [InlineData(PinMode.Row)]
    public void Pins_are_only_in_the_divider_next_to_the_shelf(PinMode mode)
    {
        // Two dividers one above the other, at the same place, with a shelf at the left of each.
        Assert.Null(_document.Execute(new SetHeight(1600m)));
        foreach (var i in new[] { 0, 1 })
        {
            var row = ((Split)_document.Parameters.Interior).Children[i].Section.Id;
            Assert.Null(_document.Execute(new SetDividerCount(row, 1)));
            var left = ((Split)((Split)_document.Parameters.Interior).Children[i].Section).Children[0].Section.Id;
            Assert.Null(_document.Execute(new SetShelfCount(1, left)));
        }

        Assert.Equal(Of(PartRole.Divider, 0).Bounds.Min.X, Of(PartRole.Divider, 1).Bounds.Min.X);
        Assert.Null(Set(new() { Pins = mode }));
        foreach (var i in new[] { 0, 1 })
        {
            var b = Of(PartRole.Divider, i).Bounds;
            Assert.NotEmpty(Pins(PartRole.Divider, i));
            Assert.All(Pins(PartRole.Divider, i), h => Assert.InRange(h.Start.Z, b.Min.Z, b.Max.Z));
        }

        AssertNoConflicts(_document);
    }

    [Theory]
    [InlineData("pinDepth", 18.5)]
    [InlineData("pinFront", 600)]
    [InlineData("pinBack", 520)]
    public void Pins_that_do_not_fit_are_rejected(string field, double value)
    {
        var f = FittingStandards.Fields.Single(x => x.Name == field);
        Assert.Equal(CabinetError.PinsDoNotFit, Set(f.Write(new() { Pins = PinMode.Around }, (decimal)value)));
    }

    [Fact]
    public void Pins_follow_the_shelf_and_the_back()
    {
        Assert.Null(Set(new() { Pins = PinMode.Around, Back = BackType.Groove }));
        Assert.Equal([37m, 509m], Pins(PartRole.LeftSide).Select(h => h.Start.Y).Distinct().Order()); // 546 - 37
        Assert.Null(_document.Execute(new SetSectionSize(((Split)_document.Parameters.Interior).Children[0].Section.Id, 200m)));
        Assert.Contains(Pins(PartRole.LeftSide), h => h.Start.Z == 215.5m); // 18 + 200 - 2.5
    }

    // --- Base

    [Fact]
    public void Legs_are_counted_and_placed()
    {
        Assert.Null(Set(new() { Base = BaseType.Legs }));
        Assert.Equal([(50m, 50m), (50m, 510m), (750m, 50m), (750m, 510m)], FittingBuilder.Legs(_document.Parameters, _document.Standards));
        Assert.Equal("Leg 4", Hardware);
        Assert.Equal(8, _document.Parts.Count);
        Assert.Null(_document.Execute(new SetWidth(1800m))); // 1700 between the outer ones: 3 spaces
        Assert.Equal([50m, 616.7m, 1183.3m, 1750m], FittingBuilder.Legs(_document.Parameters, _document.Standards).Select(l => l.X).Distinct());
        Assert.Equal("Leg 8", Hardware);
        Assert.Null(_document.Execute(new SetDoorCount(0)));
        Assert.Null(_document.Execute(new SetDepth(90m)));
        Assert.Equal([45m], FittingBuilder.Legs(_document.Parameters, _document.Standards).Select(l => l.Y).Distinct());
    }

    [Fact]
    public void Legs_with_a_plinth()
    {
        Assert.Null(Set(new() { Base = BaseType.LegsAndPlinth, PlinthGap = 3m }));
        Assert.Equal(B(0m, 50m, -97m, 800m, 68m, 0m), Of(PartRole.Plinth).Bounds);
        Assert.Equal((new PanelSize(800m, 97m), "Leg 4"), (Of(PartRole.Plinth).Size, Hardware));
        Assert.Equal(new PanelSize(720m, 560m), Of(PartRole.LeftSide).Size);
    }

    [Fact]
    public void Sides_that_reach_the_floor()
    {
        Assert.Null(Set(new() { Base = BaseType.SidesToFloor }));
        Assert.Equal(B(0m, 0m, -100m, 18m, 560m, 720m), Of(PartRole.LeftSide).Bounds);
        Assert.Equal(new PanelSize(820m, 560m), Of(PartRole.RightSide).Size);
        Assert.Equal(B(18m, 50m, -100m, 782m, 68m, 0m), Of(PartRole.Plinth).Bounds);
        Assert.Equal(("", 9), (Hardware, _document.Parts.Count));
    }

    [Fact]
    public void Everything_else_stays_in_place_when_the_sides_reach_the_floor()
    {
        Assert.Null(SetJoints(JointType.Dowel));
        Assert.Null(Set(new() { Pins = PinMode.Row, Back = BackType.Groove }));
        var joints = Of(PartRole.LeftSide).JointHoles.Select(h => OperationGeometry.Place(Of(PartRole.LeftSide), h)).ToList();
        var (pins, groove) = (Pins(PartRole.LeftSide), Groove(PartRole.LeftSide));
        var others = _document.Parts.Where(p => p.Kind != PartKind.Side).Select(p => p.Bounds).ToList();
        Assert.Null(Set(_document.Standards.Fittings with { Base = BaseType.SidesToFloor }));
        Assert.Equal(joints, Of(PartRole.LeftSide).JointHoles.Select(h => OperationGeometry.Place(Of(PartRole.LeftSide), h)));
        Assert.Equal((pins.Count, groove), (Pins(PartRole.LeftSide).Count, Groove(PartRole.LeftSide)));
        Assert.Equal(pins, Pins(PartRole.LeftSide));
        Assert.Equal(others, _document.Parts.Where(p => p.Kind is not (PartKind.Side or PartKind.Plinth)).Select(p => p.Bounds));
    }

    [Theory]
    [InlineData("plinthGap", 100)]
    [InlineData("plinthSetback", 543)]
    public void A_plinth_that_does_not_fit_is_rejected(string field, double value)
    {
        var f = FittingStandards.Fields.Single(x => x.Name == field);
        Assert.Equal(CabinetError.PlinthDoesNotFit, Set(f.Write(new() { Base = BaseType.SidesToFloor }, (decimal)value)));
    }

    [Fact]
    public void The_plinth_has_a_permanent_id_and_can_be_changed()
    {
        Assert.Null(Set(new() { Base = BaseType.SidesToFloor }));
        var id = Of(PartRole.Plinth).Id;
        Assert.Null(_document.Execute(new SetPartName(id, "Kick board")));
        Assert.Null(_document.Execute(new SetWidth(1000m)));
        Assert.Null(Set(new() { Base = BaseType.LegsAndPlinth }));
        Assert.Equal((id, "Kick board"), (Of(PartRole.Plinth).Id, Of(PartRole.Plinth).Name));
        Assert.Null(Set(new()));
        Assert.DoesNotContain(_document.Parts, p => p.Kind == PartKind.Plinth);
        _document.Undo();
        Assert.Equal((id, "Kick board"), (Of(PartRole.Plinth).Id, Of(PartRole.Plinth).Name));
    }

    // --- Everything

    [Fact]
    public void Hardware_of_joints_is_counted()
    {
        Assert.Null(SetJoints(JointType.Dowel)); // top and bottom, 4 ends with 3 dowels
        Assert.Equal("Dowel 12", Hardware);
        Assert.Null(SetJoints(JointType.Confirmat));
        Assert.Equal("Confirmat 12", Hardware);
        Assert.Null(SetJoints(JointType.CamAndDowel));
        Assert.Equal("Dowel 8, Cam 12", Hardware);
    }

    [Theory]
    [InlineData("backDepth", 0)]
    [InlineData("pinSpacing", 4.9)]
    [InlineData("pinExtra", 1.5)]
    [InlineData("pinExtra", 21)]
    [InlineData("pinDiameter", 0)]
    [InlineData("legMaxSpacing", 99)]
    [InlineData("baseHeight", 1001)]
    [InlineData("pinOffset", -1)]
    [InlineData("pinOffset", 2.555)]
    public void Measurements_are_checked(string field, double value) => Assert.Equal(CabinetError.StandardInvalid,
        Set(FittingStandards.Fields.Single(f => f.Name == field).Write(new(), (decimal)value)));

    [Fact]
    public void Every_field_reads_and_writes_its_own_measurement()
    {
        Assert.Equal(18, FittingStandards.Fields.Select(f => f.Name).Distinct().Count());
        foreach (var field in FittingStandards.Fields)
        {
            var changed = field.Write(new FittingStandards(), 7.25m);
            Assert.Equal([field.Name], FittingStandards.Fields.Where(f => f.Read(changed) == 7.25m).Select(f => f.Name));
        }

        Assert.Empty(FittingStandards.Fields.Select(f => f.Name).Intersect(JointStandards.Fields.Select(f => f.Name)));
    }

    [Fact]
    public void Calculated_holes_do_not_split_the_part_list()
    {
        Assert.Null(Set(new() { Pins = PinMode.Around, Back = BackType.Groove }));
        Assert.Equal(2, PartList.From(_document.Parts, _document.Standards).Single(r => r.Kind == PartKind.Side).Quantity);
    }

    [Fact]
    public void Everything_can_be_undone()
    {
        var parts = _document.Parts;
        Assert.Null(Set(new() { Back = BackType.Groove, Pins = PinMode.Row, Base = BaseType.SidesToFloor }));
        var after = _document.Parts;
        _document.Undo();
        Assert.Equal(parts, _document.Parts);
        _document.Redo();
        Assert.Equal(after, _document.Parts);
    }

    [Theory]
    [InlineData(PinMode.Around, BackType.Groove, BaseType.SidesToFloor, JointType.CamAndDowel)]
    [InlineData(PinMode.Row, BackType.Rebate, BaseType.LegsAndPlinth, JointType.Dowel)]
    [InlineData(PinMode.Row, BackType.Groove, BaseType.Legs, JointType.Confirmat)]
    [InlineData(PinMode.Around, BackType.Overlay, BaseType.None, JointType.Cam)]
    public void Random_cabinets_never_have_conflicts(PinMode pins, BackType back, BaseType below, JointType joints)
    {
        var random = new Random(5);
        var accepted = 0;
        for (var run = 0; run < 50; run++)
        {
            var document = new CabinetDocument(new(1500m, 2000m, 500m), WorkshopStandards.Default with
            {
                Fittings = new() { Pins = pins, Back = back, Base = below },
                Joints = new() { TopBottom = joints, Shelf = joints, Divider = joints },
            });
            for (var step = 0; step < 25; step++)
            {
                var layout = SectionLayout.For(document.Parameters, document.Standards);
                var section = layout.Sections[random.Next(layout.Sections.Count)].Section.Id;
                var separator = layout.Separators.Count == 0 ? PartId.New()
                    : layout.Separators[random.Next(layout.Separators.Count)].Separator.Id;
                ICabinetCommand command = random.Next(6) switch
                {
                    0 => new SetShelfCount(random.Next(0, 4), section),
                    1 => new SetDividerCount(section, random.Next(0, 3)),
                    2 => new SetShelfFixed(separator, random.Next(2) == 0),
                    3 => new SetDepth(random.Next(250, 700)),
                    4 => new SetSectionSize(section, random.Next(2) == 0 ? null : random.Next(60, 500)),
                    _ => new SetWidth(random.Next(700, 2400)),
                };
                if (document.Execute(command) is not null) continue;

                accepted++;
                AssertNoConflicts(document);
                foreach (var shelf in CabinetBuilder.LooseShelves(document.Parameters, document.Standards))
                    AssertSupported(document, document.Parts.Single(p => p.Id == shelf));
            }
        }

        Assert.True(accepted > 250, $"{accepted}");
    }

    /// <summary>With holes around a shelf, four of them are exactly where it rests.</summary>
    private static void AssertSupported(CabinetDocument document, Part shelf)
    {
        if (document.Standards.Fittings.Pins != PinMode.Around) return;
        var z = shelf.Bounds.Min.Z - document.Standards.Fittings.PinOffset;
        var pins = document.Parts.SelectMany(p => p.Calculated.OfType<Hole>().Select(h => OperationGeometry.Place(p, h)))
            .Where(h => h.Start.Z == z).ToList();
        var gap = document.Standards.ShelfWidthClearance / 2;
        foreach (var (x, positive) in new[] { (shelf.Bounds.Min.X - gap, false), (shelf.Bounds.Max.X + gap, true) })
            Assert.Equal(2, pins.Count(h => h.Start.X == x && h.IsPositive == positive
                && h.Start.Y > shelf.Bounds.Min.Y && h.Start.Y < shelf.Bounds.Max.Y));
    }

    private static void AssertNoConflicts(CabinetDocument document)
    {
        foreach (var part in document.Parts)
        {
            var calculated = part.Calculated.Select(o => o is Hole h
                ? OperationGeometry.BoundsOf(OperationGeometry.Place(part, h)) : OperationGeometry.Place(part, (Groove)o)).ToList();
            var joints = part.JointHoles.Select(h => OperationGeometry.BoundsOf(OperationGeometry.Place(part, h))).ToList();
            for (var i = 0; i < calculated.Count; i++)
            {
                Assert.DoesNotContain(joints, j => j.Overlaps(calculated[i]));
                for (var j = i + 1; j < calculated.Count; j++) Assert.False(calculated[i].Overlaps(calculated[j]));
            }

            Assert.All(part.Calculated, o => Assert.Null(OperationGeometry.Check(part, o)));
        }
    }
}
