using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Media3D;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Rendering;
using Xunit;
using Axis = Furniture.Core.Parts.Axis;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;

namespace Furniture.App.Tests;

/// <summary>Hole colors, fittings, bands, grain and linked selection, in a cabinet of 800 x 720 x 560.</summary>
public class MarkTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new Furniture.Storage.RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private static Part Of(MainViewModel vm, PartRole role) => vm.Parts.First(p => p.Slot.Role == role);

    private Part Of(PartRole role) => Of(_vm, role);

    private static void UseDowels(MainViewModel vm) =>
        vm.TopBottomJoint = vm.JointOptions.First(o => o.Type == JointType.Dowel);

    private MarkViewModel Mark(string id) => _vm.MarkItems.Single(m => m.Id == id);

    // --- Legend

    [Fact]
    public void The_legend_has_a_row_for_everything_with_a_color_of_its_own()
    {
        Assert.Equal(["Own holes", "Dowels", "Screws", "Cams", "Shelf pins", "Hinges", "Slides", "Fittings", "Edge bands", "Grain"],
            _vm.MarkItems.Select(m => m.Name));
        Assert.Equal(10, _vm.MarkItems.Select(m => m.Color).Distinct().Count());
        Assert.Equal(["Grain"], _vm.MarkItems.Where(m => !m.IsShown).Select(m => m.Name));
    }

    [Fact]
    public void A_kind_of_hole_can_be_switched_off_and_on()
    {
        Mark("MarkDowel").IsShown = false;
        Assert.Equal([HolePurpose.Dowel], _vm.Marks.HiddenPurposes);
        Assert.False(_vm.Marks.Shows(HardwareKind.Dowel));
        Assert.True(_vm.Marks.Shows(HardwareKind.Confirmat));
        Assert.True(_vm.Marks.Shows(HardwareKind.Leg));
        Mark("MarkDowel").IsShown = true;
        Assert.Empty(_vm.Marks.HiddenPurposes);
    }

    [Fact]
    public void Bands_and_grain_can_be_switched()
    {
        Assert.Equal((true, false), (_vm.Marks.ShowBands, _vm.Marks.ShowGrain));
        Mark("MarkBands").IsShown = false;
        Mark("MarkGrain").IsShown = true;
        Assert.Equal((false, true), (_vm.Marks.ShowBands, _vm.Marks.ShowGrain));
    }

    [Fact]
    public void The_legend_does_not_change_the_project()
    {
        foreach (var mark in _vm.MarkItems) mark.IsShown = !mark.IsShown;
        Assert.False(_vm.UndoCommand.CanExecute(null));
        Assert.DoesNotContain("*", _vm.Title);
    }

    [Fact]
    public void Fittings_follow_the_cabinet_and_can_be_switched_off()
    {
        Assert.Empty(_vm.FittingShapes);
        UseDowels(_vm);

        // 3 at each of 4 ends.
        Assert.Equal(12, _vm.FittingShapes.Count);
        _vm.Depth.BeginEdit();
        _vm.Depth.Text = "900";
        _vm.Depth.EndEdit();

        // 37 to 863 = 826, so 3 spaces and 4 dowels.
        Assert.Equal(16, _vm.FittingShapes.Count);
        Mark("MarkFittings").IsShown = false;
        Assert.Empty(_vm.FittingShapes);
        _vm.UndoCommand.Execute(null);
        Assert.Empty(_vm.FittingShapes);
        Mark("MarkFittings").IsShown = true;
        Assert.Equal(12, _vm.FittingShapes.Count);
    }

    // --- Shapes

    private static (double, double, double, double, double, double) Extent(MeshGeometry3D mesh)
    {
        var p = mesh.Positions!;
        return (Math.Round(p.Min(v => v.X), 1), Math.Round(p.Min(v => v.Y), 1), Math.Round(p.Min(v => v.Z), 1),
            Math.Round(p.Max(v => v.X), 1), Math.Round(p.Max(v => v.Y), 1), Math.Round(p.Max(v => v.Z), 1));
    }

    private static double Volume(MeshGeometry3D mesh)
    {
        var sum = 0.0;
        for (var i = 0; i < mesh.Indices!.Count; i += 3)
        {
            var (a, b, c) = (mesh.Positions![mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            sum += (double)a.X * ((double)b.Y * c.Z - (double)b.Z * c.Y) - (double)a.Y * ((double)b.X * c.Z - (double)b.Z * c.X)
                + (double)a.Z * ((double)b.X * c.Y - (double)b.Y * c.X);
        }

        return sum / 6;
    }

    [Theory]
    [InlineData(Axis.X, 9.7, 15.7, 25.7, 40.3, 24.3, 34.3)]
    [InlineData(Axis.Y, 5.7, 19.7, 25.7, 14.3, 50.3, 34.3)]
    [InlineData(Axis.Z, 5.7, 15.7, 29.7, 14.3, 24.3, 60.3)]
    public void A_fitting_is_a_closed_cylinder_a_little_larger_than_its_hole(
        Axis axis, double x1, double y1, double z1, double x2, double y2, double z2)
    {
        var mesh = PartMeshFactory.CreateFittings(
            [new(HardwareKind.Dowel, new([]), new([new Cylinder(new(10m, 20m, 30m), axis, 30m, 8m)]), new([]))])!;
        Assert.Equal((x1, y1, z1, x2, y2, z2), Extent(mesh));
        Assert.Equal(12 / 2.0 * 4.3 * 4.3 * Math.Sin(2 * Math.PI / 12) * 30.6, Volume(mesh), 0.5);
    }

    [Fact]
    public void Without_fittings_there_is_no_shape() => Assert.Null(PartMeshFactory.CreateFittings([]));

    [Fact]
    public void Holes_are_drawn_by_purpose()
    {
        UseDowels(_vm);
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.AddHoleCommand.Execute(null);
        int Count(HolePurpose? p) => PartMeshFactory.CreateHoles([Of(PartRole.LeftSide)], p)?.Positions!.Count ?? 0;
        Assert.Equal(6 * Count(HolePurpose.Own), Count(HolePurpose.Dowel)); // 3 at the bottom and 3 at the top
        Assert.Equal(7 * Count(HolePurpose.Own), Count(null));
        Assert.Equal(0, Count(HolePurpose.Cam));
    }

    [Fact]
    public void A_band_is_on_its_edge_inside_the_finished_size()
    {
        // The left side has a 1 mm band in front only.
        var band = PartMeshFactory.CreateBands([Of(PartRole.LeftSide)])!;
        Assert.Equal((0, 0, 0, 18, 1, 720), Extent(band));
        Assert.Equal(18 * 1 * 720, Volume(band), 1);
    }

    [Theory]
    [InlineData(PartEdge.Back, 0, 559, 0, 18, 560, 720)]
    [InlineData(PartEdge.Start, 0, 0, 0, 18, 560, 1)]
    [InlineData(PartEdge.End, 0, 0, 719, 18, 560, 720)]
    public void Each_edge_has_its_own_band(PartEdge edge, double x1, double y1, double z1, double x2, double y2, double z2)
    {
        var band = new EdgeBand("1 mm", 1m);
        var part = Of(PartRole.LeftSide) with
        {
            Banding = edge switch
            {
                PartEdge.Back => new(Back: band), PartEdge.Start => new(Start: band), _ => new(End: band),
            },
        };
        Assert.Equal((x1, y1, z1, x2, y2, z2), Extent(PartMeshFactory.CreateBands([part])!));
    }

    [Fact]
    public void A_door_has_bands_on_four_edges()
    {
        // 716 x 396.5 with 1 mm bands. They meet in the corners, so each is drawn over its whole edge.
        var door = Of(PartRole.Door);
        var band = PartMeshFactory.CreateBands([door])!;
        Assert.Equal((double)(18m * (2 * 716m + 2 * 396.5m)), Volume(band), 5);
        Assert.Equal((2, -18, 2, 398.5, 0, 718), Extent(band));
    }

    [Fact]
    public void A_groove_cuts_through_the_band()
    {
        _vm.SelectPart(Of(PartRole.Bottom).Id);
        _vm.AddGrooveCommand.Execute(null);
        _vm.OperationChoices.Single(c => c.Id == "GrooveFrom").Selected =
            _vm.OperationChoices.Single(c => c.Id == "GrooveFrom").Options.Single(o => o.Name == "Left");

        // Across the board, so it comes out in the band: 4 wide and 8 deep.
        Assert.Equal(764 * 18 - 4 * 8, Volume(PartMeshFactory.CreateBands([Of(PartRole.Bottom)])!), 1);
    }

    [Fact]
    public void Parts_without_bands_or_grain_have_none()
    {
        Assert.Null(PartMeshFactory.CreateBands([Of(PartRole.Back)]));
        Assert.Null(PartMeshFactory.CreateGrain([Of(PartRole.LeftSide) with { Grain = GrainDirection.None }]));
    }

    [Theory]
    [InlineData(GrainDirection.AlongLength, 432, 40)] // 60 % of 720, heads 40
    [InlineData(GrainDirection.AlongWidth, 40, 336)] // 60 % of 560
    public void The_grain_is_an_arrow_on_both_faces(GrainDirection grain, double height, double depth)
    {
        var p = PartMeshFactory.CreateGrain([Of(PartRole.LeftSide) with { Grain = grain }])!.Positions!;
        Assert.Equal(height, p.Max(v => v.Z) - p.Min(v => v.Z), 0.1);
        Assert.Equal(depth, p.Max(v => v.Y) - p.Min(v => v.Y), 0.1);
        Assert.Equal((-0.5f, 18.5f), (p.Min(v => v.X), p.Max(v => v.X)));
    }

    [Fact]
    public void The_highlight_surrounds_the_hole_or_groove()
    {
        var part = Of(PartRole.LeftSide);
        var hole = new Hole(OperationId.New(), PartFace.High, new(100m), new(37m), 8m, 12m);
        Assert.Equal((5.5, 32.5, 95.5, 18.5, 41.5, 104.5), Extent(PartMeshFactory.CreateHighlight(part, hole)));
        Assert.Equal((-0.5, 32.5, 95.5, 18.5, 41.5, 104.5),
            Extent(PartMeshFactory.CreateHighlight(part, hole with { Depth = null })));
        var groove = new Groove(OperationId.New(), PartFace.High, true, new(10m), 4m, 8m);
        Assert.Equal((9.5, 9.5, -0.5, 18.5, 14.5, 720.5), Extent(PartMeshFactory.CreateHighlight(part, groove)));
    }

    // --- Linked selection

    [Fact]
    public void A_calculated_hole_can_be_selected_but_not_changed()
    {
        UseDowels(_vm);
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.SelectedJointItem = _vm.JointHoles[2];
        Assert.Equal(_vm.JointHoles[2].Id, _vm.SelectedOperationId);
        Assert.Null(_vm.SelectedOperationItem);
        Assert.False(_vm.IsHoleSelected);
        Assert.Empty(_vm.OperationChoices);
        Assert.False(_vm.RemoveOperationCommand.CanExecute(null));
    }

    [Fact]
    public void Only_one_hole_is_selected()
    {
        UseDowels(_vm);
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.AddHoleCommand.Execute(null);
        Assert.Null(_vm.SelectedJointItem);
        _vm.SelectedJointItem = _vm.JointHoles[0];
        Assert.Null(_vm.SelectedOperationItem);
        _vm.SelectedOperationItem = _vm.Operations[0];
        Assert.Null(_vm.SelectedJointItem);
        Assert.True(_vm.IsHoleSelected);
    }

    [Fact]
    public void Clicking_a_hole_selects_it_and_its_part()
    {
        UseDowels(_vm);
        var side = Of(PartRole.LeftSide);
        _vm.SelectOperation(side.Id, side.JointHoles[1].Id);
        Assert.Equal((side.Id, side.JointHoles[1].Id), (_vm.SelectedPartId!.Value, _vm.SelectedOperationId!.Value));
        Assert.Equal(side.JointHoles[1].Id, _vm.SelectedJointItem?.Id);
        Assert.Equal(MarkColors.Of(HolePurpose.Dowel).ToString(), _vm.SelectedJointItem?.Color);

        _vm.SelectPart(side.Id);
        Assert.Null(_vm.SelectedOperationId);
    }

    [Fact]
    public void Another_part_or_a_lost_hole_ends_the_selection()
    {
        UseDowels(_vm);
        var side = Of(PartRole.LeftSide);
        _vm.SelectOperation(side.Id, side.JointHoles[1].Id);
        _vm.TopBottomJoint = _vm.JointOptions.First(o => o.Type == JointType.None);
        Assert.Null(_vm.SelectedOperationId);
    }

    [Fact]
    public void A_change_of_something_else_keeps_the_selection()
    {
        UseDowels(_vm);
        var side = Of(PartRole.LeftSide);
        _vm.SelectOperation(side.Id, side.JointHoles[1].Id);
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        _vm.Width.EndEdit();
        Assert.Equal(side.JointHoles[1].Id, _vm.SelectedOperationId);
    }

    [Fact]
    public void The_real_list_and_the_selection_follow_each_other() => Ui.Run(vm =>
    {
        UseDowels(vm);
        var list = new ListBox { DataContext = vm };
        list.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("JointHoles"));
        list.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty,
            new Binding("SelectedJointItem") { Mode = BindingMode.TwoWay });
        var side = Of(vm, PartRole.LeftSide);
        vm.SelectOperation(side.Id, side.JointHoles[1].Id);
        Assert.Equal(1, list.SelectedIndex);
        list.SelectedIndex = 3;
        Assert.Equal(side.JointHoles[3].Id, vm.SelectedOperationId);
        vm.AddHoleCommand.Execute(null);
        Assert.Equal(-1, list.SelectedIndex);
        vm.SelectOperation(Of(vm, PartRole.Bottom).Id, Of(vm, PartRole.Bottom).JointHoles[0].Id);
        Assert.Equal(0, list.SelectedIndex);
        vm.SelectPart(null);
        Assert.Equal(-1, list.SelectedIndex);
    });

    // --- 3D view

    private static CabinetView Show(MainViewModel vm) => new()
    {
        Parts = vm.Parts, Fittings = vm.FittingShapes, Marks = vm.Marks, SelectedPart = vm.SelectedPartId,
        SelectedOperation = vm.SelectedOperationId, HiddenParts = vm.HiddenParts,
    };

    [Fact]
    public void Fittings_are_shown_as_long_as_one_of_their_parts_is() => Ui.Run(vm =>
    {
        UseDowels(vm);
        var view = Show(vm);
        Assert.Equal(12, view.ShownFittings.Count);
        Assert.Single(view.FittingsGroup.Children);

        // Without the left side, its dowels stick out of top and bottom.
        view.HiddenParts = new HashSet<PartId> { Of(vm, PartRole.LeftSide).Id };
        Assert.Equal(12, view.ShownFittings.Count);
        view.HiddenParts = new HashSet<PartId> { Of(vm, PartRole.LeftSide).Id, Of(vm, PartRole.Top).Id };
        Assert.Equal(9, view.ShownFittings.Count);
        view.HiddenParts = null;
        view.Marks = vm.Marks with { HiddenPurposes = new HashSet<HolePurpose> { HolePurpose.Dowel } };
        Assert.Empty(view.FittingsGroup.Children);
        view.Marks = vm.Marks;
        Assert.Single(view.FittingsGroup.Children);
        view.IsIsolated = true;
        Assert.Empty(view.FittingsGroup.Children);
    });

    [Fact]
    public void The_selected_hole_stands_out_if_it_is_shown() => Ui.Run(vm =>
    {
        UseDowels(vm);
        var side = Of(vm, PartRole.LeftSide);
        vm.SelectOperation(side.Id, side.JointHoles[0].Id);
        var view = Show(vm);
        Assert.Equal(side.JointHoles[0].Id, view.Highlighted?.Operation.Id);
        Assert.Single(view.HighlightGroup.Children);
        view.Marks = vm.Marks with { HiddenPurposes = new HashSet<HolePurpose> { HolePurpose.Dowel } };
        Assert.Empty(view.HighlightGroup.Children);
        view.Marks = vm.Marks;
        Assert.Single(view.HighlightGroup.Children);
        view.HiddenParts = new HashSet<PartId> { side.Id };
        Assert.Empty(view.HighlightGroup.Children);
        view.HiddenParts = null;
        view.SelectedPart = Of(vm, PartRole.RightSide).Id;
        Assert.Empty(view.HighlightGroup.Children);
        view.SelectedPart = side.Id;
        view.SelectedOperation = null;
        Assert.Empty(view.HighlightGroup.Children);
    });

    [Fact]
    public void Hiding_everything_draws_only_the_parts_and_their_edges() => Ui.Run(vm =>
    {
        UseDowels(vm);
        var view = Show(vm);
        var before = view.PartsGroup.Children.Count; // parts, dowel holes, bands, outline
        Assert.Equal(vm.Parts.Count + 3, before);
        view.Marks = new ViewMarks(new HashSet<HolePurpose> { HolePurpose.Dowel }, false, false);
        Assert.Equal(vm.Parts.Count + 1, view.PartsGroup.Children.Count);
        view.Marks = view.Marks with { ShowGrain = true };
        Assert.Equal(vm.Parts.Count + (vm.Parts.Any(p => p.Grain != GrainDirection.None) ? 2 : 1), view.PartsGroup.Children.Count);
    });

    [Fact]
    public void A_real_click_finds_the_hole_the_part_or_nothing() => Ui.Run(vm =>
    {
        UseDowels(vm);
        var side = Of(vm, PartRole.LeftSide);
        vm.SelectPart(side.Id);
        vm.IsolatePartCommand.Execute(null);
        var view = Show(vm);
        view.IsIsolated = true;
        CabinetViewTests.InWindow(view, () =>
        {
            view.Kind = ViewKind.Right; // looks at the face with the holes
            CabinetViewTests.Wait(500);
            var clicks = new List<string>();
            view.OperationClicked += (part, operation) => clicks.Add($"hole {side.JointHoles.ToList().FindIndex(h => h.Id == operation)}");
            view.PartClicked += part => clicks.Add(part is null ? "nothing" : "part");
            Point At(double x, double y, double z) => view.CreateProjection()!.Project(new Point3D(x, y, z))!.Value;

            var hole = OperationGeometry.Place(side, side.JointHoles[1]).Start;
            view.Click(At((double)hole.X, (double)hole.Y, (double)hole.Z));
            view.Click(At(18, 200, 400));
            view.Click(At(18, -60, 400));
            view.Marks = vm.Marks with { HiddenPurposes = new HashSet<HolePurpose> { HolePurpose.Dowel } };
            CabinetViewTests.Wait(300);
            view.Click(At((double)hole.X, (double)hole.Y, (double)hole.Z));
            Assert.Equal(["hole 1", "part", "nothing", "part"], clicks);
        });
    });

    [Fact]
    public void Zoom_to_fit_includes_the_legs() => Ui.Run(vm =>
    {
        vm.BaseChoice = vm.BaseOptions.First(o => o.Name == "Legs");
        var view = Show(vm);
        CabinetViewTests.InWindow(view, () =>
        {
            view.Kind = ViewKind.Front;
            CabinetViewTests.Wait(300);

            // -100 to 720, so the middle is at 310.
            var camera = (HelixToolkit.Wpf.SharpDX.ProjectionCamera)view.Viewport.Camera!;
            Assert.Equal(310, (camera.Position + camera.LookDirection).Z, 0.01);
        });
    });
}
