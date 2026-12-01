using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>
/// Owns the cabinet being edited. Commands are the only way to change it, so every change can be undone.
/// History holds immutable states; undo restores a state, including its part IDs, instead of recalculating it.
/// </summary>
public sealed class CabinetDocument
{
    private sealed record State(CabinetParameters Parameters, WorkshopStandards Standards, IReadOnlyList<Part> Parts);

    private readonly Stack<State> _undo = new();
    private readonly Stack<State> _redo = new();

    /// <summary>IDs a recalculation may use. In a group, it also remembers parts that were removed meanwhile.</summary>
    private readonly Dictionary<PartSlot, PartId> _knownIds = [];

    private State _state;

    /// <summary>State when the open group began, or null if no group is open.</summary>
    private State? _groupStart;

    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
    /// <param name="partIds">The IDs of an existing cabinet. By default every part is new.</param>
    public CabinetDocument(
        CabinetParameters parameters, WorkshopStandards standards,
        IReadOnlyDictionary<PartSlot, PartId>? partIds = null)
    {
        _state = new State(parameters, standards,
            CabinetBuilder.Build(parameters, standards, partIds is null ? null : slot => partIds[slot]));
    }

    /// <summary>Raised after the cabinet has changed.</summary>
    public event EventHandler? Changed;

    public WorkshopStandards Standards => _state.Standards;

    public CabinetParameters Parameters => _state.Parameters;

    public IReadOnlyList<Part> Parts => _state.Parts;

    /// <summary>
    /// Identifies the current state. Undo and redo return to the same object, so it tells whether a state was saved.
    /// </summary>
    public object CurrentState => _state;

    public bool IsGrouping => _groupStart is not null;

    public bool CanUndo => _undo.Count > 0 || GroupHasChanges;

    public bool CanRedo => _redo.Count > 0 && !GroupHasChanges;

    private bool GroupHasChanges => _groupStart is not null && !HasContent(_groupStart, Parameters, Standards);

    /// <summary>Returns why the change is not possible, or null if it was made.</summary>
    public CabinetError? Execute(ICabinetCommand command)
    {
        var start = _groupStart ?? _state;
        return Change(() => (command.Apply(start.Parameters, start.Standards), start.Standards));
    }

    /// <summary>
    /// Returns why the change is not possible, or null if it was made. A part with a material of its own that no
    /// longer has the right thickness returns to the default material.
    /// </summary>
    public CabinetError? Execute(SetStandards command)
    {
        var start = _groupStart ?? _state;
        return Change(() =>
        {
            if (!StandardsValidator.IsValid(command.Standards))
                throw new CabinetCommandException(CabinetError.StandardInvalid);

            var parameters = start.Parameters with { Overrides = PartOverrides.Empty };
            if (CabinetValidator.Validate(parameters, command.Standards) is { } error)
                throw new CabinetCommandException(error);

            var ids = start.Parts.ToDictionary(p => p.Slot, p => p.Id);
            var overrides = start.Parameters.Overrides;
            foreach (var part in CabinetBuilder.Build(parameters, command.Standards,
                slot => ids.TryGetValue(slot, out var id) ? id : PartId.New()))
            {
                var change = overrides[part.Id];
                if (change.Material is { } material && material.Thickness != part.Material.Thickness)
                    overrides = overrides.With(part.Id, change with { Material = null });
            }

            return (start.Parameters with { Overrides = overrides }, command.Standards);
        });
    }

    private CabinetError? Change(Func<(CabinetParameters, WorkshopStandards)> change)
    {
        CabinetParameters next;
        WorkshopStandards standards;
        IReadOnlyList<Part> parts;
        try
        {
            (next, standards) = change();

            // Doors disappear together with their section.
            // Drawers as well.
            if (next.Drawers.Any(d => SectionTree.Find(next.Interior, d.Section) is null))
                next = next with { Drawers = new(next.Drawers.Where(d => SectionTree.Find(next.Interior, d.Section) is not null)) };
            if (next.Doors.Any(d => d.Section is { } id && SectionTree.Find(next.Interior, id) is null))
                next = next with { Doors = new(next.Doors.Where(d => d.Section is not { } id || SectionTree.Find(next.Interior, id) is not null)) };
            if (CabinetValidator.Validate(next, standards) is { } error) return error;

            if (_groupStart is null) ResetKnownIds();
            parts = CabinetBuilder.Build(next, standards, IdFor);
        }
        catch (CabinetCommandException e)
        {
            return e.Error;
        }

        next = next with { Overrides = next.Overrides.Only(parts) };
        if (HasContent(_state, next, standards)) return null;

        if (_groupStart is null) Record(_state);

        // Typing back to where the group started is the same state, not an equal new one.
        MoveTo(_groupStart is not null && HasContent(_groupStart, next, standards)
            ? _groupStart : new State(next, standards, parts));
        return null;
    }

    private static bool HasContent(State state, CabinetParameters parameters, WorkshopStandards standards) =>
        state.Parameters == parameters && state.Standards == standards;

    /// <summary>The part as it would be if the user had changed nothing about it.</summary>
    public Part DefaultOf(PartId id)
    {
        var ids = Parts.ToDictionary(p => p.Slot, p => p.Id);
        return CabinetBuilder.Build(Parameters with { Overrides = PartOverrides.Empty }, Standards, slot => ids[slot])
            .First(p => p.Id == id);
    }

    /// <summary>
    /// Starts one interactive edit, such as a visit to a field. Ends a group that is already open.
    /// Every command in a group replaces the one before it and starts from the same state, so a value typed on the
    /// way, such as 1 while typing 12, cannot destroy anything. The group is one undo step.
    /// </summary>
    public void BeginGroup()
    {
        EndGroup();
        StartGroupHere();
    }

    public void EndGroup()
    {
        if (GroupHasChanges) Record(_groupStart!);
        _groupStart = null;
    }

    /// <summary>Discards the changes of the open group, which stays open. Leaves no history.</summary>
    public void RevertGroup()
    {
        if (!GroupHasChanges) return;
        _state = _groupStart!;
        StartGroupHere();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Undo() => Step(_undo, _redo);

    public bool Redo() => Step(_redo, _undo);

    private bool Step(Stack<State> from, Stack<State> to)
    {
        // An open group becomes its own step, and a new group continues after the undo or redo.
        var grouping = _groupStart is not null;
        EndGroup();

        var moved = from.TryPop(out var state);
        if (moved)
        {
            to.Push(_state);
            _state = state!;
        }

        if (grouping) StartGroupHere();
        if (moved) Changed?.Invoke(this, EventArgs.Empty);
        return moved;
    }

    private void StartGroupHere()
    {
        _groupStart = _state;
        ResetKnownIds();
    }

    private void Record(State before)
    {
        _undo.Push(before);
        _redo.Clear();
    }

    private void MoveTo(State state)
    {
        _state = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private PartId IdFor(PartSlot slot)
    {
        if (!_knownIds.TryGetValue(slot, out var id))
        {
            id = PartId.New();
            _knownIds.Add(slot, id);
        }

        return id;
    }

    private void ResetKnownIds()
    {
        _knownIds.Clear();
        foreach (var part in Parts) _knownIds.Add(part.Slot, part.Id);
    }
}
