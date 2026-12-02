using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Worked out by hand for the cabinet of section 5.3: 800 x 720 x 560, 18 mm board.
/// Left side x 0-18, right side x 782-800, bottom z 0-18.
/// </summary>
public class PanelGroupTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static readonly Material Board = WorkshopStandards.Default.Board;

    private Part Of(PartRole role) => _document.Parts.Single(p => p.Slot.Role == role);

    private Box BoundsOf(PartId id) => _document.Parts.Single(p => p.Id == id).Bounds;

    private IReadOnlyList<FreePanel> Panels => _document.Parameters.FreePanels;

    /// <summary>400 × 300, lying, centered across the body (x 200-600), at its front, on the bottom (z 18-36).</summary>
    private FreePanel Add(decimal length = 400m, decimal width = 300m, PanelOrientation orientation = PanelOrientation.Lying,
        AxisAnchor? x = null, AxisAnchor? z = null)
    {
        var panel = new FreePanel(PartId.New(), length, width, orientation, Board,
            x ?? new AxisAnchor(null, AnchorPoint.Center, AnchorPoint.Center, 0m), AxisAnchor.Body(0m),
            z ?? new AxisAnchor(Of(PartRole.Bottom).Id, AnchorPoint.High, AnchorPoint.Low, 0m));
        Assert.Null(_document.Execute(new SetFreePanel(panel)));
        return panel;
    }

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    [Fact]
    public void Copies_get_new_ids_and_stay_exact()
    {
        var panel = Add();
        Do(new CopyFreePanels(panel.Id, Axis.X, 100m, 2));

        Assert.Equal(3, Panels.Count);
        Assert.Equal(3, Panels.Select(p => p.Id).Distinct().Count());
        Assert.Equal([200m, 300m, 400m], Panels.Select(p => BoundsOf(p.Id).Min.X));

        // Attached to the middle of the body: 1000 wide, the middle is 500, so 300, 400 and 500.
        Do(new SetWidth(1000m));
        Assert.Equal([300m, 400m, 500m], Panels.Select(p => BoundsOf(p.Id).Min.X));
    }

    [Fact]
    public void Copies_have_the_name_bands_and_holes_of_the_original()
    {
        var panel = Add();
        var hole = new Hole(OperationId.New(), PartFace.High, new(50m), new(40m), 5m, 10m);
        Do(new SetPartName(panel.Id, "Tray"));
        Do(new SetOperation(panel.Id, hole));
        Do(new SetPartBand(panel.Id, PartEdge.Front, new BandChoice(WorkshopStandards.Default.Band)));
        Do(new CopyFreePanels(panel.Id, Axis.Z, 50m, 1));

        var copy = _document.Parts.Single(p => p.Id == Panels[1].Id);
        Assert.Equal("Tray", copy.Name);
        Assert.Equal(WorkshopStandards.Default.Band, copy.Banding.Front);
        var copied = Assert.Single(copy.Operations.OfType<Hole>());
        Assert.NotEqual(hole.Id, copied.Id);
        Assert.Equal(hole with { Id = copied.Id }, copied);
        Assert.Equal(68m, copy.Bounds.Min.Z); // 18 + 50
    }

    [Fact]
    public void A_group_moves_and_is_copied_together()
    {
        var lead = Add();
        // 100 × 100 at the left front corner of the lead, lying on it.
        var small = Add(100m, 100m, x: AxisAnchor.Body(200m), z: AxisAnchor.Body(36m));
        Do(new JoinPanelGroup(small.Id, lead.Id, _document.Parts));
        Assert.Equal(new Point3(200m, 0m, 36m), BoundsOf(small.Id).Min);
        Assert.Equal(new AxisAnchor(lead.Id, AnchorPoint.Low, AnchorPoint.Low, 18m), Panels[1].Z);

        // The lead 100 to the right: the small one follows.
        Do(new SetFreePanel(Panels[0] with { X = Panels[0].X with { Offset = 100m } }));
        Assert.Equal(300m, BoundsOf(small.Id).Min.X);

        // A copy of the group 200 higher: the copy of the small one lies on the copy of the lead.
        Do(new CopyFreePanels(lead.Id, Axis.Z, 200m, 1));
        Assert.Equal(4, Panels.Count);
        Assert.Equal(Panels[2].Id, Panels[3].Z.Part);
        Assert.Equal((218m, 236m), (BoundsOf(Panels[2].Id).Min.Z, BoundsOf(Panels[3].Id).Min.Z));
    }

    [Fact]
    public void A_panel_leaves_its_group_where_it_is()
    {
        var lead = Add();
        var small = Add(100m, 100m, x: AxisAnchor.Body(250m), z: AxisAnchor.Body(36m));
        Do(new JoinPanelGroup(small.Id, lead.Id, _document.Parts));
        Do(new LeavePanelGroup(small.Id, _document.Parts));
        Assert.Equal(new FreePanel(small.Id, 100m, 100m, PanelOrientation.Lying, Board,
            AxisAnchor.Body(250m), AxisAnchor.Body(0m), AxisAnchor.Body(36m)), Panels.Single(p => p.Id == small.Id));

        Do(new SetFreePanel(Panels[0] with { X = Panels[0].X with { Offset = 100m } }));
        Assert.Equal(250m, BoundsOf(small.Id).Min.X);
    }

    [Fact]
    public void A_panel_cannot_join_a_group_that_moves_with_it()
    {
        var lead = Add();
        var small = Add(100m, 100m, z: new AxisAnchor(lead.Id, AnchorPoint.High, AnchorPoint.Low, 0m));
        Assert.Equal(CabinetError.PanelPartMissing, _document.Execute(new JoinPanelGroup(lead.Id, small.Id, _document.Parts)));
        Assert.Equal(CabinetError.PanelNotFound, _document.Execute(new JoinPanelGroup(lead.Id, lead.Id, _document.Parts)));
    }

    [Fact]
    public void A_panel_before_its_lead_in_the_list_moves_after_it()
    {
        var first = Add(100m, 100m, x: AxisAnchor.Body(100m), z: AxisAnchor.Body(300m));
        var lead = Add();
        Do(new JoinPanelGroup(first.Id, lead.Id, _document.Parts));
        Assert.Equal([lead.Id, first.Id], Panels.Select(p => p.Id));
        Assert.Equal(new Point3(100m, 0m, 300m), BoundsOf(first.Id).Min);
    }

    [Fact]
    public void A_mirror_image_is_attached_to_the_mirrored_part()
    {
        // Standing 100 right of the left side: x 118-136. Its mirror is 100 left of the right side: 664-682.
        var panel = Add(500m, 300m, PanelOrientation.Upright,
            x: new AxisAnchor(Of(PartRole.LeftSide).Id, AnchorPoint.High, AnchorPoint.Low, 100m));
        Do(new MirrorFreePanels(panel.Id, _document.Parts));

        var mirror = Panels[1];
        Assert.Equal(new AxisAnchor(Of(PartRole.RightSide).Id, AnchorPoint.Low, AnchorPoint.High, -100m), mirror.X);
        Assert.Equal(panel.Z, mirror.Z);
        var (a, b) = (BoundsOf(panel.Id), BoundsOf(mirror.Id));
        Assert.Equal((664m, 682m), (b.Min.X, b.Max.X));
        Assert.Equal((a.Min.Y, a.Max.Y, a.Min.Z, a.Max.Z), (b.Min.Y, b.Max.Y, b.Min.Z, b.Max.Z));

        // It follows the right side: 1000 wide, 982 - 100 = 882.
        Do(new SetWidth(1000m));
        Assert.Equal(882m, BoundsOf(mirror.Id).Max.X);
    }

    [Fact]
    public void Holes_and_bands_are_mirrored()
    {
        // Lying at x 200-600. A hole 10 from its left end; a band on the left end.
        var panel = Add(x: AxisAnchor.Body(150m));
        Do(new SetOperation(panel.Id, new Hole(OperationId.New(), PartFace.High, new(10m), new(40m), 5m, 10m)));
        Do(new SetPartBand(panel.Id, PartEdge.Start, new BandChoice(WorkshopStandards.Default.Band)));
        Do(new MirrorFreePanels(panel.Id, _document.Parts));

        // The original is x 150-550, so the hole is at 160. Mirrored: x 250-650, hole at 800 - 160 = 640.
        var (original, mirror) = (_document.Parts.Single(p => p.Id == panel.Id), _document.Parts.Single(p => p.Id == Panels[1].Id));
        Assert.Equal((250m, 650m), (mirror.Bounds.Min.X, mirror.Bounds.Max.X));
        var hole = OperationGeometry.Place(mirror, Assert.Single(mirror.Operations.OfType<Hole>()));
        Assert.Equal(new Point3(640m, 40m, 36m), hole.Start);
        Assert.Equal(160m, OperationGeometry.Place(original, original.Operations.OfType<Hole>().Single()).Start.X);
        Assert.Equal((null, WorkshopStandards.Default.Band), (mirror.Banding.Start, mirror.Banding.End));
    }

    [Fact]
    public void A_mirror_of_a_panel_attached_to_a_centered_part_stays_centered()
    {
        // The bottom is in the middle, so it is its own mirror image.
        var panel = Add(x: new AxisAnchor(Of(PartRole.Bottom).Id, AnchorPoint.Low, AnchorPoint.Low, 10m));
        Do(new MirrorFreePanels(panel.Id, _document.Parts));
        Assert.Equal(Of(PartRole.Bottom).Id, Panels[1].X.Part);
        Assert.Equal((28m, 772m), (BoundsOf(panel.Id).Min.X, BoundsOf(Panels[1].Id).Max.X)); // 18 + 10, 782 - 10
    }

    [Fact]
    public void Too_many_copies_are_refused()
    {
        var panel = Add();
        Assert.Equal(CabinetError.PanelInvalid, _document.Execute(new CopyFreePanels(panel.Id, Axis.X, 1m, FreePanel.MaxCount)));
        Assert.Equal(CabinetError.PanelInvalid, _document.Execute(new CopyFreePanels(panel.Id, Axis.X, 1m, 0)));
        Assert.Single(Panels);
    }
}
