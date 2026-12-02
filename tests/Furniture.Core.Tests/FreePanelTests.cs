using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Editing;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Worked out by hand for the cabinet of section 5.3: 800 x 720 x 560, 18 mm board.
/// Left side x 0-18, bottom z 0-18, shelf x 19-781, y 20-560, z 351-369 (in the middle of the 684 inside).
/// </summary>
public class FreePanelTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static readonly Material Board = WorkshopStandards.Default.Board;

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private Part PartOf(FreePanel panel) => _document.Parts.Single(p => p.Id == panel.Id);

    /// <summary>400 × 300, lying, centered across the body, at its front, on the bottom.</summary>
    private FreePanel Panel() => new(PartId.New(), 400m, 300m, PanelOrientation.Lying, Board,
        new AxisAnchor(null, AnchorPoint.Center, AnchorPoint.Center, 0m),
        AxisAnchor.Body(0m),
        new AxisAnchor(Of(PartRole.Bottom).Id, AnchorPoint.High, AnchorPoint.Low, 0m));

    private FreePanel Add(FreePanel panel)
    {
        Assert.Null(_document.Execute(new SetFreePanel(panel)));
        return panel;
    }

    [Fact]
    public void A_panel_is_placed_by_its_anchors()
    {
        // Centered: 400 - 200 = 200 to 600. On the bottom: 18 to 36.
        var part = PartOf(Add(Panel()));
        Assert.Equal(new Box(new(200m, 0m, 18m), new(600m, 300m, 36m)), part.Bounds);
        Assert.Equal((PartKind.Panel, new PanelSize(400m, 300m), Board), (part.Kind, part.Size, part.Material));
        Assert.Equal(EdgeBanding.None, part.Banding);
        Assert.Equal(GrainDirection.AlongLength, part.Grain);
    }

    [Theory]
    [InlineData(PanelOrientation.Lying, 600, 300, 18)]
    [InlineData(PanelOrientation.Upright, 18, 300, 600)]
    [InlineData(PanelOrientation.Facing, 600, 18, 300)]
    public void A_panel_lies_as_chosen(PanelOrientation orientation, int x, int y, int z)
    {
        var panel = Add(Panel() with { Length = 600m, Orientation = orientation });
        var b = PartOf(panel).Bounds;
        Assert.Equal((x, y, z), ((int)(b.Max.X - b.Min.X), (int)(b.Max.Y - b.Min.Y), (int)(b.Max.Z - b.Min.Z)));
    }

    [Fact]
    public void A_panel_moves_with_the_part_it_is_attached_to()
    {
        var panel = Add(Panel() with { Z = new AxisAnchor(Of(PartRole.Shelf).Id, AnchorPoint.High, AnchorPoint.Low, 0m) });
        Assert.Equal(369m, PartOf(panel).Bounds.Min.Z);

        // 1000 × 920: centered at 500, so 300 to 700. Inside 920 - 36 = 884, shelf at 18 + (884 - 18) / 2 = 451 to 469.
        Assert.Null(_document.Execute(new SetWidth(1000m)));
        Assert.Null(_document.Execute(new SetHeight(920m)));
        Assert.Equal(new Box(new(300m, 0m, 469m), new(700m, 300m, 487m)), PartOf(panel).Bounds);
    }

    [Fact]
    public void A_part_that_a_panel_is_attached_to_cannot_be_removed()
    {
        Add(Panel() with { Z = new AxisAnchor(Of(PartRole.Shelf).Id, AnchorPoint.High, AnchorPoint.Low, 0m) });
        Assert.Equal(CabinetError.PanelPartMissing, _document.Execute(new SetShelfCount(0)));
        Assert.Single(_document.Parts, p => p.Kind == PartKind.Shelf);
    }

    [Fact]
    public void Panels_can_be_attached_to_panels_before_them_only()
    {
        var first = Add(Panel());
        var second = Add(Panel() with
        {
            Id = PartId.New(), Z = new AxisAnchor(first.Id, AnchorPoint.High, AnchorPoint.Low, 10m),
        });
        Assert.Equal(46m, PartOf(second).Bounds.Min.Z); // 36 + 10

        Assert.Equal(CabinetError.PanelPartMissing, _document.Execute(new SetFreePanel(first with
        {
            Z = new AxisAnchor(second.Id, AnchorPoint.High, AnchorPoint.Low, 0m),
        })));
        Assert.Equal(CabinetError.PanelPartMissing, _document.Execute(new RemoveFreePanel(first.Id)));

        Assert.Null(_document.Execute(new RemoveFreePanel(second.Id)));
        Assert.Null(_document.Execute(new RemoveFreePanel(first.Id)));
        Assert.DoesNotContain(_document.Parts, p => p.Kind == PartKind.Panel);
        Assert.Equal(CabinetError.PanelNotFound, _document.Execute(new RemoveFreePanel(first.Id)));
    }

    [Theory]
    [InlineData(0, 300, 0, CabinetError.PanelInvalid)]
    [InlineData(400, 300.05, 0, CabinetError.TooPrecise)]
    [InlineData(6000, 300, 0, CabinetError.TooLarge)]
    [InlineData(400, 300, 0.01, CabinetError.TooPrecise)]
    public void Wrong_sizes_and_positions_are_refused(double length, double width, double offset, CabinetError error)
    {
        var panel = Panel() with { Length = (decimal)length, Width = (decimal)width, X = AxisAnchor.Body((decimal)offset) };
        Assert.Equal(error, _document.Execute(new SetFreePanel(panel)));
        Assert.DoesNotContain(_document.Parts, p => p.Kind == PartKind.Panel);
    }

    [Fact]
    public void Adding_a_panel_is_one_undo_step_and_keeps_its_id()
    {
        var panel = Add(Panel());
        Assert.True(_document.Undo());
        Assert.DoesNotContain(_document.Parts, p => p.Id == panel.Id);
        Assert.True(_document.Redo());
        Assert.Contains(_document.Parts, p => p.Id == panel.Id);
    }

    [Fact]
    public void A_panel_is_in_the_part_list_and_has_a_drawing()
    {
        var panel = Add(Panel());
        Assert.Null(_document.Execute(new SetPartName(panel.Id, "Tray")));
        var row = Assert.Single(PartList.From(_document.Parts, _document.Standards), r => r.Kind == PartKind.Panel);
        Assert.Equal(("Tray", new PanelSize(400m, 300m), new PanelSize(400m, 300m)), (row.Name, row.Finished, row.Cut));
        Assert.Contains(PartDrawings.From(_document.Parts, _document.Standards), d => d.Parts.Contains(panel.Id));
    }

    // ---- Snapping ----

    private FreePanel Snap(FreePanel panel, Point3 origin, decimal tolerance, params Axis[] axes) =>
        FreePanels.Snap(panel, origin, axes, tolerance, _document.Parts, FreePanels.Body(_document.Parameters));

    [Fact]
    public void A_side_snaps_to_the_nearest_face_within_the_tolerance()
    {
        var panel = Add(Panel());

        // 17 is 1 from 18: the inside of the left side, and the left end of the bottom. At height 50 the panel
        // touches the side, so it is attached to the side. 50 is far from everything: it stays on the bottom (18),
        // 32 above it.
        var snapped = Snap(panel, new Point3(17m, 0m, 50m), 5m, Axis.X, Axis.Z);
        Assert.Equal(new AxisAnchor(Of(PartRole.LeftSide).Id, AnchorPoint.High, AnchorPoint.Low, 0m), snapped.X);
        Assert.Equal(new AxisAnchor(Of(PartRole.Bottom).Id, AnchorPoint.High, AnchorPoint.Low, 32m), snapped.Z);
        Assert.Equal(panel.Y, snapped.Y);

        Assert.Null(_document.Execute(new SetFreePanel(snapped)));
        Assert.Equal(new Point3(18m, 0m, 50m), PartOf(snapped).Bounds.Min);

        // 21 is nearer to the shelf, which begins at 19, than to 18.
        Assert.Equal(Of(PartRole.Shelf).Id, Snap(panel, new Point3(21m, 0m, 50m), 5m, Axis.X).X.Part);
    }

    [Fact]
    public void The_far_side_or_the_middle_of_the_panel_snaps_too()
    {
        // The right end at the inside of the right side (782): origin 782 - 400 = 382; wanted 383. The shelf ends at
        // 781, which is 2 away.
        var panel = Add(Panel() with { Z = AxisAnchor.Body(200m) });
        var right = Snap(panel, new Point3(383m, 0m, 200m), 5m, Axis.X);
        Assert.Equal(new AxisAnchor(Of(PartRole.RightSide).Id, AnchorPoint.Low, AnchorPoint.High, 0m), right.X);
        Assert.Null(_document.Execute(new SetFreePanel(right)));
        Assert.Equal(382m, PartOf(right).Bounds.Min.X);

        // Without doors, which have many points nearby. The middle on the middle of the shelf, back and bottom
        // (400): origin 200; wanted 199.5.
        Assert.Null(_document.Execute(new SetDoorCount(0)));
        var middle = Snap(panel with { Z = AxisAnchor.Body(300m) }, new Point3(199.5m, 0m, 300m), 5m, Axis.X).X;
        Assert.Equal((AnchorPoint.Center, AnchorPoint.Center, 0m), (middle.Target, middle.Own, middle.Offset));
    }

    [Fact]
    public void Without_a_face_nearby_a_panel_stays_attached_to_what_it_was()
    {
        // Its middle is attached to the middle of the body (400). At 123.4 its middle is at 323.4: 76.6 to the left,
        // rounded to 77, so it begins at 123.
        var panel = Add(Panel());
        Assert.Equal(new AxisAnchor(null, AnchorPoint.Center, AnchorPoint.Center, -77m), Snap(panel, new Point3(123.4m, 0m, 0m), 1m, Axis.X).X);

        // On the bottom (18), 30 higher: still attached to the bottom.
        Assert.Equal(new AxisAnchor(Of(PartRole.Bottom).Id, AnchorPoint.High, AnchorPoint.Low, 30m),
            Snap(panel, new Point3(200m, 0m, 48.2m), 1m, Axis.Z).Z);
    }

    [Fact]
    public void A_panel_does_not_snap_to_itself()
    {
        var panel = Add(Panel());
        var snapped = Snap(panel, new Point3(201m, 0m, 18m), 5m, Axis.X);
        Assert.NotEqual(panel.Id, snapped.X.Part);
    }
}
