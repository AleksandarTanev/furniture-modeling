using Furniture.Core.Cabinets;
using Furniture.Core.Checks;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Core.Templates;
using Xunit;

namespace Furniture.Core.Tests;

public class CheckTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private IReadOnlyList<CabinetWarning> Warnings => CabinetChecks.Find(_document.Parts, _document.Standards);

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    private void Set(WorkshopStandards s) => Assert.Null(_document.Execute(new SetStandards(s)));

    [Fact]
    public void A_normal_cabinet_has_no_warnings() => Assert.Empty(Warnings);

    [Fact]
    public void Everything_that_the_program_makes_has_no_warnings()
    {
        // Grooves for back and drawer bottoms, joints, pins, hinges, slides, corner dowels, inset doors and inner drawers.
        Set(_document.Standards with
        {
            Joints = new() { TopBottom = JointType.CamAndDowel, Shelf = JointType.Dowel, Divider = JointType.Confirmat },
            Fittings = new() { Back = BackType.Groove, Pins = PinMode.Around, Base = BaseType.SidesToFloor },
            Hinges = new() { Type = Doors.HingeType.Cup },
            Drawers = new() { Type = SlideType.Side, Corners = BoxCorners.Dowels },
        });
        // With pins and hinges, a hinge of the wardrobe is where a shelf rests: that is refused, see the next test.
        foreach (var template in CabinetTemplate.All.Where(t => t.Id != "wardrobe"))
        {
            var document = new CabinetDocument(template.Create(_document.Standards), _document.Standards);
            Assert.Empty(CabinetChecks.Find(document.Parts, document.Standards));
        }

        Do(new SetShelfCount(0));
        Do(new SetDividerCount(_document.Parameters.Interior.Id, 1));
        var columns = ((Split)_document.Parameters.Interior).Children;
        Do(new SetDrawerCount(columns[0].Section.Id, 2));
        Do(new SetDrawerFront(columns[0].Section.Id, DrawerFront.Inset));
        Do(new SetShelfCount(2, columns[1].Section.Id));
        Assert.Empty(Warnings);
    }

    // --- Sheets: 2800 x 2070. Sides have their grain along their length and a band on the front edge.

    [Theory]
    [InlineData(2800, 600, false)]
    [InlineData(2801, 600, true)]
    [InlineData(2000, 2071, false)] // 2071 wide with a 1 mm band: cut 2070
    [InlineData(2000, 2072, true)]
    public void A_part_larger_than_the_sheet_is_reported(double height, double depth, bool reported)
    {
        Do(new SetDoorCount(0));
        Do(new SetHeight((decimal)height));
        Do(new SetDepth((decimal)depth));
        var sides = Warnings.Where(w => w.Kind == WarningKind.LargerThanSheet && w.Part.Kind == PartKind.Side).ToList();
        Assert.Equal(reported ? 2 : 0, sides.Count);
    }

    [Fact]
    public void A_part_without_grain_may_be_turned()
    {
        // Sides 2000 x 2101, cut 2000 x 2100. With grain along 2000, 2100 is across the sheet: too wide. Turned, it fits.
        Do(new SetDoorCount(0));
        Do(new SetHeight(2000m));
        Do(new SetDepth(2101m));
        Assert.Equal(2, Warnings.Count(w => w.Part.Kind == PartKind.Side));
        Do(new SetPartGrain(Of(PartRole.LeftSide).Id, GrainDirection.AlongWidth));
        Assert.Equal([PartRole.RightSide], Warnings.Where(w => w.Part.Kind == PartKind.Side).Select(w => w.Part.Slot.Role));
        Set(_document.Standards with { Board = new("Plain", 18m, false) });
        Assert.DoesNotContain(Warnings, w => w.Part.Kind == PartKind.Side);
    }

    [Fact]
    public void The_size_of_the_sheet_is_a_standard()
    {
        Set(_document.Standards with { SheetLength = 700m });
        Assert.Contains(Warnings, w => w.Part.Kind == PartKind.Side);
        Assert.Equal(CabinetError.StandardInvalid, _document.Execute(new SetStandards(_document.Standards with { SheetWidth = 0m })));
        Assert.Equal(CabinetError.StandardInvalid, _document.Execute(new SetStandards(_document.Standards with { SheetWidth = 10.005m })));
    }

    // --- Holes. The left side gets dowels at 9 from the bottom, 37, 280 and 523 from the front, 12 deep, 8 wide.

    private Hole Own(decimal height, decimal fromFront, decimal diameter = 5m, decimal depth = 12m) =>
        new(OperationId.New(), PartFace.High, new(height), new(fromFront), diameter, depth);

    [Fact]
    public void An_own_hole_that_meets_a_joint_is_reported()
    {
        Set(_document.Standards with { Joints = new() { TopBottom = JointType.Dowel } });
        var hole = Own(15m, 37m);
        Do(new SetOperation(Of(PartRole.LeftSide).Id, hole));
        var warning = Assert.Single(Warnings);
        Assert.Equal((WarningKind.OperationsMeet, PartRole.LeftSide, hole.Id), (warning.Kind, warning.Part.Slot.Role, warning.Operation));
        Do(new SetOperation(Of(PartRole.LeftSide).Id, hole with { U = new(15.5m) }));
        Assert.Empty(Warnings); // 13 to 18, the dowel 5 to 13
    }

    [Fact]
    public void Own_holes_that_meet_each_other_are_both_reported()
    {
        var (a, b) = (Own(100m, 100m), Own(100m, 104m));
        Do(new SetOperation(Of(PartRole.LeftSide).Id, a));
        Do(new SetOperation(Of(PartRole.LeftSide).Id, b));
        Assert.Equal([a.Id, b.Id], Warnings.Select(w => w.Operation!.Value));
    }

    [Fact]
    public void Holes_on_both_faces_meet_only_if_they_are_deep_enough()
    {
        // 12 from the right face and 6 from the left face of 18: they touch, but do not meet.
        Do(new SetOperation(Of(PartRole.LeftSide).Id, Own(100m, 100m)));
        var other = Own(100m, 100m, depth: 6m) with { Face = PartFace.Low };
        Do(new SetOperation(Of(PartRole.LeftSide).Id, other));
        Assert.Empty(Warnings);
        Do(new SetOperation(Of(PartRole.LeftSide).Id, other with { Depth = 6.5m }));
        Assert.Equal(2, Warnings.Count);
    }

    [Fact]
    public void An_own_groove_that_meets_the_groove_of_the_back_is_reported()
    {
        Set(_document.Standards with { Fittings = new() { Back = BackType.Groove } });
        var groove = new Groove(OperationId.New(), PartFace.High, true, new(12m, true), 4m, 8m);
        Do(new SetOperation(Of(PartRole.LeftSide).Id, groove));
        Assert.Equal(groove.Id, Assert.Single(Warnings).Operation);
    }

    // --- Overlap

    [Fact]
    public void Parts_at_the_same_place_are_reported()
    {
        var parts = _document.Parts;
        var moved = parts.Select(p => p.Kind == PartKind.Shelf ? p with { Placement = p.Placement with { Origin = p.Placement.Origin with { Z = 700m } } } : p).ToList();
        var warning = Assert.Single(CabinetChecks.Find(moved, _document.Standards));
        Assert.Equal((WarningKind.PartsOverlap, PartRole.Top, PartRole.Shelf), (warning.Kind, warning.Part.Slot.Role, warning.Other!.Slot.Role));
    }

    [Fact]
    public void Touching_parts_do_not_overlap()
    {
        var parts = _document.Parts.Select(p => p.Kind == PartKind.Shelf
            ? p with { Placement = p.Placement with { Origin = p.Placement.Origin with { Z = 684m } } } : p).ToList();
        Assert.Empty(CabinetChecks.Find(parts, _document.Standards));
    }

    [Fact]
    public void What_is_in_a_groove_is_not_an_overlap_but_more_is()
    {
        Set(_document.Standards with { Fittings = new() { Back = BackType.Groove } });
        Assert.Empty(Warnings);
        var back = Of(PartRole.Back);
        var wider = _document.Parts.Select(p => p.Id == back.Id ? p with { Size = p.Size with { Length = p.Size.Length + 2m } } : p).ToList();
        // From 11 to 791: 1 beyond the groove of the right side, which ends at 782 + 8. Top and bottom have it in their grooves.
        var warning = Assert.Single(CabinetChecks.Find(wider, _document.Standards));
        Assert.Equal((PartRole.RightSide, PartRole.Back), (warning.Part.Slot.Role, warning.Other!.Slot.Role));
    }

    // --- Corner dowels

    [Fact]
    public void Box_corners_get_dowels_spread_over_the_height()
    {
        // Box 33 to 213.6: 63 and 183.6 are 120.6 apart, less than 150. Sides 16 thick: 31 to 47.
        Do(new SetShelfCount(0));
        var root = _document.Parameters.Interior.Id;
        Do(new SetDrawerCount(root, 3));
        Set(_document.Standards with { Drawers = new() { Corners = BoxCorners.Dowels } });
        var side = _document.Parts.Single(p => p.Slot == new PartSlot(PartRole.DrawerLeft, 0, root));
        var front = _document.Parts.Single(p => p.Slot == new PartSlot(PartRole.DrawerBoxFront, 0, root));
        Assert.Equal([(47m, 8m, 63m, 12m), (47m, 8m, 183.6m, 12m), (47m, 542m, 63m, 12m), (47m, 542m, 183.6m, 12m)],
            side.Calculated.OfType<Hole>().Select(h => OperationGeometry.Place(side, h)).Select(h => (h.Start.X, h.Start.Y, h.Start.Z, h.Depth))
                .Where(h => h.Depth == 12m).OrderBy(h => h.Y).ThenBy(h => h.Z));
        Assert.Equal([(47m, 63m, true, 20m), (47m, 183.6m, true, 20m), (753m, 63m, false, 20m), (753m, 183.6m, false, 20m)],
            front.Calculated.OfType<Hole>().Select(h => OperationGeometry.Place(front, h)).Select(h => (h.Start.X, h.Start.Z, h.IsPositive, h.Depth))
                .Where(h => h.Depth == 20m).OrderBy(h => h.X).ThenBy(h => h.Z));
        Assert.Equal("Dowel 24", string.Join(", ", FittingBuilder.Hardware(_document.Parts, _document.Parameters, _document.Standards)
            .Select(h => $"{h.Kind} {h.Quantity}")));
        Assert.Equal(24, FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards).Count);
    }

    [Theory]
    [InlineData(400, 3)] // 30 to 370: 340 / 150, so 3 spaces
    [InlineData(360, 2)] // 300 / 150
    [InlineData(360.1, 3)]
    public void Higher_boxes_get_more_dowels(double height, int spaces)
    {
        Do(new SetShelfCount(0));
        var root = _document.Parameters.Interior.Id;
        Do(new SetDrawerCount(root, 1));
        Set(_document.Standards with { Drawers = new() { Corners = BoxCorners.Dowels, Above = 669m - (decimal)height } });
        var box = _document.Parts.Single(p => p.Slot == new PartSlot(PartRole.DrawerLeft, 0, root)).Bounds;
        Assert.Equal((decimal)height, box.Max.Z - box.Min.Z);
        Assert.Equal(spaces + 1, DrawerBuilder.CornerHeights(DrawerLayout.For(_document.Parameters, _document.Standards)[0], _document.Standards.Drawers).Count);
    }

    [Fact]
    public void A_low_box_has_one_dowel_in_the_middle_of_each_corner()
    {
        Do(new SetShelfCount(0));
        var root = _document.Parameters.Interior.Id;
        Do(new SetDrawerCount(root, 1));
        Set(_document.Standards with { Drawers = new() { Corners = BoxCorners.Dowels, Above = 609m, CornerDowelEnd = 30m } });
        Assert.Equal([63m], DrawerBuilder.CornerHeights(DrawerLayout.For(_document.Parameters, _document.Standards)[0], _document.Standards.Drawers));
    }

    [Fact]
    public void A_corner_dowel_that_meets_the_groove_is_refused()
    {
        // The groove is 10 to 18.2 above the lower edge.
        Do(new SetShelfCount(0));
        Do(new SetDrawerCount(_document.Parameters.Interior.Id, 1));
        Assert.Equal(CabinetError.DrawersDoNotFit, _document.Execute(new SetStandards(_document.Standards with
        {
            Drawers = new() { Corners = BoxCorners.Dowels, CornerDowelEnd = 20m },
        })));
    }

    // --- Templates

    [Fact]
    public void Every_template_can_be_built_with_the_examples()
    {
        Assert.Equal(["baseCabinet", "wallCabinet", "bookcase", "chestOfDrawers", "wardrobe"], CabinetTemplate.All.Select(t => t.Id));
        foreach (var template in CabinetTemplate.All)
            Assert.Null(CabinetValidator.Validate(template.Create(WorkshopStandards.Default), WorkshopStandards.Default));
    }

    [Fact]
    public void The_base_cabinet_is_the_example_of_the_design_document()
    {
        var document = new CabinetDocument(CabinetTemplate.All[0].Create(WorkshopStandards.Default), WorkshopStandards.Default);
        Assert.Equal(PartList.From(_document.Parts, _document.Standards).Select(r => (r.Kind, r.Quantity, r.Finished)),
            PartList.From(document.Parts, document.Standards).Select(r => (r.Kind, r.Quantity, r.Finished)));
    }

    [Fact]
    public void The_wardrobe_has_shelves_hanging_room_and_drawers_behind_doors()
    {
        var p = CabinetTemplate.All.Single(t => t.Id == "wardrobe").Create(WorkshopStandards.Default);
        var document = new CabinetDocument(p, WorkshopStandards.Default);
        var parts = document.Parts;
        Assert.Equal((5 + 1, 1, 2), (parts.Count(x => x.Kind == PartKind.Shelf), parts.Count(x => x.Kind == PartKind.Divider),
            parts.Count(x => x.Kind == PartKind.Door)));
        Assert.Equal((3, DrawerFront.Inner), (p.Drawers[0].Count, p.Drawers[0].Front));
        Assert.Equal([Doors.DoorSide.Left, Doors.DoorSide.Right], parts.Where(x => x.Door is not null).Select(x => x.Door!.Hinges));

        // Columns of (1000 - 3 * 18) / 2 = 473. The drawers are below a fixed shelf, 700 above the bottom.
        var shelf = parts.Single(x => x.Kind == PartKind.Shelf && x.Bounds.Min.X > 500m);
        Assert.Equal((718m, 473m), (shelf.Bounds.Min.Z, shelf.Size.Length));
        Assert.True(parts.Where(x => x.Drawer is not null).All(x => x.Bounds.Max.Z <= 718m));
    }

    [Fact]
    public void A_template_whose_drilling_does_not_fit_is_refused()
    {
        var s = WorkshopStandards.Default with
        {
            Hinges = new() { Type = Doors.HingeType.Cup }, Fittings = new() { Pins = PinMode.Around },
        };
        Assert.Equal(CabinetError.PinsDoNotFit,
            Assert.Throws<CabinetCommandException>(() => CabinetTemplate.All.Single(t => t.Id == "wardrobe").Create(s)).Error);
        Assert.Null(CabinetValidator.Validate(CabinetTemplate.All.Single(t => t.Id == "wardrobe").Create(WorkshopStandards.Default),
            WorkshopStandards.Default));
    }

    [Fact]
    public void A_template_that_the_standards_do_not_allow_is_refused()
    {
        var s = WorkshopStandards.Default with { MaxDimension = 1000m };
        Assert.Equal(CabinetError.TooLarge,
            Assert.Throws<CabinetCommandException>(() => CabinetTemplate.All.Single(t => t.Id == "wardrobe").Create(s)).Error);
    }
}
