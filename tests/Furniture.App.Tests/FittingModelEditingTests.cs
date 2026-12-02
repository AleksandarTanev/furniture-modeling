using System.IO;
using System.Text;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Storage;
using HelixToolkit.Wpf.SharpDX;
using Xunit;

namespace Furniture.App.Tests;

public sealed class FittingModelEditingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly MemoryLibraryStore _library = new();
    private readonly MainViewModel _vm;

    /// <summary>One triangle, as an STL text file.</summary>
    private const string Triangle = """
        solid t
        facet normal 0 0 1
        outer loop
        vertex 0 0 0
        vertex 10 0 0
        vertex 0 10 0
        endloop
        endfacet
        endsolid t
        """;

    public FittingModelEditingTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(_folder, "recovery")), _library);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        System.IO.File.WriteAllText(path, text);
        return path;
    }

    private FittingModelsViewModel Open()
    {
        _vm.EditModelsCommand.Execute(null);
        return _dialogs.Models!;
    }

    private static FittingModelRow Row(FittingModelsViewModel models, HardwareKind kind) => models.Rows.Single(r => r.Kind == kind);

    [Fact]
    public void A_model_is_loaded_turned_and_applied_to_the_library_and_the_view()
    {
        var models = Open();
        Assert.Equal(Enum.GetValues<HardwareKind>().Length, models.Rows.Count);
        var hinge = Row(models, HardwareKind.HingeFull);
        Assert.Equal("simple shape", hinge.ModelName);

        models.Load(hinge, File("Hinge 110.stl", Triangle));
        Assert.Equal("", models.ErrorMessage);
        Assert.Equal("Hinge 110.stl: 1 triangles. Press Apply to see it.", models.Notice);
        hinge.Unit = FittingModelRow.Units.Single(u => u.Unit == ModelUnit.Centimeter);
        hinge.TurnZ = FittingModelRow.Turns[1];
        hinge.OffsetY = "-2.5";
        models.ApplyCommand.Execute(null);

        Assert.Equal("Saved in the library and shown in the cabinet.", models.Notice);
        var saved = Assert.Single(_library.Load().Models);
        Assert.Equal((HardwareKind.HingeFull, "Hinge 110.stl", ModelUnit.Centimeter, 1, new Point3(0m, -2.5m, 0m)),
            (saved.Kind, saved.Name, saved.Unit, saved.TurnZ, saved.Offset));
        Assert.Equal([saved], _vm.FittingModels);

        // The project does not change.
        Assert.False(_vm.IsModified);

        // Opened again, the window shows what was saved.
        var again = Row(Open(), HardwareKind.HingeFull);
        Assert.Equal(("Hinge 110.stl", "cm", "90°", "-2.5"), (again.ModelName, again.Unit.Name, again.TurnZ.Name, again.OffsetY));
    }

    [Theory]
    [InlineData("hinge.step", "solid")]
    [InlineData("hinge.stl", "solid t\nfacet\nvertex 0 0 0\nendfacet")]
    [InlineData("leg.obj", "v 0 0 0\nf 1 2 3")]
    public void A_file_that_cannot_be_shown_is_refused(string name, string text)
    {
        var models = Open();
        var row = Row(models, HardwareKind.Leg);
        models.Load(row, File(name, text));
        Assert.StartsWith(name + " cannot be used: ", models.ErrorMessage);
        Assert.False(row.HasModel);
    }

    [Fact]
    public void A_wrong_offset_saves_nothing_and_remove_goes_back_to_the_simple_shape()
    {
        var models = Open();
        var leg = Row(models, HardwareKind.Leg);
        models.Load(leg, File("leg.stl", Triangle));
        leg.OffsetX = "abc";
        models.ApplyCommand.Execute(null);
        Assert.Equal("Leg: a move must be a number from -1000 to 1000 mm, with at most two decimals.", models.ErrorMessage);
        Assert.Empty(_library.Load().Models);

        leg.OffsetX = "1000";
        models.ApplyCommand.Execute(null);
        Assert.Single(_library.Load().Models);

        models.RemoveCommand.Execute(leg);
        models.ApplyCommand.Execute(null);
        Assert.Empty(_library.Load().Models);
        Assert.Empty(_vm.FittingModels);
    }

    [Fact]
    public void A_change_by_another_window_is_not_overwritten()
    {
        var models = Open();
        var other = new MainViewModel(_dialogs, new RecoveryStore(Path.Combine(_folder, "other")), _library);
        other.EditModelsCommand.Execute(null);
        var otherModels = _dialogs.Models!;
        otherModels.Load(Row(otherModels, HardwareKind.Dowel), File("dowel.stl", Triangle));
        otherModels.ApplyCommand.Execute(null);

        models.Load(Row(models, HardwareKind.Leg), File("leg.stl", Triangle));
        models.ApplyCommand.Execute(null);
        Assert.NotEqual("", models.ErrorMessage);
        Assert.Equal([HardwareKind.Dowel], _library.Load().Models.Select(m => m.Kind));
    }

    /// <summary>The view draws a model once for each frame; a model that cannot be read keeps the simple shape.</summary>
    [Fact]
    public void The_view_draws_the_model_at_every_fitting() => Ui.Run(vm =>
    {
        var view = new CabinetView();
        CabinetViewTests.InWindow(view, () =>
        {
            var part = new PartId[] { PartId.New() };
            var frame = new FittingFrame(new(10m, 20m, 30m), Direction.PlusX, Direction.PlusY, Direction.PlusZ);
            var shapes = new List<FittingShape>
            {
                new(HardwareKind.Leg, new(part), new([new Cylinder(new(10m, 20m, 30m), Axis.Z, 100m, 30m)]), new([frame])),
                new(HardwareKind.Leg, new(part), new([new Cylinder(new(90m, 20m, 30m), Axis.Z, 100m, 30m)]), new([frame with { Origin = new(90m, 20m, 30m) }])),
                new(HardwareKind.Dowel, new(part), new([new Cylinder(new(0m, 0m, 0m), Axis.X, 30m, 8m)]), new([frame])),
            };
            view.Fittings = shapes;
            var leg = new FittingModel(HardwareKind.Leg, "leg.stl", ModelFormat.Stl, new ModelData(Encoding.UTF8.GetBytes(Triangle)));
            view.Models = [leg];

            var instanced = Assert.Single(view.FittingsGroup.Children.OfType<InstancingMeshGeometryModel3D>());
            Assert.Equal(2, instanced.Instances!.Count);
            Assert.Single(view.FittingsGroup.Children, c => c is MeshGeometryModel3D and not InstancingMeshGeometryModel3D);

            view.Models = [leg with { Data = new ModelData(Encoding.UTF8.GetBytes("solid broken")) }];
            Assert.Empty(view.FittingsGroup.Children.OfType<InstancingMeshGeometryModel3D>());
            Assert.Equal(2, view.FittingsGroup.Children.Count);
        });
    });
}
