using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

public class StandardsTests
{
    private static readonly WorkshopStandards Default = WorkshopStandards.Default;
    private static readonly Material Board16 = new("Board 16", 16m, HasGrain: true);
    private static readonly Material Oak = new("Oak 18", 18m, HasGrain: true);

    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private void Do(WorkshopStandards standards) => Assert.Null(_document.Execute(new SetStandards(standards)));

    [Fact]
    public void Changing_a_gap_recalculates_the_cabinet()
    {
        Do(Default with { DoorGap = 5m });
        Assert.Equal(395.5m, Of(PartRole.Door).Size.Width); // (800 - 4 - 5) / 2
        Assert.Equal(5m, Of(PartRole.Door, 1).Bounds.Min.X - Of(PartRole.Door).Bounds.Max.X);
    }

    [Fact]
    public void Changing_the_board_recalculates_everything()
    {
        Do(Default with { Board = Board16 });
        Assert.Equal(new PanelSize(768m, 560m), Of(PartRole.Top).Size);   // 800 - 32
        Assert.Equal(new PanelSize(766m, 540m), Of(PartRole.Shelf).Size); // 768 - 2
        Assert.Equal(336m, Of(PartRole.Shelf).Bounds.Min.Z - 16m);        // (720 - 32 - 16) / 2
        Assert.Equal(-16m, Of(PartRole.Door).Bounds.Min.Y);
    }

    [Fact]
    public void Part_ids_survive()
    {
        var ids = _document.Parts.Select(p => p.Id).ToList();
        Do(Default with { Board = Board16, DoorGap = 5m });
        Assert.Equal(ids, _document.Parts.Select(p => p.Id));
    }

    [Fact]
    public void A_change_is_one_undo_step_and_can_be_redone()
    {
        var before = (_document.Standards, _document.Parameters, _document.Parts);
        Do(Default with { Board = Board16 });
        var after = (_document.Standards, _document.Parameters, _document.Parts);
        _document.Undo();
        Assert.Equal(before, (_document.Standards, _document.Parameters, _document.Parts));
        Assert.False(_document.CanUndo);
        _document.Redo();
        Assert.Equal(after, (_document.Standards, _document.Parameters, _document.Parts));
    }

    [Fact]
    public void Cabinet_and_standards_share_one_history()
    {
        Assert.Null(_document.Execute(new SetWidth(900m)));
        Do(Default with { DoorGap = 5m });
        Assert.Null(_document.Execute(new SetHeight(900m)));
        _document.Undo();
        Assert.Equal((720m, 5m), (_document.Parameters.Height, _document.Standards.DoorGap));
        _document.Undo();
        Assert.Equal((900m, 3m), (_document.Parameters.Width, _document.Standards.DoorGap));
        _document.Undo();
        Assert.Equal(800m, _document.Parameters.Width);
    }

    [Fact]
    public void The_same_standards_leave_no_history()
    {
        Do(Default with { });
        Assert.False(_document.CanUndo);
    }

    [Fact]
    public void A_group_of_standards_changes_is_one_step()
    {
        _document.BeginGroup();
        Do(Default with { DoorGap = 1m });
        Do(Default with { DoorGap = 12m });
        Assert.True(_document.CanUndo);
        _document.EndGroup();
        _document.Undo();
        Assert.Equal(Default, _document.Standards);
        Assert.False(_document.CanUndo);
    }

    [Fact]
    public void Typing_back_is_the_same_state()
    {
        var state = _document.CurrentState;
        _document.BeginGroup();
        Do(Default with { DoorGap = 1m });
        Do(Default);
        Assert.Same(state, _document.CurrentState);
    }

    [Fact]
    public void A_part_with_a_material_of_the_old_thickness_returns_to_the_default()
    {
        var id = Of(PartRole.LeftSide).Id;
        Assert.Null(_document.Execute(new SetPartMaterial(id, Oak)));
        Assert.Null(_document.Execute(new SetPartName(id, "Window side")));
        Do(Default with { Board = Board16 });
        Assert.Equal(("Window side", Board16), (Of(PartRole.LeftSide).Name, Of(PartRole.LeftSide).Material));
        _document.Undo();
        Assert.Equal(Oak, Of(PartRole.LeftSide).Material);
    }

    [Fact]
    public void A_part_with_a_material_of_the_same_thickness_keeps_it()
    {
        var id = Of(PartRole.LeftSide).Id;
        Assert.Null(_document.Execute(new SetPartMaterial(id, Oak)));
        Do(Default with { Board = new Material("White 18", 18m, HasGrain: false) });
        Assert.Equal(Oak, Of(PartRole.LeftSide).Material);
        Assert.Equal("White 18", Of(PartRole.RightSide).Material.Name);
        Assert.Equal(GrainDirection.None, Of(PartRole.RightSide).Grain);
    }

    [Fact]
    public void Trying_a_thickness_while_typing_does_not_lose_the_material()
    {
        var id = Of(PartRole.LeftSide).Id;
        Assert.Null(_document.Execute(new SetPartMaterial(id, Oak)));
        _document.BeginGroup();
        Do(Default with { Board = Board16 });
        Do(Default with { DoorGap = 5m });
        _document.EndGroup();
        Assert.Equal(Oak, Of(PartRole.LeftSide).Material);
    }

    [Fact]
    public void Standards_that_do_not_fit_the_cabinet_are_rejected()
    {
        Assert.Equal(CabinetError.HeightTooSmall, // 720 - 2 * 370 < 0, but 800 - 2 * 370 - 3 leaves 28.5 per door
            _document.Execute(new SetStandards(Default with { DoorMargin = 370m })));
        Assert.Equal(CabinetError.DepthTooSmall,
            _document.Execute(new SetStandards(Default with { ShelfDepthReduction = 560m })));
        Assert.Equal(Default, _document.Standards);
        Assert.False(_document.CanUndo);
    }

    public static TheoryData<string> Names => new(Invalid.Keys);

    private static readonly Dictionary<string, Func<WorkshopStandards, WorkshopStandards>> Invalid = new()
    {
        ["negative gap"] = s => s with { DoorGap = -1m },
        ["negative margin"] = s => s with { DoorMargin = -1m },
        ["negative back margin"] = s => s with { BackMargin = -0.1m },
        ["negative clearance"] = s => s with { ShelfWidthClearance = -1m },
        ["negative reduction"] = s => s with { ShelfDepthReduction = -1m },
        ["negative pre-milling"] = s => s with { PreMilling = -1m },
        ["too large"] = s => s with { DoorGap = 1001m },
        ["too precise"] = s => s with { DoorGap = 3.001m },
        ["no thickness"] = s => s with { Board = s.Board with { Thickness = 0m } },
        ["no back thickness"] = s => s with { BackPanel = s.BackPanel with { Thickness = 0m } },
        ["thick board"] = s => s with { Board = s.Board with { Thickness = 101m } },
        ["no band"] = s => s with { Band = s.Band with { Thickness = 0m } },
        ["no step"] = s => s with { SizeStep = 0m },
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void Invalid_standards_are_rejected(string name)
    {
        Assert.Equal(CabinetError.StandardInvalid, _document.Execute(new SetStandards(Invalid[name](Default))));
        Assert.Equal(Default, _document.Standards);
    }
}
