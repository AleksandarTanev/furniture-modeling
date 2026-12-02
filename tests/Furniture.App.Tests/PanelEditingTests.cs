using System.IO;
using System.Windows;
using System.Windows.Media.Media3D;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Rendering;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

/// <summary>800 x 720 x 560 with 18 mm board: the bottom is z 0-18, the shelf z 351-369.</summary>
public class PanelEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private Part Panel => _vm.Parts.Single(p => p.Kind == PartKind.Panel);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    [Fact]
    public void A_new_panel_lies_on_the_bottom_and_is_selected()
    {
        _vm.AddPanelCommand.Execute(null);
        Assert.Equal(Panel.Id, _vm.SelectedPartId);
        Assert.True(_vm.IsPanelSelected);
        Assert.Equal(new Box(new(200m, 0m, 18m), new(600m, 300m, 36m)), Panel.Bounds);
        Assert.Equal(("400", "300"), (_vm.PanelLength.Text, _vm.PanelWidth.Text));
        Assert.Equal(["Left–right", "Front–back", "Height"], _vm.PanelAnchors.Select(a => a.Label));
        Assert.Equal("Bottom of the panel at the Top of Bottom, plus", _vm.PanelAnchors[2].Description);
        Assert.Equal("Middle of the panel at the Middle of the body, plus", _vm.PanelAnchors[0].Description);
        Assert.Contains(_vm.Tree, i => i.Part == Panel.Id && i.Name == "Panel 1");
    }

    [Fact]
    public void Size_position_and_how_it_lies_are_typed()
    {
        _vm.AddPanelCommand.Execute(null);
        Visit(_vm.PanelLength, "500");
        Visit(_vm.PanelAnchors[2].Offset, "100");
        Assert.Equal(new Box(new(150m, 0m, 118m), new(650m, 300m, 136m)), Panel.Bounds);

        _vm.PanelOrientation = _vm.OrientationOptions.Single(o => o.Value == PanelOrientation.Upright);
        Assert.Equal(new Box(new(391m, 0m, 118m), new(409m, 300m, 618m)), Panel.Bounds);

        // An invalid text is not applied, and the field shows the value again when it is left.
        Visit(_vm.PanelWidth, "abc");
        Assert.Equal("300", _vm.PanelWidth.Text);
    }

    [Fact]
    public void A_panel_can_have_a_material_of_any_thickness()
    {
        _vm.AddPanelCommand.Execute(null);
        var back = WorkshopStandards.Default.BackPanel;
        Assert.Contains(back, _vm.MaterialOptions);
        _vm.PartMaterial = back;
        Assert.Equal(3m, Panel.Bounds.Max.Z - Panel.Bounds.Min.Z);
    }

    [Fact]
    public void A_drag_snaps_and_is_one_undo_step()
    {
        _vm.AddPanelCommand.Execute(null);
        _vm.BeginPanelDrag(Panel.Id);

        // Up to 2 above the top of the shelf (369): it snaps onto it; across to 101, rounded to whole millimeters.
        _vm.DragPanel(new Point3(100.6m, 0m, 200m), [Axis.X, Axis.Z], 5m);
        _vm.DragPanel(new Point3(100.6m, 0m, 371m), [Axis.X, Axis.Z], 5m);
        _vm.EndPanelDrag();
        Assert.Equal(new Point3(101m, 0m, 369m), Panel.Bounds.Min);
        Assert.Contains("of Shelf 1", _vm.PanelAnchors[2].Description);
        Assert.Equal("0", _vm.PanelAnchors[2].Offset.Text);

        _vm.UndoCommand.Execute(null);
        Assert.Equal(new Point3(200m, 0m, 18m), Panel.Bounds.Min);
    }

    [Fact]
    public void A_panel_moves_with_the_part_it_is_attached_to()
    {
        _vm.AddPanelCommand.Execute(null);
        Visit(_vm.Height, "920");
        Assert.Equal(18m, Panel.Bounds.Min.Z);
        Visit(_vm.Width, "1000");
        Assert.Equal(300m, Panel.Bounds.Min.X);
    }

    [Fact]
    public void A_panel_is_removed_and_the_part_it_is_attached_to_is_kept()
    {
        _vm.AddPanelCommand.Execute(null);
        var id = Panel.Id;
        _vm.BeginPanelDrag(id);
        _vm.DragPanel(new Point3(200m, 0m, 370m), [Axis.Z], 5m);
        _vm.EndPanelDrag();

        _vm.SelectPart(_vm.Parts.Single(p => p.Kind == PartKind.Shelf).Id);
        _vm.RemoveSeparatorCommand.Execute(null);
        Assert.Contains(_vm.Parts, p => p.Kind == PartKind.Shelf);
        Assert.Equal("A panel is attached to this part. Attach the panel to something else, or remove it, first.", _vm.ErrorMessage);

        _vm.SelectPart(id);
        _vm.RemovePanelCommand.Execute(null);
        Assert.DoesNotContain(_vm.Parts, p => p.Kind == PartKind.Panel);
        Assert.False(_vm.IsPanelSelected);
    }

    [Theory]
    [InlineData(ViewKind.Front)]
    [InlineData(ViewKind.Perspective)]
    public void The_ray_through_a_point_of_the_view_passes_through_it(ViewKind kind)
    {
        var parts = CabinetBuilder.Build(new(800m, 720m, 560m), WorkshopStandards.Default);
        var corners = parts.SelectMany(Measurement.SnapPoints).Select(ViewProjection.ToPoint).ToList();
        var (look, up) = ViewCamera.DirectionOf(kind);
        var projection = new ViewProjection(ViewCamera.Fit(corners, look, up, kind != ViewKind.Perspective, new Size(800, 600)),
            new Size(800, 600));

        var point = new Point3D(123, 45, 678);
        var screen = projection.Project(point)!.Value;
        var onPlane = projection.OnPlane(screen, point, Axis.Y)!.Value;
        Assert.True((onPlane - point).Length < 1e-6, onPlane.ToString());

        // A pixel is a little more than a millimeter in an 800 wide view of an 800 wide cabinet with a margin.
        Assert.InRange(projection.MillimetersPerPixel(point), 0.5, 5);
    }

    [Fact]
    public void A_panel_is_dragged_in_the_real_view() => Ui.Run(vm =>
    {
        vm.AddPanelCommand.Execute(null);
        var panel = vm.Parts.Single(p => p.Kind == PartKind.Panel);
        var doors = vm.Parts.Where(p => p.Kind == PartKind.Door).Select(p => p.Id).ToHashSet();
        var view = new Furniture.App.Views.CabinetView { Parts = vm.Parts, HiddenParts = doors, SelectedPart = panel.Id };
        view.PanelDragStarted += vm.BeginPanelDrag;
        view.PanelDragged += vm.DragPanel;
        view.PanelDragEnded += vm.EndPanelDrag;
        CabinetViewTests.InWindow(view, () =>
        {
            view.Kind = ViewKind.Front;

            // Grab the front edge of the panel in the middle, once the camera has turned to the front. Finding the
            // panel under the mouse is the 3D library's hit test, which the click tests cover.
            CabinetViewTests.Wait(500);
            var projection = view.CreateProjection()!;
            view.BeginDrag(panel, new Point3D(400, 0, 27));

            // Move the mouse to where the top of the shelf would put it.
            var target = projection.Project(new Point3D(400, 0, 369 + 9 + 3))!.Value;
            view.Parts = vm.Parts;
            view.Drag(target);
            view.EndDrag();
        });

        // Seen from the front it moves across and up, not in depth, and the top of the shelf is near: it snaps there.
        var moved = vm.Parts.Single(p => p.Kind == PartKind.Panel);
        Assert.Equal((200m, 0m, 369m), (moved.Bounds.Min.X, moved.Bounds.Min.Y, moved.Bounds.Min.Z));
    });
}
