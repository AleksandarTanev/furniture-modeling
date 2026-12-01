using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

public class PartIdTests
{
    private static readonly CabinetParameters Start = 
        new(800m, 720m, 560m, DoorCount: 2) { Interior = SectionTree.WithShelves(3) };

    private readonly CabinetDocument _document = new(Start, WorkshopStandards.Default);

    private Dictionary<PartSlot, PartId> Ids() => _document.Parts.ToDictionary(p => p.Slot, p => p.Id);

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    [Fact]
    public void Ids_are_unique_and_not_empty()
    {
        var ids = _document.Parts.Select(p => p.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.DoesNotContain(default, ids);
    }

    [Fact]
    public void Two_documents_never_share_ids()
    {
        var other = new CabinetDocument(
            Start with { Interior = SectionTree.WithShelves(3) }, WorkshopStandards.Default);
        Assert.Empty(_document.Parts.Select(p => p.Id).Intersect(other.Parts.Select(p => p.Id)));
    }

    public static TheoryData<ICabinetCommand> Resizes => new()
    {
        new SetWidth(1000m), new SetHeight(900m), new SetDepth(400m),
    };

    [Theory]
    [MemberData(nameof(Resizes), DisableDiscoveryEnumeration = true)]
    public void Ids_survive_a_resize(ICabinetCommand command)
    {
        var before = Ids();
        Do(command);
        Assert.Equal(before, Ids());
    }

    [Fact]
    public void Adding_a_shelf_keeps_every_other_id()
    {
        var before = Ids();
        Do(new SetShelfCount(4));
        var after = Ids();
        Assert.Equal(before.Count + 1, after.Count);
        Assert.All(before, pair => Assert.Equal(pair.Value, after[pair.Key]));
    }

    [Fact]
    public void Removing_a_shelf_keeps_every_other_id()
    {
        var before = Ids();
        Do(new SetShelfCount(2));
        var after = Ids();
        Assert.Equal(before.Count - 1, after.Count);
        Assert.All(after, pair => Assert.Equal(pair.Value, before[pair.Key]));
    }

    [Fact]
    public void Undo_brings_back_the_id_of_a_removed_part()
    {
        var before = Ids();
        Do(new SetShelfCount(0));
        _document.Undo();
        Assert.Equal(before, Ids());
    }

    [Fact]
    public void Redo_brings_back_the_id_of_an_added_part()
    {
        Do(new SetShelfCount(5));
        var after = Ids();
        _document.Undo();
        _document.Redo();
        Assert.Equal(after, Ids());
    }

    [Fact]
    public void A_part_added_by_a_later_edit_is_a_new_part()
    {
        var removed = Ids()[new PartSlot(PartRole.Shelf, 2)];
        Do(new SetShelfCount(2));
        Do(new SetShelfCount(3));
        Assert.DoesNotContain(removed, Ids().Values);
    }

    [Fact]
    public void A_redone_branch_that_was_replaced_never_reuses_its_ids()
    {
        Do(new SetShelfCount(4));
        var first = Ids()[new PartSlot(PartRole.Shelf, 3)];
        _document.Undo();
        Do(new SetShelfCount(4));
        Assert.NotEqual(first, Ids()[new PartSlot(PartRole.Shelf, 3)]);
    }

    [Fact]
    public void Retyping_a_count_keeps_the_ids_of_parts_that_exist_before_and_after()
    {
        var before = Ids();
        _document.BeginGroup();
        Do(new SetShelfCount(1)); // typing "12" over "3"
        Do(new SetShelfCount(12));
        _document.EndGroup();
        var after = Ids();
        Assert.All(before, pair => Assert.Equal(pair.Value, after[pair.Key]));
    }

    [Fact]
    public void A_door_added_twice_in_one_group_has_one_id()
    {
        _document.BeginGroup();
        Do(new SetDoorCount(4));
        var first = Ids();
        Do(new SetDoorCount(1));
        Do(new SetDoorCount(4));
        Assert.Equal(first, Ids());
    }

    [Fact]
    public void Reverting_a_group_restores_the_ids()
    {
        var before = Ids();
        _document.BeginGroup();
        Do(new SetShelfCount(1));
        _document.RevertGroup();
        _document.EndGroup();
        Assert.Equal(before, Ids());
    }

    [Fact]
    public void After_undo_in_a_group_the_next_edit_continues_from_the_restored_ids()
    {
        var before = Ids();
        _document.BeginGroup();
        Do(new SetShelfCount(1));
        _document.Undo();
        Do(new SetShelfCount(1));
        Do(new SetShelfCount(3));
        Assert.Equal(before, Ids());
    }

    [Fact]
    public void A_rejected_edit_changes_no_id()
    {
        var before = Ids();
        Assert.NotNull(_document.Execute(new SetShelfCount(9999)));
        Assert.Equal(before, Ids());
    }

    [Fact]
    public void Slots_are_unique_and_agree_with_the_position()
    {
        var parts = _document.Parts;
        Assert.Equal(parts.Count, parts.Select(p => p.Slot).Distinct().Count());

        Box BoundsOf(PartRole role, int index = 0) => parts.Single(p => p.Slot == new PartSlot(role, index)).Bounds;
        Assert.True(BoundsOf(PartRole.LeftSide).Max.X < BoundsOf(PartRole.RightSide).Min.X);
        Assert.True(BoundsOf(PartRole.Bottom).Max.Z < BoundsOf(PartRole.Top).Min.Z);
        Assert.True(BoundsOf(PartRole.Shelf, 0).Max.Z < BoundsOf(PartRole.Shelf, 1).Min.Z);
        Assert.True(BoundsOf(PartRole.Door, 0).Max.X < BoundsOf(PartRole.Door, 1).Min.X);
    }

    [Fact]
    public void Ids_do_not_affect_grouping_in_the_part_list()
    {
        var rows = PartList.From(_document.Parts, WorkshopStandards.Default);
        Assert.Equal(3, Assert.Single(rows, r => r.Kind == PartKind.Shelf).Quantity);
    }

    [Fact]
    public void Random_edits_keep_every_part_that_exists_before_and_after()
    {
        var random = new Random(2);
        for (var run = 0; run < 200; run++)
        {
            var document = new CabinetDocument(Start, WorkshopStandards.Default);
            for (var step = 0; step < 40; step++)
            {
                var before = document.Parts.ToDictionary(p => p.Slot, p => p.Id);
                ICabinetCommand command = random.Next(3) switch
                {
                    0 => new SetWidth(random.Next(5, 1500)),
                    1 => new SetShelfCount(random.Next(0, 8)),
                    _ => new SetDoorCount(random.Next(0, 5)),
                };
                document.Execute(command);

                Assert.All(document.Parts.Where(p => before.ContainsKey(p.Slot)),
                    p => Assert.Equal(before[p.Slot], p.Id));
                Assert.Equal(document.Parts.Count, document.Parts.Select(p => p.Id).Distinct().Count());
            }
        }
    }
}
