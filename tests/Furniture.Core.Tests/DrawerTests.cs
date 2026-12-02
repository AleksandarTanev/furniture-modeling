using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Worked out by hand for 800 x 720 x 560, 18 mm board, 16 mm boxes, 8 mm bottoms, with the example measurements.</summary>
public class DrawerTests
{
    private readonly CabinetDocument _document = new(
        new CabinetParameters(800m, 720m, 560m) { Interior = SectionTree.WithShelves(0) }, WorkshopStandards.Default);

    private SectionId Root => _document.Parameters.Interior.Id;

    private SectionId Child(int i) => ((Split)_document.Parameters.Interior).Children[i].Section.Id;

    private Part Of(PartRole role, int index = 0, SectionId? section = null) =>
        _document.Parts.Single(p => p.Slot == new PartSlot(role, index, section ?? Root));

    private Part Body(PartRole role) => _document.Parts.Single(p => p.Slot == new PartSlot(role));

    private List<Part> Fronts => _document.Parts.Where(p => p.Kind == PartKind.DrawerFront).ToList();

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    private CabinetError? Set(DrawerStandards drawers) =>
        _document.Execute(new SetStandards(_document.Standards with { Drawers = drawers }));

    private void UseSlides() => Assert.Null(Set(new() { Type = SlideType.Side }));

    private static Box B(decimal x1, decimal y1, decimal z1, decimal x2, decimal y2, decimal z2) => new(new(x1, y1, z1), new(x2, y2, z2));

    private static List<PlacedHole> Holes(Part part, HolePurpose purpose) => part.Calculated.OfType<Hole>()
        .Where(h => h.Purpose == purpose).Select(h => OperationGeometry.Place(part, h)).ToList();

    private string Hardware => string.Join(", ", FittingBuilder.Hardware(
        _document.Parts, _document.Parameters, _document.Standards).Select(h => $"{h.Kind} {h.Quantity} {h.Length}".TrimEnd()));

    // --- Sizes

    // Fronts over 2 to 718: 716 - 2 * 3 = 710, / 3 = 236.6, the last one 236.8. Width 796.
    [Fact]
    public void Three_fronts_share_the_whole_front()
    {
        Do(new SetDrawerCount(Root, 3));
        Assert.Equal([B(2m, -18m, 2m, 798m, 0m, 238.6m), B(2m, -18m, 241.6m, 798m, 0m, 478.2m), B(2m, -18m, 481.2m, 798m, 0m, 718m)],
            Fronts.Select(f => f.Bounds));
    }

    // Lowest box: from 18 + 15 = 33 to 238.6 - 25 = 213.6. Width 764 - 26 = 738, from 31. Slide: 560 - 3 - 5 = 552, so 550.
    [Fact]
    public void A_box_consists_of_two_sides_two_ends_and_a_bottom()
    {
        Do(new SetDrawerCount(Root, 3));
        Assert.Equal(B(31m, 0m, 33m, 47m, 550m, 213.6m), Of(PartRole.DrawerLeft).Bounds);
        Assert.Equal(B(753m, 0m, 33m, 769m, 550m, 213.6m), Of(PartRole.DrawerRight).Bounds);
        Assert.Equal(B(47m, 0m, 33m, 753m, 16m, 213.6m), Of(PartRole.DrawerBoxFront).Bounds);
        Assert.Equal(B(47m, 534m, 33m, 753m, 550m, 213.6m), Of(PartRole.DrawerBoxBack).Bounds);

        // Grooves 8 deep in 16, clearance 1: from 31 + 9 and 0 + 9. 10 above the lower edge.
        Assert.Equal(B(40m, 9m, 43m, 760m, 541m, 51m), Of(PartRole.DrawerBottom).Bounds);
        Assert.Equal(["Drawer 16", "Drawer bottom 8"], _document.Parts.Where(p => p.Drawer?.Number == 1 && p.Kind != PartKind.DrawerFront)
            .Select(p => p.Material.Name).Distinct());
    }

    [Fact]
    public void The_boxes_are_inside_the_opening_and_behind_their_fronts()
    {
        // Second: 241.6 + 15 to 478.2 - 25. Third: 481.2 + 15 to 702 - 25, 180.8 high.
        Do(new SetDrawerCount(Root, 3));
        Assert.Equal([(33m, 213.6m), (256.6m, 453.2m), (496.2m, 677m)],
            Enumerable.Range(0, 3).Select(i => Of(PartRole.DrawerLeft, i).Bounds).Select(b => (b.Min.Z, b.Max.Z)));
    }

    [Fact]
    public void Parts_have_bands_and_grain_where_they_are_seen()
    {
        Do(new SetDrawerCount(Root, 1));
        var band = _document.Standards.Band;
        Assert.Equal(EdgeBanding.All(band), Of(PartRole.DrawerFront).Banding);
        foreach (var role in new[] { PartRole.DrawerLeft, PartRole.DrawerRight, PartRole.DrawerBoxFront, PartRole.DrawerBoxBack })
        {
            Assert.Equal(new EdgeBanding(Back: band), Of(role).Banding);
            Assert.Equal(CabinetSide.Top, Of(role).SideOf(PartEdge.Back));
        }

        Assert.Equal(EdgeBanding.None, Of(PartRole.DrawerBottom).Banding);
        Assert.Equal((GrainDirection.AlongLength, Axis.Z), (Of(PartRole.DrawerFront).Grain, Of(PartRole.DrawerFront).Placement.LengthAxis));
    }

    [Fact]
    public void Equal_parts_are_one_row_of_the_part_list()
    {
        Do(new SetDrawerCount(Root, 2));
        var rows = PartList.From(_document.Parts, _document.Standards).Where(r => r.Kind >= PartKind.DrawerFront)
            .Select(r => $"{r.Kind} {r.Quantity} {r.Finished.Length:0.#}x{r.Finished.Width:0.#} {r.Cut.Length:0.#}x{r.Cut.Width:0.#}").ToList();

        // Fronts (716 - 3) / 2 = 356.5. Boxes: 33 to 358.5 - 25 = 333.5; 361.5 + 15 = 376.5 to 677. Both 300.5.
        Assert.Equal(["DrawerFront 2 356.5x796 354.5x794", "DrawerSide 4 550x300.5 550x299.5", "DrawerEnd 4 706x300.5 706x299.5",
            "DrawerBottom 2 720x532 720x532"], rows);
    }

    [Theory]
    [InlineData(560, 550)]
    [InlineData(558, 550)]
    [InlineData(557.9, 500)]
    [InlineData(800, 600)]
    [InlineData(258, 250)]
    public void The_longest_slide_that_fits_is_used(double depth, double length)
    {
        Do(new SetDrawerCount(Root, 1));
        Do(new SetDepth((decimal)depth));
        Assert.Equal((decimal)length, Of(PartRole.DrawerLeft).Size.Length);
    }

    [Fact]
    public void Without_a_slide_that_fits_drawers_are_refused()
    {
        Do(new SetDrawerCount(Root, 1));
        Assert.Equal(CabinetError.DrawersDoNotFit, _document.Execute(new SetDepth(257.9m)));
    }

    [Fact]
    public void A_back_in_a_groove_takes_room_from_the_drawers()
    {
        // Inside 560 - 10 - 4 = 546. 546 - 8 = 538, so 500.
        Do(new SetDrawerCount(Root, 1));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Back = BackType.Groove } })));
        Assert.Equal(500m, Of(PartRole.DrawerLeft).Size.Length);
    }

    [Fact]
    public void Inset_fronts_are_inside_the_opening_and_the_boxes_behind_them()
    {
        // 18 + 2 = 20 to 700: 680 - 3 = 677, / 2 = 338.5. Box from 18: 560 - 18 - 8 = 534, so 500.
        Do(new SetDrawerCount(Root, 2));
        Do(new SetDrawerFront(Root, DrawerFront.Inset));
        Assert.Equal([B(20m, 0m, 20m, 780m, 18m, 358.5m), B(20m, 0m, 361.5m, 780m, 18m, 700m)], Fronts.Select(f => f.Bounds));

        // 20 + 15 = 35 to 358.5 - 25 = 333.5.
        Assert.Equal(B(31m, 18m, 35m, 47m, 518m, 333.5m), Of(PartRole.DrawerLeft).Bounds);
    }

    [Fact]
    public void Inner_drawers_have_no_front_and_are_set_back()
    {
        // Cells (684 - 3) / 2 = 340.5. Box 33 to 358.5 - 25. From 30: 560 - 30 - 8 = 522, so 500.
        Do(new SetDrawerCount(Root, 2));
        Do(new SetDrawerFront(Root, DrawerFront.Inner));
        Assert.Empty(Fronts);
        Assert.Equal(B(31m, 30m, 33m, 47m, 530m, 333.5m), Of(PartRole.DrawerLeft).Bounds);
        Assert.Equal(10, _document.Parts.Count(p => p.Drawer is not null));
    }

    [Fact]
    public void Drawers_of_a_column_overlay_half_of_the_divider()
    {
        // Columns 18 to 391 and 409 to 782. Fronts 2 to 398.5 and 401.5 to 798. Box 373 - 26 = 347.
        Do(new SetDividerCount(Root, 1));
        Do(new SetDrawerCount(Child(0), 1));
        Do(new SetDrawerCount(Child(1), 1));
        Assert.Equal([(2m, 398.5m), (401.5m, 798m)], Fronts.Select(f => (f.Bounds.Min.X, f.Bounds.Max.X)));
        Assert.Equal((422m, 769m), (Of(PartRole.DrawerLeft, 0, Child(1)).Bounds.Min.X, Of(PartRole.DrawerRight, 0, Child(1)).Bounds.Max.X));
        Assert.Equal([1, 2], Fronts.Select(f => f.Drawer!.Number));
    }

    // --- Heights

    [Fact]
    public void Heights_can_be_exact_from_the_bottom()
    {
        // 710 - 140 = 570, half of it 285.
        Do(new SetDrawerCount(Root, 3));
        Do(new SetDrawerHeights(Root, new([null, null, 140m])));
        Assert.Equal([285m, 285m, 140m], Fronts.Select(f => f.Size.Length));
        Assert.Equal(718m, Fronts[2].Bounds.Max.Z);
        Do(new SetHeight(820m));
        Assert.Equal([335m, 335m, 140m], Fronts.Select(f => f.Size.Length));
    }

    [Fact]
    public void Changing_the_number_keeps_the_heights_that_remain()
    {
        Do(new SetDrawerCount(Root, 3));
        Do(new SetDrawerHeights(Root, new([300m, null, 140m])));
        Do(new SetDrawerCount(Root, 4));
        Assert.Equal([300m, null, 140m, null], _document.Parameters.Drawers[0].Heights);
        Do(new SetDrawerCount(Root, 1));
        Assert.Empty(_document.Parameters.Drawers[0].Heights);
        _document.Undo();
        Do(new SetDrawerCount(Root, 2));
        Assert.Equal([300m, null], _document.Parameters.Drawers[0].Heights);
    }

    [Fact]
    public void Automatic_heights_are_stored_in_one_way()
    {
        Do(new SetDrawerCount(Root, 2));
        Do(new SetDrawerHeights(Root, new([300m, null])));
        Do(new SetDrawerHeights(Root, new([null, null])));
        Assert.Empty(_document.Parameters.Drawers[0].Heights);
        Do(new SetDrawerHeights(Root, new([])));
    }

    [Theory]
    [InlineData(new[] { 300.0, 0.0 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { 300.0, 400.0 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { 300.0 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { -300.0, -1 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { 300.05, -1 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { 5001.0, -1 }, CabinetError.DrawerHeights)]
    [InlineData(new[] { 713.0, -1 }, CabinetError.DrawersDoNotFit)]
    [InlineData(new[] { 50.0, -1 }, CabinetError.DrawersDoNotFit)] // box: 33 to 27
    public void Impossible_heights_are_refused(double[] heights, CabinetError expected)
    {
        Do(new SetDrawerCount(Root, 2));
        Assert.Equal(expected, _document.Execute(new SetDrawerHeights(Root, new(heights.Select(h => h == -1 ? null : (decimal?)(decimal)h)))));
    }

    // --- Drawers and doors

    [Fact]
    public void Drawers_with_fronts_replace_the_doors_in_front_of_them()
    {
        Assert.Equal(2, _document.Parameters.DoorCount);
        Do(new SetDrawerCount(Root, 1));
        Assert.Empty(_document.Parameters.Doors);
        _document.Undo();
        Assert.Equal(2, _document.Parameters.DoorCount);
    }

    [Fact]
    public void Doors_of_other_spaces_stay()
    {
        Do(new SetDividerCount(Root, 1));
        Do(new SetDoorCount(1, Child(0)));
        Do(new SetDrawerCount(Child(1), 2));
        Assert.Equal(Child(0), Assert.Single(_document.Parameters.Doors).Section);
    }

    [Fact]
    public void Doors_in_front_of_drawers_make_them_inner_drawers()
    {
        Do(new SetDrawerCount(Root, 2));
        var id = Of(PartRole.DrawerLeft).Id;
        Do(new SetDoorCount(2));
        Assert.Equal(DrawerFront.Inner, _document.Parameters.Drawers[0].Front);
        Assert.Equal((2, id), (_document.Parameters.DoorCount, Of(PartRole.DrawerLeft).Id));
        Do(new SetDrawerFront(Root, DrawerFront.Overlay));
        Assert.Equal((0, 2), (_document.Parameters.DoorCount, Fronts.Count));
        Do(new SetDoorCount(0));
        Assert.Equal(DrawerFront.Overlay, _document.Parameters.Drawers[0].Front);
    }

    [Fact]
    public void More_inner_drawers_do_not_remove_the_doors()
    {
        Do(new SetDrawerCount(Root, 2));
        Do(new SetDoorCount(2));
        Do(new SetDrawerCount(Root, 3));
        Do(new SetDrawerHeights(Root, new([null, null, 200m])));
        Assert.Equal(2, _document.Parameters.DoorCount);
    }

    [Fact]
    public void Fronts_and_doors_at_the_same_place_are_not_valid()
    {
        var p = _document.Parameters with { Drawers = new([new(Root, 1, DrawerFront.Overlay, ValueList<decimal?>.Empty)]) };
        Assert.Equal(CabinetError.DoorsOverlap, CabinetValidator.Validate(p, _document.Standards));
        p = p with { DoorCount = 0 };
        Assert.Null(CabinetValidator.Validate(p, _document.Standards));
        p = p with { Drawers = new([p.Drawers[0], p.Drawers[0]]) };
        Assert.Equal(CabinetError.DoorsOverlap, CabinetValidator.Validate(p, _document.Standards));
    }

    [Fact]
    public void An_inset_door_needs_inner_drawers_behind_it()
    {
        Do(new SetDrawerCount(Root, 1));
        Do(new SetDoorCount(2));
        Do(new SetDoorMount(null, DoorMount.Inset));
        Assert.Equal(CabinetError.DoorsDoNotFit, Set(new() { InnerSetback = 17m }));
        Assert.Null(Set(new() { InnerSetback = 18m }));
    }

    // --- Sections

    [Fact]
    public void Drawers_need_an_undivided_space()
    {
        Do(new SetDividerCount(Root, 1));
        Assert.Equal(CabinetError.DrawersNeedSpace, _document.Execute(new SetDrawerCount(Root, 1)));
        Do(new SetDrawerCount(Child(0), 1));
        Assert.Equal(CabinetError.DrawersNeedSpace, _document.Execute(new SetShelfCount(1, Child(0))));
        Assert.Equal(CabinetError.SectionNotFound, _document.Execute(new SetDrawerCount(SectionId.New(), 1)));
        Assert.Equal(CabinetError.NoDrawers, _document.Execute(new SetDrawerFront(Child(1), DrawerFront.Inner)));
        Assert.Equal(CabinetError.NoDrawers, _document.Execute(new SetDrawerHeights(Child(1), new([]))));
    }

    [Theory]
    [InlineData(-1, CabinetError.InvalidCount)]
    [InlineData(51, CabinetError.TooManyDrawers)]
    [InlineData(int.MaxValue, CabinetError.TooManyDrawers)]
    [InlineData(16, CabinetError.DrawersDoNotFit)] // (716 - 45) / 16 = 41.9; the lowest box would be 33 to 18.9
    public void Impossible_numbers_are_refused(int count, CabinetError expected) =>
        Assert.Equal(expected, _document.Execute(new SetDrawerCount(Root, count)));

    [Fact]
    public void Drawers_disappear_with_their_section_and_return_while_typing()
    {
        Do(new SetDividerCount(Root, 1));
        Do(new SetDrawerCount(Child(1), 2));
        var ids = _document.Parts.Where(p => p.Drawer is not null).Select(p => p.Id).ToList();
        _document.BeginGroup();
        _document.Execute(new SetDividerCount(Root, 0));
        Assert.Empty(_document.Parameters.Drawers);
        _document.Execute(new SetDividerCount(Root, 2));
        _document.EndGroup();
        Assert.Equal(ids, _document.Parts.Where(p => p.Drawer is not null).Select(p => p.Id));
    }

    [Fact]
    public void A_narrow_space_has_no_room_for_drawers()
    {
        // 26 for the slides and 32 for the sides of the box.
        Do(new SetDividerCount(Root, 1));
        Do(new SetSectionSize(Child(0), 58m));
        Assert.Equal(CabinetError.DrawersDoNotFit, _document.Execute(new SetDrawerCount(Child(0), 1)));
    }

    // --- Drilling

    [Fact]
    public void Every_box_has_grooves_for_its_bottom()
    {
        Do(new SetDrawerCount(Root, 3));
        Box Groove(PartRole role) => OperationGeometry.Place(Of(role), Assert.Single(Of(role).Calculated.OfType<Groove>()));
        Assert.Equal(B(39m, 0m, 43m, 47m, 550m, 51.2m), Groove(PartRole.DrawerLeft));
        Assert.Equal(B(753m, 0m, 43m, 761m, 550m, 51.2m), Groove(PartRole.DrawerRight));
        Assert.Equal(B(47m, 8m, 43m, 753m, 16m, 51.2m), Groove(PartRole.DrawerBoxFront));
        Assert.Equal(B(47m, 534m, 43m, 753m, 542m, 51.2m), Groove(PartRole.DrawerBoxBack));
        Assert.All(_document.Parts, p => Assert.Empty(p.Calculated.OfType<Hole>()));
        Assert.Equal("", Hardware);
    }

    // Height 33 + 37 = 70. Slide from 3. Board: 3 + 34 = 37, then every 224 up to 553. Box: 3 + 45 = 48.
    [Fact]
    public void Slides_are_drilled_into_boards_and_boxes_at_the_same_height()
    {
        Do(new SetDrawerCount(Root, 3));
        UseSlides();
        Assert.Equal(
            [
                new(new(18m, 37m, 70m), Axis.X, false, 8m, 3m, false), new(new(18m, 261m, 70m), Axis.X, false, 8m, 3m, false),
                new(new(18m, 485m, 70m), Axis.X, false, 8m, 3m, false),
            ], Holes(Body(PartRole.LeftSide), HolePurpose.Slide).Take(3));
        Assert.Equal([70m, 293.6m, 533.2m], Holes(Body(PartRole.RightSide), HolePurpose.Slide).Select(h => h.Start.Z).Distinct());
        Assert.All(Holes(Body(PartRole.RightSide), HolePurpose.Slide), h => Assert.Equal((782m, true), (h.Start.X, h.IsPositive)));
        Assert.Equal(
            [
                new(new(31m, 48m, 70m), Axis.X, true, 8m, 3m, false), new(new(31m, 272m, 70m), Axis.X, true, 8m, 3m, false),
                new(new(31m, 496m, 70m), Axis.X, true, 8m, 3m, false),
            ], Holes(Of(PartRole.DrawerLeft), HolePurpose.Slide));
        Assert.All(Holes(Of(PartRole.DrawerRight), HolePurpose.Slide), h => Assert.Equal((769m, 70m, false), (h.Start.X, h.Start.Z, h.IsPositive)));
    }

    [Fact]
    public void Holes_beyond_the_end_of_the_slide_are_left_out()
    {
        // 250 long: 34 and 258 would be 1; only 34. Box: 45 and 269.
        Do(new SetDrawerCount(Root, 1));
        Do(new SetDepth(258m));
        UseSlides();
        Assert.Single(Holes(Body(PartRole.LeftSide), HolePurpose.Slide));
        Assert.Null(Set(new() { Type = SlideType.Side, SlideHoleSpacing = 214.5m })); // 248.5 + 1.5 = 250
        Assert.Equal(2, Holes(Body(PartRole.LeftSide), HolePurpose.Slide).Count);
        Assert.Null(Set(new() { Type = SlideType.Side, SlideHoleSpacing = 214.6m }));
        Assert.Single(Holes(Body(PartRole.LeftSide), HolePurpose.Slide));
    }

    // Screws 50 from the ends of the box front: 97 and 703. In the middle of its height: (33 + 213.6) / 2 = 123.3.
    [Fact]
    public void The_front_is_screwed_to_the_box()
    {
        Do(new SetDrawerCount(Root, 3));
        UseSlides();
        Assert.Equal([new(new(97m, 0m, 123.3m), Axis.Y, true, 16m, 4m, true), new(new(703m, 0m, 123.3m), Axis.Y, true, 16m, 4m, true)],
            Holes(Of(PartRole.DrawerBoxFront), HolePurpose.Screw));
        Assert.Equal([new(new(97m, 0m, 123.3m), Axis.Y, false, 10m, 2.5m, false), new(new(703m, 0m, 123.3m), Axis.Y, false, 10m, 2.5m, false)],
            Holes(Of(PartRole.DrawerFront), HolePurpose.Screw));
    }

    [Fact]
    public void Slides_are_counted_by_length()
    {
        Do(new SetDividerCount(Root, 1));
        Do(new SetDrawerCount(Child(0), 2));
        Do(new SetDrawerCount(Child(1), 3));
        Do(new SetDrawerFront(Child(1), DrawerFront.Inner));
        UseSlides();
        Assert.Equal("FrontScrew 4, Slides 3 500, Slides 2 550", Hardware);
    }

    [Fact]
    public void Drawers_on_both_sides_of_a_divider_do_not_drill_through_it()
    {
        // 8 + 8 = 16 in 18.
        Do(new SetDividerCount(Root, 1));
        Do(new SetDrawerCount(Child(0), 1));
        Do(new SetDrawerCount(Child(1), 1));
        UseSlides();
        Assert.Equal(6, Holes(Body(PartRole.Divider), HolePurpose.Slide).Count);
        Assert.Equal(CabinetError.DrawersDoNotFit, Set(new() { Type = SlideType.Side, SlideHoleDepth = 9.5m }));
    }

    [Fact]
    public void Slides_that_meet_a_hinge_are_refused()
    {
        // The plate of the hinge has holes at 86 and 118, 37 from the front. Inner drawer: box 33, slide 70; at 49 above it is 82.
        Do(new SetDrawerCount(Root, 1));
        Do(new SetDoorCount(2));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Hinges = new() { Type = HingeType.Cup } })));
        UseSlides();
        Assert.Equal(CabinetError.DrawersDoNotFit, Set(new() { Type = SlideType.Side, SlideHeight = 53m, SlideFirstHole = 4m }));
    }

    [Fact]
    public void Inner_drawers_next_to_a_hinge_are_reported()
    {
        // Two boxes: 33 to 333.5 and 376.5 to 677. Hinges at 102 and 618.
        Do(new SetDrawerCount(Root, 2));
        Do(new SetDoorCount(1));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Hinges = new() { Type = HingeType.Cup } })));
        var notices = FittingBuilder.FindNotices(_document.Parts, _document.Parameters, _document.Standards);
        Assert.Equal([Of(PartRole.DrawerLeft).Id, Of(PartRole.DrawerLeft, 1).Id], notices.Select(n => n.Other!.Id));
        Assert.All(notices, n => Assert.Equal(FittingNoticeKind.HingeMeetsShelf, n.Kind));
    }

    [Theory]
    [InlineData("slideHeight", 182)]
    [InlineData("slideHoleDepth", 16.5)]
    [InlineData("drawerGrooveDepth", 16)]
    [InlineData("drawerGrooveDistance", 175)]
    [InlineData("frontScrewDistance", 354)]
    [InlineData("frontPilotDepth", 18.5)]
    [InlineData("drawerBelow", 190)]
    [InlineData("slideWidth", 370)]
    public void Drawers_that_do_not_fit_are_refused(string field, double value)
    {
        Do(new SetDrawerCount(Root, 3));
        UseSlides();
        Assert.Equal(CabinetError.DrawersDoNotFit, Set(DrawerStandards.Fields.Single(f => f.Name == field)
            .Write(new() { Type = SlideType.Side }, (decimal)value)));
    }

    [Theory]
    [InlineData("slideLengthStep", 4)]
    [InlineData("slideHoleSpacing", 9)]
    [InlineData("slideMaxLength", 249)]
    [InlineData("drawerBelow", -1)]
    [InlineData("drawerGrooveDepth", 0)]
    [InlineData("drawerAbove", 1.005)]
    public void Impossible_measurements_are_refused(string field, double value) =>
        Assert.Equal(CabinetError.StandardInvalid, Set(DrawerStandards.Fields.Single(f => f.Name == field).Write(new(), (decimal)value)));

    [Fact]
    public void Every_measurement_is_its_own()
    {
        Assert.Equal(25, DrawerStandards.Fields.Select(f => f.Name).Distinct().Count());
        foreach (var field in DrawerStandards.Fields)
        {
            var changed = field.Write(new DrawerStandards(), 7.25m);
            Assert.Equal([field.Name], DrawerStandards.Fields.Where(f => f.Read(changed) == 7.25m).Select(f => f.Name));
        }

        Assert.Empty(DrawerStandards.Fields.Select(f => f.Name).Intersect(JointStandards.Fields.Select(f => f.Name)
            .Concat(FittingStandards.Fields.Select(f => f.Name)).Concat(HingeStandards.Fields.Select(f => f.Name))));
    }

    [Fact]
    public void Slides_and_screws_are_shown()
    {
        Do(new SetDrawerCount(Root, 3));
        Assert.Empty(FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards));
        UseSlides();
        var shapes = FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards);
        Assert.Equal((3, 6), (shapes.Count(s => s.Kind == HardwareKind.Slides), shapes.Count(s => s.Kind == HardwareKind.FrontScrew)));
        Assert.Equal([new(new(24.5m, 3m, 70m), Axis.Y, 550m, 13m), new(new(775.5m, 3m, 70m), Axis.Y, 550m, 13m)], shapes[0].Cylinders);
        Assert.Equal([new(new(97m, 0m, 123.3m), Axis.Y, 16m, 4m), new(new(97m, -10m, 123.3m), Axis.Y, 10m, 2.5m)], shapes[1].Cylinders);
    }

    [Fact]
    public void Box_materials_come_from_the_standards()
    {
        // 18 mm: ends 738 - 36 = 702. Bottom edge 18 - 8 + 1 = 11: 716 x 528.
        Do(new SetDrawerCount(Root, 1));
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with
        {
            DrawerBoard = new("Birch", 18m, true), DrawerBottom = new("Ply", 6m, false),
        })));
        Assert.Equal(702m, Of(PartRole.DrawerBoxFront).Size.Length);
        Assert.Equal((new PanelSize(716m, 528m), "Ply"), (Of(PartRole.DrawerBottom).Size, Of(PartRole.DrawerBottom).Material.Name));
        Assert.Equal(6.2m, Of(PartRole.DrawerLeft).Calculated.OfType<Groove>().Single().Width);
    }

    [Fact]
    public void A_part_of_a_drawer_can_have_its_own_material_and_name()
    {
        Do(new SetDrawerCount(Root, 2));
        Do(new SetPartName(Of(PartRole.DrawerFront).Id, "Cutlery"));
        Do(new SetPartMaterial(Of(PartRole.DrawerFront).Id, new("White 18", 18m, false)));
        Do(new SetWidth(900m));
        Assert.Equal(("Cutlery", "White 18"), (Of(PartRole.DrawerFront).Name, Of(PartRole.DrawerFront).Material.Name));
    }
}
