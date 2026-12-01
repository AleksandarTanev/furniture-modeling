using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Worked out by hand for 800 x 720 x 560, 18 mm board, margin 2, gap 3, with the example measurements.</summary>
public class DoorTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private List<Part> Doors => _document.Parts.Where(p => p.Kind == PartKind.Door).OrderBy(d => d.Door!.Number).ToList();

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private Split Root => (Split)_document.Parameters.Interior;

    private SectionId Child(int i) => Root.Children[i].Section.Id;

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    private CabinetError? Set(HingeStandards hinges) =>
        _document.Execute(new SetStandards(_document.Standards with { Hinges = hinges }));

    private void UseHinges() => Assert.Null(Set(new() { Type = HingeType.Cup }));

    /// <summary>Two columns of 373: 18 to 391, divider to 409, 409 to 782.</summary>
    private void TwoColumns()
    {
        Do(new SetShelfCount(0));
        Do(new SetDividerCount(_document.Parameters.Interior.Id, 1));
    }

    private static Box B(decimal x1, decimal y1, decimal z1, decimal x2, decimal y2, decimal z2) => new(new(x1, y1, z1), new(x2, y2, z2));

    private List<PlacedHole> Holes(Part part) => part.Calculated.OfType<Hole>().Where(h => h.Purpose == HolePurpose.Hinge)
        .Select(h => OperationGeometry.Place(part, h)).ToList();

    private string Hardware => string.Join(", ", FittingBuilder.Hardware(
        _document.Parts, _document.Parameters, _document.Standards).Select(h => $"{h.Kind} {h.Quantity}"));

    private List<FittingNoticeKind> Notices => FittingBuilder.FindNotices(
        _document.Parts, _document.Parameters, _document.Standards).Select(n => n.Kind).ToList();

    // --- Doors per section

    [Fact]
    public void The_doors_of_two_columns_meet_at_the_middle_of_the_divider()
    {
        // Middle of the divider 400. Left door 2 to 398.5, right door 401.5 to 798.
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorCount(1, Child(1)));
        Assert.Equal([B(2m, -18m, 2m, 398.5m, 0m, 718m), B(401.5m, -18m, 2m, 798m, 0m, 718m)], Doors.Select(d => d.Bounds));
        Assert.Equal([1, 2], Doors.Select(d => d.Door!.Number));
    }

    [Fact]
    public void The_doors_of_a_section_replace_those_of_the_whole_front()
    {
        TwoColumns();
        Assert.Equal(2, _document.Parameters.DoorCount);
        Do(new SetDoorCount(1, Child(1)));
        Assert.Equal(0, _document.Parameters.DoorCount);
        Assert.Equal(401.5m, Assert.Single(Doors).Bounds.Min.X);
        Do(new SetDoorCount(2));
        Assert.Equal(2, Doors.Count);
        Assert.Equal(2, _document.Parameters.DoorCount);
        Assert.Single(_document.Parameters.Doors);
        _document.Undo();
        Assert.Single(Doors);
    }

    [Fact]
    public void The_doors_inside_a_section_and_around_it_are_replaced_but_not_those_beside_it()
    {
        TwoColumns();
        Do(new SetShelfCount(1, Child(0)));
        var rows = ((Split)Root.Children[0].Section).Children;
        Do(new SetDoorCount(1, Child(1)));
        Do(new SetDoorCount(1, rows[0].Section.Id));
        Do(new SetDoorCount(1, rows[1].Section.Id));
        Assert.Equal(3, Doors.Count);
        Do(new SetDoorCount(1, Child(0)));
        Assert.Equal(2, Doors.Count);
        Do(new SetDoorCount(1, rows[0].Section.Id));
        Assert.Equal([(rows[0].Section.Id), Child(1)], _document.Parameters.Doors.Select(d => d.Section!.Value).OrderBy(x => x == Child(1)));
    }

    [Fact]
    public void Doors_above_each_other_meet_at_the_middle_of_the_shelf()
    {
        // The shelf is at 351 to 369, its middle at 360: 2 to 358.5 and 361.5 to 718. Width 796.
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorCount(2, Child(1)));
        Assert.Equal([B(2m, -18m, 2m, 798m, 0m, 358.5m), B(2m, -18m, 361.5m, 398.5m, 0m, 718m), B(401.5m, -18m, 361.5m, 798m, 0m, 718m)],
            Doors.Select(d => d.Bounds));
    }

    [Fact]
    public void Three_columns_have_a_door_in_the_middle_that_covers_two_dividers()
    {
        // Columns: (764 - 36) / 3 = 242.6, rest 242.8. Middle column 278.6 to 521.2: door 278.6 - 7.5 to 521.2 + 7.5.
        Do(new SetShelfCount(0));
        Do(new SetDividerCount(_document.Parameters.Interior.Id, 2));
        Do(new SetDoorCount(1, Child(1)));
        Assert.Equal(B(271.1m, -18m, 2m, 528.7m, 0m, 718m), Assert.Single(Doors).Bounds);
    }

    [Fact]
    public void Doors_stay_the_same_part_when_other_doors_come_and_go()
    {
        TwoColumns();
        Do(new SetDoorCount(1, Child(1)));
        var id = Assert.Single(Doors).Id;
        Do(new SetPartName(id, "Right"));
        Do(new SetDoorCount(2, Child(0)));
        Assert.Equal(3, Doors.Single(d => d.Id == id).Door!.Number);
        Do(new SetWidth(900m));
        Do(new SetDoorCount(0, Child(0)));
        Assert.Equal((id, "Right", 1), (Doors[0].Id, Doors[0].Name, Doors[0].Door!.Number));
    }

    [Fact]
    public void Doors_disappear_with_their_section()
    {
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorCount(1, Child(1)));
        Do(new SetDividerCount(Root.Id, 0));
        Assert.Empty(Doors);
        Assert.Empty(_document.Parameters.Doors);
        _document.Undo();
        Assert.Equal(2, Doors.Count);
    }

    [Fact]
    public void Retyping_the_number_of_dividers_keeps_the_doors()
    {
        TwoColumns();
        Do(new SetDoorCount(1, Child(1)));
        var id = Doors[0].Id;
        _document.BeginGroup();
        _document.Execute(new SetDividerCount(Root.Id, 0));
        Assert.Empty(Doors);
        _document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 2));
        _document.EndGroup();
        Assert.Equal(id, Assert.Single(Doors).Id);
    }

    [Fact]
    public void The_whole_inside_is_the_whole_front()
    {
        Do(new SetDoorCount(3, _document.Parameters.Interior.Id));
        Assert.Equal(3, _document.Parameters.DoorCount);
        Assert.Null(Assert.Single(_document.Parameters.Doors).Section);
    }

    [Fact]
    public void Wrong_sections_and_numbers_are_refused()
    {
        Assert.Equal(CabinetError.SectionNotFound, _document.Execute(new SetDoorCount(1, SectionId.New())));
        Assert.Equal(CabinetError.InvalidCount, _document.Execute(new SetDoorCount(-1, Child(0))));
        Assert.Equal(CabinetError.TooManyDoors, _document.Execute(new SetDoorCount(int.MaxValue, Child(0))));
        Assert.Equal(CabinetError.TooManyDoors, _document.Execute(new SetDoorCount(160, Child(0))));
        Assert.Equal(CabinetError.NoDoors, _document.Execute(new SetDoorMount(Child(0), DoorMount.Inset)));
        Assert.Equal(CabinetError.NoDoors, _document.Execute(new SetDoorHinges(Child(0), DoorSide.Right)));
    }

    [Fact]
    public void Doors_that_overlap_are_not_valid()
    {
        var p = _document.Parameters with { Doors = new([new(null, 1), new(Child(0), 1)]) };
        Assert.Equal(CabinetError.DoorsOverlap, CabinetValidator.Validate(p, _document.Standards));
        p = p with { Doors = new([new(Child(0), 1), new(Child(0), 2)]) };
        Assert.Equal(CabinetError.DoorsOverlap, CabinetValidator.Validate(p, _document.Standards));
        p = p with { Doors = new([new(SectionId.New(), 1)]) };
        Assert.Equal(CabinetError.SectionNotFound, CabinetValidator.Validate(p, _document.Standards));
    }

    [Fact]
    public void Odd_thicknesses_give_whole_steps()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Board = new("B", 18.25m, true), DoorGap = 3.3m })));
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorCount(1, Child(1)));
        Assert.All(Doors, d => Assert.Equal(0m, d.Size.Width % 0.1m));
        Assert.All(Doors, d => Assert.Equal(0m, d.Size.Length % 0.1m));
        Assert.True(Doors[1].Bounds.Min.X - Doors[0].Bounds.Max.X >= 3.3m);
    }

    [Fact]
    public void Doors_have_at_most_two_decimals_and_whole_heights()
    {
        // Board 18.25, gap 3.3: half 9.125 - 1.65 = 7.475, so 0.005 is lost at each inner edge.
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Board = new("B", 18.25m, true), DoorGap = 3.3m })));
        TwoColumns();
        Do(new SetShelfCount(1, Child(0)));
        foreach (var row in ((Split)Root.Children[0].Section).Children.Select(c => c.Section.Id).ToList()) Do(new SetDoorCount(1, row));
        Assert.All(Doors, d => Assert.Equal(0m, d.Size.Length % 0.1m));
        Assert.All(Doors, d => Assert.Equal(0m, d.Bounds.Min.Z % 0.01m));

        // The lower one goes up to 360 - 1.65 = 358.35: from 2, rounded down, 356.3 high.
        Assert.Equal(356.3m, Doors[0].Size.Length);
    }

    // --- Inset

    [Fact]
    public void An_inset_door_is_inside_the_opening_and_flush_with_the_front()
    {
        // Opening 18 to 391 by 18 to 702, 2 on every side.
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorMount(Child(0), DoorMount.Inset));
        Assert.Equal(B(20m, 0m, 20m, 389m, 18m, 700m), Assert.Single(Doors).Bounds);
    }

    [Fact]
    public void Two_inset_doors_over_the_whole_front_have_the_gap_between_them()
    {
        // 20 to 780: (760 - 3) / 2 = 378.5. A loose shelf starts behind them, at 20.
        Do(new SetDoorMount(null, DoorMount.Inset));
        Assert.Equal([B(20m, 0m, 20m, 398.5m, 18m, 700m), B(401.5m, 0m, 20m, 780m, 18m, 700m)], Doors.Select(d => d.Bounds));
    }

    [Fact]
    public void An_inset_door_in_front_of_a_board_is_refused()
    {
        Do(new SetShelfFixed(Of(PartRole.Shelf).Id, true));
        Assert.Equal(CabinetError.DoorsDoNotFit, _document.Execute(new SetDoorMount(null, DoorMount.Inset)));
        Do(new SetShelfFixed(Of(PartRole.Shelf).Id, false));
        Do(new SetDoorMount(null, DoorMount.Inset));
        Assert.Equal(CabinetError.DoorsDoNotFit, _document.Execute(new SetShelfFixed(Of(PartRole.Shelf).Id, true)));
    }

    [Fact]
    public void An_inset_door_that_is_too_small_is_refused()
    {
        Do(new SetSectionSize(Child(0), 5m));
        Assert.Null(_document.Execute(new SetDoorCount(1, Child(0))));
        Assert.Equal(CabinetError.DoorsDoNotFit, _document.Execute(new SetDoorMount(Child(0), DoorMount.Inset)));
    }

    // --- Hinges

    [Fact]
    public void Without_a_choice_nothing_is_drilled()
    {
        Assert.All(_document.Parts, p => Assert.Empty(Holes(p)));
        Assert.Equal("", Hardware);
    }

    // Left door: 2 to 398.5, 2 to 718. Cup center 5 + 17.5 = 22.5 from the edge: x = 24.5. Heights 102 and 618.
    // Next to the cup: x = 34, 22.5 above and below. Plate: 37 from the front, 16 above and below.
    [Fact]
    public void A_hinge_is_drilled_into_the_door_and_the_side_at_the_same_height()
    {
        UseHinges();
        Assert.Equal(
            [
                new(new(24.5m, 0m, 102m), Axis.Y, false, 12.5m, 35m, false),
                new(new(34m, 0m, 79.5m), Axis.Y, false, 11m, 8m, false),
                new(new(34m, 0m, 124.5m), Axis.Y, false, 11m, 8m, false),
                new(new(24.5m, 0m, 618m), Axis.Y, false, 12.5m, 35m, false),
                new(new(34m, 0m, 595.5m), Axis.Y, false, 11m, 8m, false),
                new(new(34m, 0m, 640.5m), Axis.Y, false, 11m, 8m, false),
            ], Holes(Doors[0]));
        Assert.Equal(
            [
                new(new(18m, 37m, 86m), Axis.X, false, 12m, 5m, false), new(new(18m, 37m, 118m), Axis.X, false, 12m, 5m, false),
                new(new(18m, 37m, 602m), Axis.X, false, 12m, 5m, false), new(new(18m, 37m, 634m), Axis.X, false, 12m, 5m, false),
            ], Holes(Of(PartRole.LeftSide)));
        Assert.Equal("HingeFull 4", Hardware);
        Assert.Empty(Notices);
    }

    [Fact]
    public void The_right_door_is_the_mirror_image()
    {
        // 401.5 to 798: cup at 798 - 22.5 = 775.5, next to it 766. The right side begins at 782.
        UseHinges();
        Assert.Equal([775.5m, 766m, 766m], Holes(Doors[1]).Take(3).Select(h => h.Start.X));
        Assert.All(Holes(Of(PartRole.RightSide)), h => Assert.Equal((782m, true), (h.Start.X, h.IsPositive)));
    }

    [Theory]
    [InlineData(DoorSide.Left, 24.5, PartRole.LeftSide)]
    [InlineData(DoorSide.Right, 775.5, PartRole.RightSide)]
    public void A_single_door_opens_to_the_chosen_side(DoorSide side, double cup, PartRole board)
    {
        UseHinges();
        Do(new SetDoorCount(1));
        Do(new SetDoorHinges(null, side));
        Assert.Equal((decimal)cup, Holes(Doors[0])[0].Start.X);
        Assert.Equal(4, Holes(Of(board)).Count);
        Assert.Empty(Holes(Of(board == PartRole.LeftSide ? PartRole.RightSide : PartRole.LeftSide)));
    }

    [Theory]
    [InlineData(720, 2)]   // 716: 516 between the outer ones
    [InlineData(904, 2)]   // 900: 700
    [InlineData(904.1, 3)]
    [InlineData(1604, 3)]  // 1600: 1400
    [InlineData(2004, 4)]  // 2000: 1800
    [InlineData(2404, 5)]  // 2400: 2200
    public void High_doors_have_more_hinges(double height, int count)
    {
        UseHinges();
        Do(new SetHeight((decimal)height));
        Assert.Equal($"HingeFull {2 * count}", Hardware);
    }

    [Fact]
    public void Hinges_are_spread_evenly()
    {
        // 1600 high, from 2: 102, 802, 1502.
        UseHinges();
        Do(new SetHeight(1604m));
        Assert.Equal([102m, 802m, 1502m], Holes(Doors[0]).Where(h => h.Diameter == 35m).Select(h => h.Start.Z));
    }

    [Fact]
    public void A_short_door_has_its_hinges_at_a_quarter_of_its_height()
    {
        // 200 high, from 2: less than three times 100, so at 50 and 150.
        Do(new SetShelfCount(0));
        UseHinges();
        Do(new SetHeight(204m));
        Assert.Equal([52m, 152m], Holes(Doors[0]).Where(h => h.Diameter == 35m).Select(h => h.Start.Z));
        Assert.Equal(CabinetError.HingesDoNotFit, _document.Execute(new SetHeight(100m)));
    }

    [Fact]
    public void A_door_on_a_divider_needs_another_hinge()
    {
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorHinges(Child(0), DoorSide.Right));
        UseHinges();
        Assert.Equal("HingeHalf 2", Hardware);

        // Door 2 to 398.5: cup at 376. The left face of the divider is at 391.
        Assert.Equal(376m, Holes(Doors[0])[0].Start.X);
        Assert.Equal([(391m, 37m, 86m, true), (391m, 37m, 118m, true), (391m, 37m, 602m, true), (391m, 37m, 634m, true)],
            Holes(Of(PartRole.Divider)).Select(h => (h.Start.X, h.Start.Y, h.Start.Z, h.IsPositive)));
    }

    [Fact]
    public void Plates_on_both_sides_of_a_divider_do_not_meet()
    {
        // Both are 12 deep in 18 mm. At the left face: the lower hinge 16 up, the upper one 16 down.
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorHinges(Child(0), DoorSide.Right));
        Do(new SetDoorCount(1, Child(1)));
        UseHinges();
        var holes = Holes(Of(PartRole.Divider));
        Assert.Equal([102m, 134m, 586m, 618m], holes.Where(h => h.Start.X == 391m).Select(h => h.Start.Z));
        Assert.Equal([86m, 118m, 602m, 634m], holes.Where(h => h.Start.X == 409m).Select(h => h.Start.Z));
        Assert.Equal([118m, 602m], Holes(Doors[0]).Where(h => h.Diameter == 35m).Select(h => h.Start.Z));
        Assert.Equal([102m, 618m], Holes(Doors[1]).Where(h => h.Diameter == 35m).Select(h => h.Start.Z));
    }

    [Fact]
    public void Plates_that_cannot_be_moved_apart_are_refused()
    {
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorHinges(Child(0), DoorSide.Right));
        Do(new SetDoorCount(1, Child(1)));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Joints = new() { OppositeShift = 1m } })));
        Assert.Equal(CabinetError.HingesDoNotFit, Set(new() { Type = HingeType.Cup }));
    }

    [Fact]
    public void An_inset_door_has_its_plate_behind_it()
    {
        // 37 + 18 = 55 from the front. The holes of the door are in its rear, at 18. Cup: 20 + 22.5 = 42.5.
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorMount(Child(0), DoorMount.Inset));
        UseHinges();
        Assert.Equal("HingeInset 2", Hardware);
        Assert.Equal(new Point3(42.5m, 18m, 120m), Holes(Doors[0])[0].Start);
        Assert.Equal([(55m, 104m), (55m, 136m), (55m, 584m), (55m, 616m)],
            Holes(Of(PartRole.LeftSide)).Select(h => (h.Start.Y, h.Start.Z)));
    }

    [Fact]
    public void An_inset_door_that_is_rounded_down_still_hangs_at_the_right()
    {
        // 373 wide, gap 2.02 on both sides: 368.96, rounded down to 368.9, so the right gap is 2.08.
        TwoColumns();
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDoorMount(Child(0), DoorMount.Inset));
        Do(new SetDoorHinges(Child(0), DoorSide.Right));
        Assert.Null(Set(new() { Type = HingeType.Cup, InsetGap = 2.02m }));
        Assert.Equal("HingeInset 2", Hardware);
    }

    [Fact]
    public void A_door_without_a_board_behind_its_edge_is_reported_and_not_drilled()
    {
        Do(new SetDoorCount(3));
        UseHinges();
        Assert.Equal([FittingNoticeKind.HingeWithoutBoard], Notices);
        Assert.Equal([6, 0, 6], Doors.Select(d => Holes(d).Count));
        Assert.Equal("HingeFull 4", Hardware);
    }

    [Fact]
    public void A_shelf_next_to_a_hinge_is_reported()
    {
        // The lower space is 60 high, so the shelf is at 78 to 96. The hinge is at 102.
        UseHinges();
        Assert.Empty(Notices);
        Do(new SetSectionSize(Child(0), 60m));
        Assert.Equal([FittingNoticeKind.HingeMeetsShelf, FittingNoticeKind.HingeMeetsShelf], Notices);
        Assert.All(FittingBuilder.FindNotices(_document.Parts, _document.Parameters, _document.Standards),
            n => Assert.Equal(Of(PartRole.Shelf).Id, n.Other!.Id));

        // 137 is exactly 35 above the hinge.
        Do(new SetSectionSize(Child(0), 119m));
        Assert.Empty(Notices);
        Do(new SetSectionSize(Child(0), 118.9m));
        Assert.Equal(2, Notices.Count);
        Do(new SetSectionSize(Child(0), 31m));
        Assert.Empty(Notices); // 49 to 67
        Do(new SetSectionSize(Child(0), 31.1m));
        Assert.Equal(2, Notices.Count);
    }

    [Fact]
    public void A_shelf_in_another_column_is_not_in_the_way()
    {
        TwoColumns();
        Do(new SetShelfCount(1, Child(1)));
        Do(new SetSectionSize(((Split)Root.Children[1].Section).Children[0].Section.Id, 70m));
        Do(new SetDoorCount(1, Child(0)));
        UseHinges();
        Assert.Empty(Notices);
    }

    [Fact]
    public void Pins_avoid_the_plates()
    {
        // Rows start at 86, where the plate has a hole: that pin hole is left out, its neighbors stay.
        UseHinges();
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with
        {
            Fittings = new() { Pins = PinMode.Row, PinRowStart = 86m, PinEndDistance = 0m },
        })));
        var pins = Of(PartRole.LeftSide).Calculated.OfType<Hole>().Where(h => h.Purpose == HolePurpose.ShelfPin)
            .Select(h => OperationGeometry.Place(Of(PartRole.LeftSide), h)).Where(h => h.Start.Y == 37m).Select(h => h.Start.Z).ToList();
        Assert.DoesNotContain(86m, pins);
        Assert.DoesNotContain(118m, pins);
        Assert.Contains(150m, pins);
        Assert.Equal(4, Holes(Of(PartRole.LeftSide)).Count);
    }

    [Fact]
    public void A_hinge_that_meets_a_joint_is_refused()
    {
        // The dowels of the fixed shelf are at 360, 8 wide, 37 from the front. The hinge in the middle of the door is at
        // 360 as well, and its plate has holes 5 wide at 356 and 364.
        Do(new SetShelfFixed(Of(PartRole.Shelf).Id, true));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Joints = new() { Shelf = JointType.Dowel } })));
        Assert.Equal(CabinetError.HingesDoNotFit, Set(new() { Type = HingeType.Cup, PlateSpacing = 8m, MaxSpacing = 258m }));
    }

    [Theory]
    [InlineData("hingeCupDepth", 18.5)]
    [InlineData("hingePlateDepth", 18.5)]
    [InlineData("hingePlateFront", 558)]
    [InlineData("hingeCupDistance", 390)]
    [InlineData("hingeScrewSpacing", 700)]
    public void Hinges_that_do_not_fit_are_refused(string field, double value) =>
        Assert.Equal(CabinetError.HingesDoNotFit, Set(HingeStandards.Fields.Single(f => f.Name == field)
            .Write(new() { Type = HingeType.Cup }, (decimal)value)));

    [Theory]
    [InlineData("hingeCupDiameter", 0)]
    [InlineData("hingeMaxSpacing", 49)]
    [InlineData("doorInsetGap", -1)]
    [InlineData("hingeEnd", 1000.01)]
    [InlineData("hingeEnd", 99.999)]
    public void Impossible_measurements_are_refused(string field, double value) =>
        Assert.Equal(CabinetError.StandardInvalid, Set(HingeStandards.Fields.Single(f => f.Name == field).Write(new(), (decimal)value)));

    [Fact]
    public void Every_measurement_is_its_own()
    {
        Assert.Equal(15, HingeStandards.Fields.Select(f => f.Name).Distinct().Count());
        foreach (var field in HingeStandards.Fields)
        {
            var changed = field.Write(new HingeStandards(), 7.25m);
            Assert.Equal([field.Name], HingeStandards.Fields.Where(f => f.Read(changed) == 7.25m).Select(f => f.Name));
        }

        Assert.Empty(HingeStandards.Fields.Select(f => f.Name)
            .Intersect(JointStandards.Fields.Select(f => f.Name).Concat(FittingStandards.Fields.Select(f => f.Name))));
    }

    [Fact]
    public void Odd_measurements_are_rounded_to_two_decimals()
    {
        Assert.Null(Set(new() { Type = HingeType.Cup, ScrewSpacing = 45.07m, PlateSpacing = 32.03m, CupDiameter = 35.01m }));
        Assert.All(Doors.SelectMany(d => d.Calculated.OfType<Hole>()), h => Assert.Equal((0m, 0m), (h.U.Offset % 0.01m, h.V.Offset % 0.01m)));
    }

    [Fact]
    public void Hinges_are_shown_by_what_is_in_their_holes()
    {
        UseHinges();
        var shapes = FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards);
        Assert.Equal(4, shapes.Count);
        Assert.Equal([Doors[0].Id, Of(PartRole.LeftSide).Id], shapes[0].Parts);
        Assert.Equal([new(new(24.5m, -12.5m, 102m), Axis.Y, 12.5m, 35m), new(new(34m, -11m, 79.5m), Axis.Y, 11m, 8m),
                new(new(34m, -11m, 124.5m), Axis.Y, 11m, 8m), new(new(6m, 37m, 86m), Axis.X, 12m, 5m), new(new(6m, 37m, 118m), Axis.X, 12m, 5m)],
            shapes[0].Cylinders);
    }

    // --- Legs

    [Fact]
    public void Front_legs_are_behind_the_plinth()
    {
        // 50 + 18 + 15 = 83.
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Base = BaseType.LegsAndPlinth } })));
        IEnumerable<(decimal, decimal)> Legs() => FittingBuilder.Legs(_document.Parameters, _document.Standards);
        Assert.Equal([(50m, 83m), (50m, 510m), (750m, 83m), (750m, 510m)], Legs());
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Base = BaseType.LegsAndPlinth, LegInset = 100m } })));
        Assert.Equal([(100m, 100m), (100m, 460m), (700m, 100m), (700m, 460m)], Legs());
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Base = BaseType.Legs } })));
        Assert.Equal([(50m, 50m), (50m, 510m), (750m, 50m), (750m, 510m)], Legs());
    }
}
