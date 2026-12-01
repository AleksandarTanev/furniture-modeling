using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Xunit;

namespace Furniture.Core.Tests;

public class CabinetDocumentTests
{
    private static readonly CabinetParameters Start = new(800m, 720m, 560m);

    private readonly CabinetDocument _document = new(Start, WorkshopStandards.Default);

    private void SetWidth(decimal width) => Assert.Null(_document.Execute(new SetWidth(width)));

    [Fact]
    public void A_new_document_has_nothing_to_undo_or_redo()
    {
        Assert.False(_document.CanUndo);
        Assert.False(_document.CanRedo);
        Assert.False(_document.Undo());
        Assert.False(_document.Redo());
        Assert.Equal(Start, _document.Parameters);
    }

    public static TheoryData<ICabinetCommand, CabinetParameters> Commands => new()
    {
        { new SetWidth(900m), Start with { Width = 900m } },
        { new SetHeight(900m), Start with { Height = 900m } },
        { new SetDepth(400m), Start with { Depth = 400m } },
        { new SetShelfCount(3), Start with { ShelfCount = 3 } },
        { new SetDoorCount(0), Start with { DoorCount = 0 } },
    };

    [Theory]
    [MemberData(nameof(Commands), DisableDiscoveryEnumeration = true)]
    public void Every_command_can_be_done_undone_and_redone(ICabinetCommand command, CabinetParameters expected)
    {
        Assert.Null(_document.Execute(command));
        Assert.Equal(expected, _document.Parameters);
        Assert.True(_document.Undo());
        Assert.Equal(Start, _document.Parameters);
        Assert.True(_document.Redo());
        Assert.Equal(expected, _document.Parameters);
    }

    [Fact]
    public void Undoing_everything_returns_to_the_start_and_redo_returns_to_the_end()
    {
        SetWidth(900m);
        _document.Execute(new SetDoorCount(1));
        _document.Execute(new SetDepth(400m));
        var end = _document.Parameters;

        while (_document.Undo()) { }
        Assert.Equal(Start, _document.Parameters);
        Assert.False(_document.CanUndo);

        while (_document.Redo()) { }
        Assert.Equal(end, _document.Parameters);
        Assert.False(_document.CanRedo);
    }

    [Fact]
    public void A_new_edit_clears_redo()
    {
        SetWidth(900m);
        _document.Undo();
        SetWidth(1000m);
        Assert.False(_document.CanRedo);
    }

    [Fact]
    public void An_invalid_edit_changes_nothing_and_leaves_redo_intact()
    {
        SetWidth(900m);
        _document.Undo();
        Assert.Equal(CabinetError.WidthTooSmall, _document.Execute(new SetWidth(10m)));
        Assert.Equal(Start, _document.Parameters);
        Assert.False(_document.CanUndo);
        Assert.True(_document.CanRedo);
    }

    [Fact]
    public void An_edit_to_the_same_value_leaves_no_history()
    {
        SetWidth(900m);
        _document.Undo();
        SetWidth(800m);
        Assert.False(_document.CanUndo);
        Assert.True(_document.CanRedo);
    }

    [Fact]
    public void Edits_in_a_group_are_one_undo_step()
    {
        _document.BeginGroup();
        SetWidth(120m);
        SetWidth(1200m);
        _document.EndGroup();

        _document.Undo();
        Assert.Equal(Start, _document.Parameters);
        Assert.False(_document.CanUndo);
        _document.Redo();
        Assert.Equal(1200m, _document.Parameters.Width);
    }

    [Fact]
    public void A_group_that_ends_where_it_started_leaves_no_history_and_keeps_redo()
    {
        SetWidth(900m);
        _document.Undo();
        _document.BeginGroup();
        SetWidth(1000m);
        Assert.False(_document.CanRedo);
        SetWidth(800m);
        _document.EndGroup();
        Assert.False(_document.CanUndo);
        Assert.True(_document.CanRedo);
    }

    [Fact]
    public void Undo_inside_a_group_starts_a_new_step()
    {
        _document.BeginGroup();
        SetWidth(900m);
        Assert.True(_document.CanUndo);
        _document.Undo();
        Assert.Equal(Start, _document.Parameters);
        SetWidth(1000m);
        SetWidth(1100m);
        _document.EndGroup();
        _document.Undo();
        Assert.Equal(Start, _document.Parameters);
        Assert.False(_document.CanUndo);
    }

    [Fact]
    public void Redo_inside_a_group_is_not_recorded_again()
    {
        SetWidth(900m);
        _document.BeginGroup();
        _document.Undo();
        _document.Redo();
        _document.EndGroup();
        _document.Undo();
        Assert.Equal(Start, _document.Parameters);
        Assert.False(_document.CanUndo);
    }

    [Fact]
    public void Groups_do_not_nest()
    {
        _document.BeginGroup();
        SetWidth(900m);
        _document.BeginGroup();
        SetWidth(1000m);
        _document.EndGroup();
        _document.Undo();
        Assert.Equal(900m, _document.Parameters.Width);
    }

    [Fact]
    public void Changed_is_raised_for_changes_only()
    {
        var count = 0;
        _document.Changed += (_, _) => count++;
        SetWidth(900m);
        _document.Undo();
        _document.Redo();
        Assert.Equal(3, count);
        SetWidth(900m);
        _document.Execute(new SetWidth(10m));
        _document.Redo();
        Assert.Equal(3, count);
    }

    [Fact]
    public void Parts_follow_undo_and_redo()
    {
        var before = _document.Parts;
        SetWidth(900m);
        Assert.NotEqual(before, _document.Parts);
        _document.Undo();
        Assert.Equal(before, _document.Parts);
    }

    [Fact]
    public void An_invalid_start_is_rejected() =>
        Assert.Throws<ArgumentException>(
            () => new CabinetDocument(Start with { Width = 1m }, WorkshopStandards.Default));

    [Theory]
    [InlineData(int.MaxValue, 0)]
    [InlineData(0, int.MaxValue)]
    public void Huge_counts_are_rejected(int shelves, int doors) =>
        Assert.NotNull(CabinetValidator.Validate(
            Start with { ShelfCount = shelves, DoorCount = doors }, WorkshopStandards.Default));

    [Fact]
    public void Random_edits_undo_and_redo_match_a_simple_list_of_states()
    {
        var random = new Random(1);
        for (var run = 0; run < 200; run++)
        {
            var document = new CabinetDocument(Start, WorkshopStandards.Default);
            var states = new List<CabinetParameters> { Start };
            var position = 0;
            for (var step = 0; step < 60; step++)
            {
                switch (random.Next(4))
                {
                    case 0:
                        if (document.Undo()) position--;
                        break;
                    case 1:
                        if (document.Redo()) position++;
                        break;
                    default:
                        ICabinetCommand command = random.Next(2) == 0
                            ? new SetWidth(random.Next(5, 1000)) : new SetShelfCount(random.Next(-1, 6));
                        var before = document.Parameters;
                        document.Execute(command);
                        if (document.Parameters == before) break;
                        states.RemoveRange(position + 1, states.Count - position - 1);
                        states.Add(document.Parameters);
                        position++;
                        break;
                }

                Assert.Equal(states[position], document.Parameters);
                Assert.Equal(position > 0, document.CanUndo);
                Assert.Equal(position < states.Count - 1, document.CanRedo);
            }
        }
    }
}
