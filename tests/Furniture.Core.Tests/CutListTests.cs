using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Core.Templates;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>The example of section 5.3 of the design document, worked out by hand.</summary>
public class CutListTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private CutList List => CutList.From(_document.Parts, _document.Parameters, _document.Standards);

    // Board 18, cut sizes: sides 2 x 720 x 559 = 804 960, top and bottom 2 x 764 x 559 = 854 152, shelf 762 x 539 = 410 718,
    // doors 2 x 714 x 394.5 = 563 346. Together 2 633 176 mm2, 7 parts. Back 796 x 716 = 569 936 mm2.
    [Fact]
    public void Materials_are_counted_by_cut_area()
    {
        Assert.Equal([("Board 18", 7, 2_633_176m), ("Back 3", 1, 569_936m)],
            List.Materials.Select(m => (m.Material.Name, m.Parts, m.Area)));
    }

    // Band 1 on the front edges: sides 2 x 720, top and bottom 2 x 764, shelf 762. Doors all around: 2 x (2 x 716 + 2 x 396.5).
    // 1440 + 1528 + 762 + 4450 = 8180 mm on 13 edges.
    [Fact]
    public void Bands_are_counted_by_finished_edge_length()
    {
        var band = Assert.Single(List.Bands);
        Assert.Equal(("Band 1", 13, 8180m), (band.Band.Name, band.Edges, band.Length));
    }

    [Fact]
    public void The_allowance_is_added_to_every_edge()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { BandAllowance = 20m })));
        Assert.Equal(8180m + 13 * 20m, List.Bands[0].Length);
        Assert.Equal(CabinetError.StandardInvalid, _document.Execute(new SetStandards(_document.Standards with { BandAllowance = -1m })));
    }

    [Fact]
    public void Edges_with_another_band_are_counted_apart()
    {
        // The left side gets Band 2 at its front: 720 move from Band 1 to Band 2.
        var side = _document.Parts.Single(p => p.Slot.Role == PartRole.LeftSide);
        Assert.Null(_document.Execute(new SetPartBand(side.Id, PartEdge.Front, new BandChoice(new EdgeBand("Band 2", 2m)))));
        Assert.Equal([("Band 1", 12, 7460m), ("Band 2", 1, 720m)], List.Bands.Select(b => (b.Band.Name, b.Edges, b.Length)).OrderBy(b => b.Name));
    }

    [Fact]
    public void Rows_are_those_of_the_part_list_and_hardware_is_included()
    {
        Assert.Equal(PartList.From(_document.Parts, _document.Standards), List.Rows);
        Assert.Empty(List.Hardware);
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Hinges = new() { Type = HingeType.Cup } })));
        Assert.Equal([(HardwareKind.HingeFull, 4)], List.Hardware.Select(h => (h.Kind, h.Quantity)));
    }

    [Fact]
    public void A_drawer_has_its_own_materials_in_the_totals()
    {
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDrawerCount(_document.Parameters.Interior.Id, 1)));
        Assert.Equal(["Board 18", "Drawer 16", "Drawer bottom 8", "Back 3"], List.Materials.Select(m => m.Material.Name));
    }

    // --- Hinges and shelf pins. Three hinges: 102, 360, 618. The shelf rests on a pin at 348.5, 37 from the front.
    // The plate of the middle one would have a hole at 344: 4.5 from the pin, both 5 wide. 1 lower it is 5.5 away.

    private void PinsAndThreeHinges(decimal clearance = 35m) => Assert.Null(_document.Execute(new SetStandards(_document.Standards with
    {
        Hinges = new() { Type = HingeType.Cup, MaxSpacing = 258m, Clearance = clearance },
        Fittings = new() { Pins = PinMode.Around },
    })));

    [Fact]
    public void A_hinge_moves_away_from_the_pin_that_a_shelf_rests_on()
    {
        PinsAndThreeHinges();
        var door = _document.Parts.First(p => p.Kind == PartKind.Door);
        Assert.Equal([102m, 359m, 618m], door.Calculated.OfType<Hole>().Where(h => h.Diameter == 35m).Select(h => OperationGeometry.Place(door, h).Start.Z));
        var notices = FittingBuilder.FindNotices(_document.Parts, _document.Parameters, _document.Standards);
        Assert.Equal([FittingNoticeKind.HingeMoved, FittingNoticeKind.HingeMoved], notices.Where(n => n.Kind == FittingNoticeKind.HingeMoved).Select(n => n.Kind));
        Assert.All(notices.Where(n => n.Kind == FittingNoticeKind.HingeMoved), n => Assert.Equal(-1m, n.Difference));

        // At 359 it is still near the shelf (351 to 369), which is reported as before.
        Assert.Equal(2, notices.Count(n => n.Kind == FittingNoticeKind.HingeMeetsShelf));
    }

    [Fact]
    public void A_hinge_that_may_not_move_far_enough_is_refused()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Pins = PinMode.Around } })));
        Assert.Equal(CabinetError.PinsDoNotFit, _document.Execute(new SetStandards(_document.Standards with
        {
            Hinges = new() { Type = HingeType.Cup, MaxSpacing = 258m, Clearance = 0m },
        })));
    }

    [Fact]
    public void The_wardrobe_can_have_pins_and_hinges()
    {
        var s = WorkshopStandards.Default with { Hinges = new() { Type = HingeType.Cup }, Fittings = new() { Pins = PinMode.Around } };
        var p = CabinetTemplate.All.Single(t => t.Id == "wardrobe").Create(s);
        var document = new CabinetDocument(p, s);
        Assert.Contains(FittingBuilder.FindNotices(document.Parts, p, s), n => n.Kind == FittingNoticeKind.HingeMoved);
    }
}
