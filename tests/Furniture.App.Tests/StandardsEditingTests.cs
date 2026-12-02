using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class StandardsEditingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly MemoryLibraryStore _library = new();
    private readonly MainViewModel _vm;

    public StandardsEditingTests() => _vm = Start();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private MainViewModel Start(ILibraryStore? library = null) =>
        new(_dialogs, new RecoveryStore(Path.Combine(_folder, "recovery")), library ?? _library);

    private FieldViewModel Field(string id) => _vm.StandardFields.Single(f => f.Id == id).Field;

    private Part Of(PartRole role, int index = 0) => _vm.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private static Material Find(MainViewModel vm, string name) => vm.BoardOptions.Single(m => m.Name == name);

    private static void Visit(FieldViewModel field, params string[] texts)
    {
        field.BeginEdit();
        foreach (var text in texts) field.Text = text;
        field.EndEdit();
    }

    private void AddToLibrary(params Material[] materials)
    {
        var library = _library.Load();
        _library.Save(library.Standards with { Materials = new(library.Standards.Materials.Concat(materials)) }, library.Version);
    }

    private static readonly Material Board16 = new("Board 16", 16m, true);

    [Fact]
    public void Changing_a_gap_recalculates_the_cabinet_and_can_be_undone()
    {
        Visit(Field("DoorGap"), "5");
        Assert.Contains(_vm.Rows, r => r.Finished == "716 × 395.5");
        Assert.True(_vm.IsModified);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("3", Field("DoorGap").Text);
        Assert.Contains(_vm.Rows, r => r.Finished == "716 × 396.5");
        Assert.False(_vm.IsModified);
    }

    public static TheoryData<string> FieldIds =>
        new("DoorGap", "DoorMargin", "ShelfWidthClearance", "ShelfDepthReduction", "BackMargin", "PreMilling", "BandAllowance", "SheetLength", "SheetWidth", "Kerf", "SheetTrim");

    [Theory]
    [MemberData(nameof(FieldIds))]
    public void Every_field_changes_exactly_its_own_rule(string id)
    {
        // A sheet must be larger than its trim on both edges.
        var value = id is "SheetLength" or "SheetWidth" ? "77" : "7";
        Visit(Field(id), value);
        Assert.Equal(value, Field(id).Text);
        Assert.Equal(1, _vm.StandardFields.Count(f => f.Field.Text == value));
        _vm.UndoCommand.Execute(null);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Typing_is_one_step_and_invalid_text_returns_to_the_old_value()
    {
        Visit(Field("DoorGap"), "1", "12");
        _vm.UndoCommand.Execute(null);
        Assert.Equal("3", Field("DoorGap").Text);
        Visit(Field("DoorGap"), "1", "x");
        Assert.Equal("3", Field("DoorGap").Text);
        Field("DoorGap").Text = "-1";
        Assert.StartsWith("Values must be", _vm.ErrorMessage);
    }

    [Fact]
    public void Another_board_recalculates_everything()
    {
        AddToLibrary(Board16);
        var vm = Start();
        vm.Board = Find(vm, "Board 16");
        Assert.Contains(vm.Rows, r => (r.Name, r.Finished, r.Thickness) == ("Top / bottom", "768 × 560", "16"));
        vm.UndoCommand.Execute(null);
        Assert.Equal("Board 18", vm.Board!.Name);
    }

    [Fact]
    public void Parts_that_lose_their_material_are_named()
    {
        AddToLibrary(Board16);
        var vm = Start();
        vm.SelectPart(vm.Parts[0].Id);
        vm.PartMaterial = vm.MaterialOptions.Single(m => m.Name == "Oak 18");
        vm.Board = Find(vm, "Board 16");
        Assert.Equal("Back to the default material, because the thickness changed: Left side.", vm.Notice);
        vm.UndoCommand.Execute(null);
        Assert.Equal("Oak 18", vm.Parts[0].Material.Name);
        Assert.Equal("", vm.Notice);
    }

    [Fact]
    public void Changing_the_library_never_changes_the_open_project_or_a_saved_one()
    {
        _dialogs.Path = Path.Combine(_folder, "a.furn");
        _vm.SaveCommand.Execute(null);
        var parts = _vm.Parts;
        _dialogs.EditedLibrary = s => s with
        {
            Board = s.Board with { Thickness = 25m }, DoorGap = 9m,
            Materials = new([new Material("Other", 25m, false)]), Bands = new([]),
        };
        _vm.EditLibraryCommand.Execute(null);
        Assert.Equal(9m, _library.Load().Standards.DoorGap);
        Assert.Same(parts, _vm.Parts);
        Assert.False(_vm.IsModified);

        var other = Start();
        other.OpenCommand.Execute(null);
        Assert.Equal(parts, other.Parts);
        Assert.Contains(other.BoardOptions, m => m.Name == "Oak 18"); // the project kept its list
        Assert.Contains(other.BoardOptions, m => m.Name == "Other");  // and can use the new one
    }

    [Fact]
    public void New_projects_use_the_library()
    {
        _dialogs.EditedLibrary = s => s with { DoorGap = 9m };
        _vm.EditLibraryCommand.Execute(null);
        _vm.NewCommand.Execute(null);
        Assert.Equal("9", Field("DoorGap").Text);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Cancelling_the_library_changes_nothing()
    {
        _vm.EditLibraryCommand.Execute(null);
        Assert.Equal(0, _library.Load().Version);
    }

    [Fact]
    public void The_rules_of_a_project_can_become_the_default()
    {
        Visit(Field("DoorGap"), "5");
        _vm.SaveAsDefaultCommand.Execute(null);
        Assert.Equal(5m, _library.Load().Standards.DoorGap);
        Assert.Equal([.. WorkshopStandards.Default.Materials, WorkshopStandards.Default.DrawerBoard, WorkshopStandards.Default.DrawerBottom],
            _library.Load().Standards.Materials);
        Assert.Equal("5", Start().StandardFields.Single(f => f.Id == "DoorGap").Field.Text);
    }

    [Fact]
    public void The_default_can_be_applied_to_a_project_and_undone()
    {
        Visit(Field("DoorGap"), "5");
        _vm.UseDefaultCommand.Execute(null);
        Assert.Equal("3", Field("DoorGap").Text);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("5", Field("DoorGap").Text);
    }

    [Fact]
    public void A_change_by_another_program_is_used_and_not_overwritten()
    {
        AddToLibrary(Board16);
        Visit(Field("DoorGap"), "5");
        _vm.SaveAsDefaultCommand.Execute(null);
        Assert.Contains(Board16, _library.Load().Standards.Materials);
        Assert.Equal(5m, _library.Load().Standards.DoorGap);
        Assert.Empty(_dialogs.Errors);
    }

    [Fact]
    public void Editing_starts_from_the_library_as_it_is_now()
    {
        AddToLibrary(Board16);
        _dialogs.EditedLibrary = s => s with { DoorGap = 9m };
        _vm.EditLibraryCommand.Execute(null);
        Assert.Contains(Board16, _library.Load().Standards.Materials);
        Assert.Equal(9m, _library.Load().Standards.DoorGap);
        Assert.Empty(_dialogs.Errors);
    }

    [Fact]
    public void A_new_project_uses_the_library_as_it_is_now()
    {
        AddToLibrary(Board16);
        _vm.NewCommand.Execute(null);
        Assert.Contains(_vm.BoardOptions, m => m == Board16);
    }

    [Fact]
    public void Using_the_default_uses_the_library_as_it_is_now()
    {
        var library = _library.Load();
        _library.Save(library.Standards with { DoorGap = 9m }, library.Version);
        _vm.UseDefaultCommand.Execute(null);
        Assert.Equal("9", Field("DoorGap").Text);
    }

    [Fact]
    public void Using_the_default_keeps_the_materials_of_the_project()
    {
        var library = _library.Load();
        _library.Save(library.Standards with { Materials = new([]), Bands = new([]), DoorGap = 9m }, library.Version);
        _vm.UseDefaultCommand.Execute(null);
        Assert.Contains(_vm.BoardOptions, m => m.Name == "Oak 18");
        Assert.Contains(_vm.BandOptions, b => b.Name == "Band 2");
    }

    [Fact]
    public void A_conflict_while_saving_is_reported_and_changes_nothing()
    {
        _dialogs.EditedLibrary = s =>
        {
            AddToLibrary(Board16); // another window saves while this one is being edited
            return s with { DoorGap = 9m };
        };
        _vm.EditLibraryCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.Equal(3m, _library.Load().Standards.DoorGap);
        Assert.Contains(Board16, _library.Load().Standards.Materials);
    }

    private sealed class BrokenLibrary(LibraryError error) : ILibraryStore
    {
        public Library Load() => throw new LibraryException(error);

        public Library Save(WorkshopStandards standards, long expectedVersion) => throw new InvalidOperationException();

        public Library SaveModels(IReadOnlyList<Furniture.Core.Fittings.FittingModel> models, long expectedVersion) =>
            throw new InvalidOperationException();
    }

    [Theory]
    [InlineData(LibraryError.Unavailable)]
    [InlineData(LibraryError.NewerVersion)]
    public void Without_a_usable_library_the_program_still_works(LibraryError error)
    {
        var vm = Start(new BrokenLibrary(error));
        Assert.NotEqual("", vm.Notice);
        Assert.Contains(vm.Rows, r => r.Finished == "716 × 396.5");
        Assert.False(vm.EditLibraryCommand.CanExecute(null));
        Assert.False(vm.SaveAsDefaultCommand.CanExecute(null));
        Visit(vm.Width, "900");
        Assert.Equal("900", vm.Width.Text);
    }

    [Fact]
    public void Standards_survive_save_and_open()
    {
        AddToLibrary(Board16);
        var vm = Start();
        vm.Board = Find(vm, "Board 16");
        _dialogs.Path = Path.Combine(_folder, "a.furn");
        vm.SaveCommand.Execute(null);
        _vm.OpenCommand.Execute(null);
        Assert.Equal(Board16, _vm.Board);
        Assert.Equal(vm.Parts, _vm.Parts);
    }

    // --- Joints

    private FieldViewModel JointField(string id) => _vm.JointFields.Single(f => f.Id == id).Field;

    private JointOption Option(JointType type) => _vm.JointOptions.Single(o => o.Type == type);

    [Fact]
    public void There_are_no_joints_until_they_are_chosen()
    {
        Assert.Equal((JointType.None, JointType.None, JointType.None),
            (_vm.TopBottomJoint!.Type, _vm.ShelfJoint!.Type, _vm.DividerJoint!.Type));
        Assert.All(_vm.Parts, p => Assert.Empty(p.JointHoles));
    }

    [Fact]
    public void Joints_can_be_chosen_measured_and_undone()
    {
        _vm.TopBottomJoint = Option(JointType.Dowel);
        Assert.Equal(6, Of(PartRole.LeftSide).JointHoles.Count);
        Visit(JointField("jointFront"), "5", "50");
        Assert.Equal(50m, Of(PartRole.LeftSide).JointHoles[0].V.Offset);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("37", JointField("jointFront").Text);
        _vm.UndoCommand.Execute(null);
        Assert.Equal(JointType.None, _vm.TopBottomJoint!.Type);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Each_choice_changes_only_its_own_joint()
    {
        _vm.ShelfJoint = Option(JointType.Cam);
        Assert.Equal((JointType.None, JointType.Cam, JointType.None),
            (_vm.TopBottomJoint!.Type, _vm.ShelfJoint!.Type, _vm.DividerJoint!.Type));
        _vm.DividerJoint = Option(JointType.Confirmat);
        Assert.Equal((JointType.None, JointType.Cam, JointType.Confirmat),
            (_vm.TopBottomJoint!.Type, _vm.ShelfJoint!.Type, _vm.DividerJoint!.Type));
        _vm.ShelfJoint = null; // a list that is being updated
        Assert.Equal(JointType.Cam, _vm.ShelfJoint!.Type);
    }

    [Fact]
    public void The_holes_of_a_part_are_listed()
    {
        _vm.TopBottomJoint = Option(JointType.Dowel);
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        Assert.Equal(6, _vm.JointHoles.Count);
        Assert.Equal(("Hole Ø8, depth 12", "right face: 9 from bottom, 37 from front"), (_vm.JointHoles[0].Name, _vm.JointHoles[0].Details));
        Assert.Empty(_vm.Operations);
        _vm.SelectPart(Of(PartRole.Back).Id);
        Assert.Empty(_vm.JointHoles);
    }

    [Fact]
    public void A_joint_that_does_not_fit_is_explained_and_not_chosen()
    {
        _vm.TopBottomJoint = Option(JointType.Dowel);
        JointField("dowelFaceDepth").BeginEdit();
        JointField("dowelFaceDepth").Text = "19";
        Assert.StartsWith("The joints do not fit", _vm.ErrorMessage);
        JointField("dowelFaceDepth").EndEdit();
        Assert.Equal("12", JointField("dowelFaceDepth").Text);
    }

    [Fact]
    public void Warnings_name_the_parts()
    {
        Visit(_vm.Shelves, "0");
        Visit(_vm.Dividers, "1");
        foreach (var space in new[] { "Space 1", "Space 3" })
        {
            _vm.FrontItems.Single(i => i.Name == space).Select.Execute(null);
            Visit(_vm.Shelves, "1");
        }

        foreach (var shelf in _vm.Parts.Where(p => p.Kind == PartKind.Shelf).ToList())
        {
            _vm.SelectPart(shelf.Id);
            _vm.IsShelfFixed = true;
        }

        Assert.Equal("", _vm.JointWarnings);
        _vm.ShelfJoint = Option(JointType.Confirmat);
        Assert.Contains("Shelf 1 is joined to Divider 1 with dowels instead of screws", _vm.JointWarnings);
        Assert.Contains("The screws of Shelf 2 in Divider 1 must be driven in", _vm.JointWarnings);
        _vm.ShelfJoint = Option(JointType.Dowel);
        Assert.Equal("", _vm.JointWarnings);
    }

    [Fact]
    public void Joints_become_part_of_the_defaults()
    {
        _vm.TopBottomJoint = Option(JointType.Cam);
        _vm.SaveAsDefaultCommand.Execute(null);
        Assert.Equal(JointType.Cam, Start().TopBottomJoint!.Type);
    }

    [Fact]
    public void Joint_holes_are_drawn()
    {
        Assert.Null(Furniture.Rendering.PartMeshFactory.CreateHoles(Of(PartRole.LeftSide)));
        _vm.TopBottomJoint = Option(JointType.Dowel);
        Assert.NotNull(Furniture.Rendering.PartMeshFactory.CreateHoles(Of(PartRole.LeftSide)));
    }

    // --- Back, shelf pins and base

    [Fact]
    public void Fittings_can_be_chosen_measured_and_undone()
    {
        _vm.BackChoice = _vm.BackOptions.Single(o => o.Value.Equals(BackType.Groove));
        Assert.Contains(_vm.Rows, r => r.Finished == "778 × 698");
        _vm.PinChoice = _vm.PinOptions.Single(o => o.Value.Equals(PinMode.Row));
        Assert.Equal("Shelf 1 will sit 3.5 mm higher than drawn, at the nearest hole.".Replace("3.5", 3.5m.ToString()), _vm.FittingNotices);
        _vm.BaseChoice = _vm.BaseOptions.Single(o => o.Value.Equals(BaseType.LegsAndPlinth));
        Visit(_vm.FittingFields.Single(f => f.Id == "baseHeight").Field, "1", "15", "150");
        Assert.Contains(_vm.Rows, r => (r.Name, r.Finished) == ("Plinth", "800 × 150"));
        Assert.Equal("4 × shelf pin, 4 × leg (legs: 50 / 750 from the left, 83 / 510 from the front)", _vm.Hardware);
        for (var i = 0; i < 4; i++) _vm.UndoCommand.Execute(null);
        Assert.False(_vm.IsModified);
        Assert.Equal(("", ""), (_vm.Hardware, _vm.FittingNotices));
        Assert.Equal(BackType.Overlay, _vm.BackChoice!.Value);
    }

    [Fact]
    public void Each_fitting_choice_changes_only_its_own()
    {
        _vm.PinChoice = _vm.PinOptions.Single(o => o.Value.Equals(PinMode.Around));
        Assert.Equal((BackType.Overlay, PinMode.Around, BaseType.None),
            ((BackType)_vm.BackChoice!.Value, (PinMode)_vm.PinChoice!.Value, (BaseType)_vm.BaseChoice!.Value));
        _vm.PinChoice = null;
        _vm.BackChoice = null;
        _vm.BaseChoice = null;
        Assert.Equal(PinMode.Around, _vm.PinChoice!.Value);
    }

    [Fact]
    public void Pin_holes_and_grooves_are_listed_and_drawn()
    {
        _vm.BackChoice = _vm.BackOptions.Single(o => o.Value.Equals(BackType.Groove));
        _vm.PinChoice = _vm.PinOptions.Single(o => o.Value.Equals(PinMode.Around));
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        Assert.Equal(11, _vm.JointHoles.Count);
        Assert.Contains(_vm.JointHoles, h => h.Name.StartsWith("Groove 4 wide, 8 deep"));
        Assert.NotNull(Furniture.Rendering.PartMeshFactory.CreateHoles(Of(PartRole.LeftSide)));
    }

    [Fact]
    public void The_plinth_can_be_selected_in_the_tree()
    {
        _vm.BaseChoice = _vm.BaseOptions.Single(o => o.Value.Equals(BaseType.SidesToFloor));
        _vm.Tree.Single(i => i.Name == "Plinth").IsSelected = true;
        Assert.Equal(Of(PartRole.Plinth).Id, _vm.SelectedPartId);
    }

    // --- The editor of the library

    private static LibraryViewModel Edit(WorkshopStandards? library = null) => new(library ?? WorkshopStandards.Default);

    [Fact]
    public void An_unchanged_library_is_identical() =>
        Assert.Equal(WorkshopStandards.Default, Edit().GetResult());

    [Fact]
    public void Materials_and_bands_can_be_added_changed_and_removed()
    {
        var editor = Edit();
        editor.AddMaterialCommand.Execute(null);
        (editor.Materials[^1].Name, editor.Materials[^1].Thickness, editor.Materials[^1].HasGrain) = (" Beech ", "19,5", true);
        editor.RemoveCommand.Execute(editor.Materials.Single(m => m.Name == "Oak 18"));
        editor.AddBandCommand.Execute(null);
        (editor.Bands[^1].Name, editor.Bands[^1].Thickness) = ("Band 3", "3");
        editor.RemoveCommand.Execute(editor.Bands[0]);

        var result = editor.GetResult()!;
        Assert.Equal(["Board 18", "Back 3", "White 18", "White 3", "Beech"], result.Materials.Select(m => m.Name));
        Assert.Equal(new Material("Beech", 19.5m, true), result.Materials[4]);
        Assert.Equal(["Band 0.4", "Band 2", "Band 3"], result.Bands.Select(b => b.Name));
    }

    [Fact]
    public void The_rules_follow_a_changed_material()
    {
        var editor = Edit();
        (editor.Materials[0].Name, editor.Materials[0].Thickness) = ("Egger 18.4", "18.4");
        editor.Bands[0].Thickness = "0.8";
        var result = editor.GetResult()!;
        Assert.Equal(new Material("Egger 18.4", 18.4m, true), result.Board);
        Assert.Equal(new EdgeBand("Band 1", 0.8m), result.Band);
        Assert.Equal(WorkshopStandards.Default.BackPanel, result.BackPanel);
    }

    [Theory]
    [InlineData("", "18", "Every item needs a name")]
    [InlineData("back 3", "18", "\"Back 3\" is there twice")]
    [InlineData("X", "0", "The thickness of \"X\"")]
    [InlineData("X", "abc", "The thickness of \"X\"")]
    [InlineData("X", "101", "The thickness of \"X\"")]
    [InlineData("X", "1.234", "The thickness of \"X\"")]
    public void Invalid_rows_are_explained(string name, string thickness, string error)
    {
        var editor = Edit();
        (editor.Materials[0].Name, editor.Materials[0].Thickness) = (name, thickness);
        Assert.Null(editor.GetResult());
        Assert.StartsWith(error, editor.ErrorMessage);
    }

    [Fact]
    public void Export_and_import_copy_a_library_to_another_PC()
    {
        var file = Path.Combine(_folder, "a.furnlib");
        var source = WorkshopStandards.Default with
        {
            DoorGap = 5m,
            Materials = new([new Material("board 18", 18.4m, false), new Material("Beech", 19m, true)]),
        };
        Edit(source).Export(file);
        var editor = Edit();
        editor.Import(file);
        var result = editor.GetResult()!;
        Assert.Equal(5m, result.DoorGap);
        Assert.Equal(new Material("board 18", 18.4m, false), result.Materials[0]); // replaced
        Assert.Equal("Beech", result.Materials[^1].Name);                          // added
        Assert.Contains(result.Materials, m => m.Name == "Oak 18");                // kept
    }

    [Fact]
    public void A_bad_import_changes_nothing()
    {
        var file = Path.Combine(_folder, "a.furnlib");
        File.WriteAllText(file, "x");
        var editor = Edit();
        editor.Import(file);
        Assert.NotEqual("", editor.ErrorMessage);
        Assert.Equal(WorkshopStandards.Default, editor.GetResult());
        editor.Import(Path.Combine(_folder, "missing.furnlib"));
        Assert.NotEqual("", editor.ErrorMessage);
    }

    // --- With the real controls

    [Fact]
    public void The_library_window_shows_and_edits_every_row() => Ui.Run(_ =>
    {
        var window = new LibraryWindow(WorkshopStandards.Default)
        {
            Left = -5000, Top = -5000, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        Ui.Pump();
        var boxes = Descendants<TextBox>(window).ToList();
        Assert.Equal(16, boxes.Count); // 5 materials and 3 bands, name and thickness each
        boxes.Single(b => b.Text == "Oak 18").Text = "Oak 19";
        Assert.Equal("Oak 19", ((LibraryViewModel)window.DataContext).GetResult()!.Materials[3].Name);
        Descendants<Button>(window).First(b => (string)b.Content == "Remove").Command.Execute(
            Descendants<Button>(window).First(b => (string)b.Content == "Remove").CommandParameter);
        Ui.Pump();
        Assert.Equal(14, Descendants<TextBox>(window).Count());
        window.Close();
    });

    [Fact]
    public void A_board_can_be_chosen_in_the_real_list() => Ui.Run(vm =>
    {
        var box = new ChoiceBox { DataContext = vm };
        box.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(vm.BoardOptions)));
        box.SetBinding(ChoiceBox.ChoiceProperty, new Binding(nameof(vm.Board)));
        Ui.Pump();
        box.SelectedItem = Find(vm, "Oak 18");
        Ui.Pump();
        Assert.Equal("Oak 18", vm.Parts[0].Material.Name);
        vm.UndoCommand.Execute(null);
        Ui.Pump();
        Assert.Equal("Board 18", ((Material)box.SelectedItem).Name);
        Assert.False(vm.UndoCommand.CanExecute(null));
    });

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var inner in Descendants<T>(child)) yield return inner;
        }
    }
}
