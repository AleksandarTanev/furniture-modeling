using Furniture.Core.Cabinets;
using Furniture.Core.Parts;

namespace Furniture.Core.Editing;

/// <summary>
/// Owns the cabinet being edited. Commands are the only way to change it, so every change can be undone.
/// History holds immutable states; undo restores a state instead of reversing a calculation.
/// </summary>
public sealed class CabinetDocument
{
    private readonly Stack<CabinetParameters> _undo = new();
    private readonly Stack<CabinetParameters> _redo = new();

    /// <summary>State when the open group began, or null if no group is open.</summary>
    private CabinetParameters? _groupStart;

    /// <exception cref="ArgumentException">The cabinet cannot be built with these parameters.</exception>
    public CabinetDocument(CabinetParameters parameters, WorkshopStandards standards)
    {
        Standards = standards;
        Parameters = parameters;
        Parts = CabinetBuilder.Build(parameters, standards);
    }

    /// <summary>Raised after the cabinet has changed.</summary>
    public event EventHandler? Changed;

    public WorkshopStandards Standards { get; }

    public CabinetParameters Parameters { get; private set; }

    public IReadOnlyList<Part> Parts { get; private set; }

    public bool CanUndo => _undo.Count > 0 || GroupHasChanges;

    public bool CanRedo => _redo.Count > 0 && !GroupHasChanges;

    private bool GroupHasChanges => _groupStart is not null && _groupStart != Parameters;

    /// <summary>Returns why the change is not possible, or null if it was made.</summary>
    public CabinetError? Execute(ICabinetCommand command)
    {
        var next = command.Apply(Parameters);
        if (CabinetValidator.Validate(next, Standards) is { } error) return error;
        if (next == Parameters) return null;

        if (_groupStart is null) Record(Parameters);
        MoveTo(next);
        return null;
    }

    /// <summary>Starts combining changes into one undo step. Ends a group that is already open.</summary>
    public void BeginGroup()
    {
        EndGroup();
        _groupStart = Parameters;
    }

    public void EndGroup()
    {
        if (GroupHasChanges) Record(_groupStart!);
        _groupStart = null;
    }

    /// <summary>Discards the changes of the open group, which stays open. Leaves no history.</summary>
    public void RevertGroup()
    {
        if (GroupHasChanges) MoveTo(_groupStart!);
    }

    public bool Undo() => Step(_undo, _redo);

    public bool Redo() => Step(_redo, _undo);

    private bool Step(Stack<CabinetParameters> from, Stack<CabinetParameters> to)
    {
        // An open group becomes its own step, and a new group continues after the undo or redo.
        var grouping = _groupStart is not null;
        EndGroup();

        var moved = from.TryPop(out var state);
        if (moved) to.Push(Parameters);
        if (grouping) _groupStart = state ?? Parameters;
        if (moved) MoveTo(state!);
        return moved;
    }

    private void Record(CabinetParameters before)
    {
        _undo.Push(before);
        _redo.Clear();
    }

    private void MoveTo(CabinetParameters state)
    {
        Parameters = state;
        Parts = CabinetBuilder.Build(state, Standards);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
