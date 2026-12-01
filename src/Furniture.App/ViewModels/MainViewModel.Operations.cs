using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Rendering;

namespace Furniture.App.ViewModels;

/// <param name="Color">The color in the 3D view.</param>
public sealed record OperationItem(OperationId Id, string Name, string Details, string Color);

/// <summary>A choice of a face, or of the edge that something is measured from.</summary>
public sealed record SideOption(string Name, CabinetSide Side);

/// <summary>A list to choose from in the editor of an operation.</summary>
public sealed class OperationChoice(
    string id, string label, IReadOnlyList<SideOption> options, CabinetSide current, Action<CabinetSide> change)
{
    public string Id { get; } = id;

    public string Label { get; } = label;

    public IReadOnlyList<SideOption> Options { get; } = options;

    public SideOption? Selected
    {
        get => Options.FirstOrDefault(o => o.Side == current);
        set
        {
            if (value is not null && value.Side != current) change(value.Side);
        }
    }
}

/// <summary>Holes, grooves and rebates of the selected part.</summary>
public sealed partial class MainViewModel
{
    [ObservableProperty]
    private IReadOnlyList<OperationItem> _operations = [];

    [ObservableProperty]
    private IReadOnlyList<OperationChoice> _operationChoices = [];

    [ObservableProperty]
    private bool _isHoleSelected;

    [ObservableProperty]
    private bool _isGrooveSelected;

    [ObservableProperty]
    private string _operationsTitle = "";

    /// <summary>The joints, grooves and pin holes of the selected part. They are calculated, so they can only be read.</summary>
    [ObservableProperty]
    private IReadOnlyList<OperationItem> _jointHoles = [];

    private OperationId? _selectedOperation;
    private (PartId, Operation, PanelSize)? _shownOperation;

    /// <summary>The fields of a hole, in the order of the editor.</summary>
    public IReadOnlyList<StandardField> HoleFields { get; private set; } = [];

    public IReadOnlyList<StandardField> GrooveFields { get; private set; } = [];

    /// <summary>Highlighted in the 3D view.</summary>
    public OperationId? SelectedOperationId => _selectedOperation;

    public OperationItem? SelectedOperationItem
    {
        get => Operations.FirstOrDefault(o => o.Id == _selectedOperation);
        set
        {
            if (value is null || value.Id == _selectedOperation) return;
            CommitEdits();
            _selectedOperation = value.Id;
            ShowOperations();
            RestoreFields();
        }
    }

    /// <summary>The calculated hole or groove that stands out in the 3D view.</summary>
    public OperationItem? SelectedJointItem
    {
        get => JointHoles.FirstOrDefault(o => o.Id == _selectedOperation);
        set
        {
            if (value is null || value.Id == _selectedOperation) return;
            CommitEdits();
            _selectedOperation = value.Id;
            ShowOperations();
            RestoreFields();
        }
    }

    /// <summary>Selects a hole or groove that was clicked, and its part.</summary>
    public void SelectOperation(PartId part, OperationId operation)
    {
        SelectPart(part);
        _selectedOperation = operation;
        ShowOperations();
        RestoreFields();
    }

    /// <summary>The selected hole or groove if it is the user's own. Others cannot be changed.</summary>
    private Operation? SelectedOperation => SelectedPart?.Operations.FirstOrDefault(o => o.Id == _selectedOperation);

    private bool IsOperationSelected => SelectedOperation is not null;

    [RelayCommand(CanExecute = nameof(IsPartSelected))]
    private void AddHole()
    {
        var part = SelectedPart!;
        AddOperation(new Hole(OperationId.New(), InnerFace(part),
            new(Math.Floor(part.Size.Length / 2)), new(Math.Floor(part.Size.Width / 2)), 5m,
            Math.Min(12m, part.Material.Thickness)));
    }

    [RelayCommand(CanExecute = nameof(IsPartSelected))]
    private void AddGroove() => AddGroove(10m, 4m);

    [RelayCommand(CanExecute = nameof(IsPartSelected))]
    private void AddRebate() => AddGroove(0m, 10m);

    private void AddGroove(decimal distance, decimal width)
    {
        var part = SelectedPart!;
        AddOperation(new Groove(OperationId.New(), InnerFace(part), true, new(distance, true), width,
            Math.Min(8m, Math.Floor(part.Material.Thickness / 2))));
    }

    [RelayCommand(CanExecute = nameof(IsOperationSelected))]
    private void RemoveOperation() => Do(new RemoveOperation(SelectedPartId!.Value, _selectedOperation!.Value));

    private void AddOperation(Operation operation)
    {
        Do(new SetOperation(SelectedPartId!.Value, operation));
        _selectedOperation = operation.Id;
        ShowOperations();
        RestoreFields();
    }

    /// <summary>The large face that looks into the cabinet.</summary>
    private static PartFace InnerFace(Part part) =>
        part.Slot.Role is PartRole.RightSide or PartRole.Top or PartRole.Back ? PartFace.Low : PartFace.High;

    private void CreateOperationFields()
    {
        HoleFields =
        [
            Field<Hole>("HoleU", o => Format(o.U.Offset), (o, v) => o with { U = o.U with { Offset = v!.Value } }, false),
            Field<Hole>("HoleV", o => Format(o.V.Offset), (o, v) => o with { V = o.V with { Offset = v!.Value } }, false),
            Field<Hole>("HoleDiameter", o => Format(o.Diameter), (o, v) => o with { Diameter = v!.Value }, false),
            Field<Hole>("HoleDepth", o => o.Depth is { } d ? Format(d) : "", (o, v) => o with { Depth = v }, true),
        ];
        GrooveFields =
        [
            Field<Groove>("GrooveDistance", o => Format(o.Distance.Offset),
                (o, v) => o with { Distance = o.Distance with { Offset = v!.Value } }, false),
            Field<Groove>("GrooveWidth", o => Format(o.Width), (o, v) => o with { Width = v!.Value }, false),
            Field<Groove>("GrooveDepth", o => Format(o.Depth), (o, v) => o with { Depth = v!.Value }, false),
            Field<Groove>("GrooveStopLow", o => Format(o.StopLow), (o, v) => o with { StopLow = v!.Value }, false),
            Field<Groove>("GrooveStopHigh", o => Format(o.StopHigh), (o, v) => o with { StopHigh = v!.Value }, false),
        ];

        StandardField Field<T>(string id, Func<T, string> read, Func<T, decimal?, T> write, bool canBeEmpty) where T : Operation =>
            new(id, Text.Get(id), new FieldViewModel(
                () => _document,
                () => SelectedOperation is T operation ? read(operation) : "",
                text =>
                {
                    if (SelectedOperation is not T operation) return null;
                    if (canBeEmpty && string.IsNullOrWhiteSpace(text)) return Change(write(operation, null));
                    return TryParse(text, out var value) ? Change(write(operation, value)) : Text.Get("ErrorNotANumber");
                },
                Refresh));

        string? Change(Operation operation) => Execute(new SetOperation(SelectedPartId!.Value, operation));
    }

    private void ShowOperations()
    {
        var part = SelectedPart;
        Operations = part is null ? [] : part.Operations.Select(o => Describe(part, o)).ToList() is var items
            && items.SequenceEqual(Operations) ? Operations : items;
        JointHoles = part is null ? [] : part.JointHoles.Concat(part.Calculated).Select(o => Describe(part, o)).ToList() is var joints
            && joints.SequenceEqual(JointHoles) ? JointHoles : joints;
        OperationsTitle = part is null ? Text.Get("OperationsNoPart") : NameOf(part);
        if (part?.AllOperations.Any(o => o.Id == _selectedOperation) != true) _selectedOperation = null;

        var operation = SelectedOperation;
        IsHoleSelected = operation is Hole;
        IsGrooveSelected = operation is Groove;
        if (part is null || operation is null)
        {
            (OperationChoices, _shownOperation) = ([], null);
        }
        else if (_shownOperation != (part.Id, operation, part.Size))
        {
            // Typing a number does not change the choices, and replacing them would close an open list.
            var choices = CreateChoices(part, operation);
            if (!SameChoices(choices, OperationChoices) || _shownOperation?.Item2.Id != operation.Id
                || _shownOperation?.Item1 != part.Id)
                OperationChoices = choices;
            _shownOperation = (part.Id, operation, part.Size);
        }

        OnPropertyChanged(nameof(SelectedOperationItem));
        OnPropertyChanged(nameof(SelectedJointItem));
        OnPropertyChanged(nameof(SelectedOperationId));
        AddHoleCommand.NotifyCanExecuteChanged();
        AddGrooveCommand.NotifyCanExecuteChanged();
        AddRebateCommand.NotifyCanExecuteChanged();
        RemoveOperationCommand.NotifyCanExecuteChanged();
    }

    private static bool SameChoices(IReadOnlyList<OperationChoice> a, IReadOnlyList<OperationChoice> b) =>
        a.Count == b.Count && a.Zip(b).All(x =>
            x.First.Id == x.Second.Id && x.First.Selected == x.Second.Selected && x.First.Options.SequenceEqual(x.Second.Options));

    private List<OperationChoice> CreateChoices(Part part, Operation operation)
    {
        var (uLow, uHigh, vLow, vHigh) = part.SidesAround(operation.Face);
        var id = operation.Id;
        Operation Current() => SelectedPart!.Operations.First(o => o.Id == id);
        void Change(Operation changed) => Do(new SetOperation(part.Id, changed));

        switch (operation)
        {
            case Hole hole:
                return
                [
                    Choice("OperationFace", Enum.GetValues<PartFace>().Select(part.SideOf), part.SideOf(hole.Face), s =>
                    {
                        // The old position may be outside the new face, so the hole moves to the middle of it.
                        var face = part.FaceAt(s);
                        var f = OperationGeometry.FrameOf(part, face);
                        var old = (Hole)Current();
                        var moved = old with
                        {
                            Face = face, U = new(Math.Floor(f.USize / 2)), V = new(Math.Floor(f.VSize / 2)),
                        };
                        Change(OperationGeometry.Check(part, old with { Face = face }) is null
                            && OperationGeometry.IsLarge(face) == OperationGeometry.IsLarge(old.Face)
                            ? old with { Face = face } : moved);
                    }),
                    Choice("HoleUFrom", [uLow, uHigh], hole.U.FromEnd ? uHigh : uLow, s =>
                        Change((Hole)Current() with { U = Flip(((Hole)Current()).U, s == uHigh, 0) })),
                    Choice("HoleVFrom", [vLow, vHigh], hole.V.FromEnd ? vHigh : vLow, s =>
                        Change((Hole)Current() with { V = Flip(((Hole)Current()).V, s == vHigh, 1) })),
                ];
            case Groove groove:
                var (low, high) = groove.AlongU ? (vLow, vHigh) : (uLow, uHigh);
                return
                [
                    Choice("OperationFace", [part.SideOf(PartFace.Low), part.SideOf(PartFace.High)], part.SideOf(groove.Face),
                        s => Change((Groove)Current() with { Face = part.FaceAt(s) })),
                    Choice("GrooveFrom", [uLow, uHigh, vLow, vHigh], groove.Distance.FromEnd ? high : low, s =>
                        Change((Groove)Current() with
                        {
                            AlongU = s == vLow || s == vHigh,
                            Distance = ((Groove)Current()).Distance with { FromEnd = s == uHigh || s == vHigh },
                        })),
                ];
            default:
                return [];
        }

        OperationChoice Choice(string name, IEnumerable<CabinetSide> sides, CabinetSide current, Action<CabinetSide> change) =>
            new(name, Text.Get(name), sides.Select(s => new SideOption(Text.Get("Side" + s), s)).ToList(), current, change);

        // Measuring from the other edge does not move the hole.
        Measure Flip(Measure measure, bool fromEnd, int direction)
        {
            var f = OperationGeometry.FrameOf(SelectedPart!, operation.Face);
            return measure.FromEnd == fromEnd ? measure
                : new Measure((direction == 0 ? f.USize : f.VSize) - measure.Offset, fromEnd);
        }
    }

    private static OperationItem Describe(Part part, Operation operation)
    {
        string Side(CabinetSide side) => Text.Get("Side" + side).ToLower();
        var (uLow, uHigh, vLow, vHigh) = part.SidesAround(operation.Face);
        var face = Side(part.SideOf(operation.Face));
        return operation switch
        {
            Hole h => new(h.Id,
                string.Format(Text.Get("HoleName"), Format(h.Diameter), h.Depth is { } d ? Format(d) : Text.Get("HoleThrough")),
                string.Format(Text.Get("HoleDetails"), face,
                    Format(h.U.Offset), Side(h.U.FromEnd ? uHigh : uLow), Format(h.V.Offset), Side(h.V.FromEnd ? vHigh : vLow)),
                MarkColors.Of(h.Purpose).ToString()),
            Groove g => new(g.Id,
                string.Format(Text.Get(OperationGeometry.IsRebate(part, g) ? "RebateName" : "GrooveName"), Format(g.Width), Format(g.Depth)),
                string.Format(Text.Get("GrooveDetails"), face, Format(g.Distance.Offset),
                    Side((g.AlongU, g.Distance.FromEnd) switch
                    {
                        (true, false) => vLow, (true, true) => vHigh, (false, false) => uLow, _ => uHigh,
                    })),
                "Transparent"),
            _ => throw new InvalidOperationException(),
        };
    }
}
