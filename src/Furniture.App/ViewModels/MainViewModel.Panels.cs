using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Editing;
using Furniture.Core.Panels;
using Furniture.Core.Parts;

namespace Furniture.App.ViewModels;

public sealed record OrientationOption(string Name, PanelOrientation Value);

public sealed record AxisOption(string Name, Axis Value);

/// <summary>A panel to move with, or none.</summary>
public sealed record LeadOption(string Name, PartId? Panel);

/// <summary>
/// Where a free panel is along one axis: what it is attached to, and the distance, which can be typed. The rows stay while
/// the same panel is selected, so that a field is not replaced while it is typed in.
/// </summary>
public sealed partial class AnchorRow(string label, FieldViewModel offset) : ObservableObject
{
    [ObservableProperty]
    private string _description = "";

    public string Label { get; } = label;

    public FieldViewModel Offset { get; } = offset;
}

/// <summary>Free panels: adding, removing, size, how they lie, and where they are.</summary>
public sealed partial class MainViewModel
{
    private static readonly Axis[] AllAxes = [Axis.X, Axis.Y, Axis.Z];

    /// <summary>The panel as it was when a drag began, and the parts it may snap to.</summary>
    private (FreePanel Panel, IReadOnlyList<Part> Parts)? _drag;

    [ObservableProperty]
    private IReadOnlyList<AnchorRow> _panelAnchors = [];

    [ObservableProperty]
    private string _copyCount = "1";

    [ObservableProperty]
    private string _copyDistance = "";

    [ObservableProperty]
    private IReadOnlyList<LeadOption> _leadOptions = [];

    /// <summary>Such as "Moves with it: Panel 2, Panel 3", or empty.</summary>
    [ObservableProperty]
    private string _groupText = "";

    private PartId? _shownPanel;

    public IReadOnlyList<AxisOption> CopyAxes { get; } =
        AllAxes.Select(a => new AxisOption(Text.Get("PanelAxis" + a), a)).ToList();

    /// <summary>The direction of copies. Choosing it sets the distance to the size of the panel that way.</summary>
    public AxisOption CopyAxis
    {
        get => _copyAxis ??= CopyAxes[0];
        set
        {
            if (value is null || !SetProperty(ref _copyAxis, value)) return;
            if (SelectedPanel is { } panel) CopyDistance = Format(panel.SizeAlong(value.Value));
        }
    }

    private AxisOption? _copyAxis;

    /// <summary>The panel this one moves with: the one it is attached to along all axes.</summary>
    public LeadOption? PanelLead
    {
        get => LeadOptions.FirstOrDefault(o => o.Panel == LeadOf(SelectedPanel));
        set
        {
            if (value is null || SelectedPanel is not { } panel || value.Panel == LeadOf(panel)) return;
            Do(value.Panel is { } lead
                ? new JoinPanelGroup(panel.Id, lead, _document.Parts)
                : new LeavePanelGroup(panel.Id, _document.Parts));
        }
    }

    private static PartId? LeadOf(FreePanel? panel) =>
        panel is not null && panel.X.Part is { } id && panel.Y.Part == id && panel.Z.Part == id ? id : null;

    [RelayCommand(CanExecute = nameof(IsPanelSelected))]
    private void CopyPanel()
    {
        if (SelectedPanel is not { } panel) return;
        if (!int.TryParse(CopyCount, NumberStyles.None, CultureInfo.CurrentCulture, out var count) || count < 1)
        {
            ErrorMessage = Text.Get("PanelCopyCount");
            return;
        }

        if (!TryParse(CopyDistance, out var distance))
        {
            ErrorMessage = Text.Get("ErrorNotANumber");
            return;
        }

        var before = _document.Parameters.FreePanels.Count;
        Do(new CopyFreePanels(panel.Id, CopyAxis.Value, distance, count));
        var made = _document.Parameters.FreePanels.Count - before;
        if (made > 0) Notice = string.Format(CultureInfo.CurrentCulture, Text.Get("PanelCopied"), made);
    }

    [RelayCommand(CanExecute = nameof(IsPanelSelected))]
    private void MirrorPanel()
    {
        if (SelectedPanel is not { } panel) return;
        var before = _document.Parameters.FreePanels.Count;
        Do(new MirrorFreePanels(panel.Id, _document.Parts));
        var made = _document.Parameters.FreePanels.Count - before;
        if (made > 0) Notice = string.Format(CultureInfo.CurrentCulture, Text.Get("PanelMirrored"), made);
    }

    public FieldViewModel PanelLength { get; private set; } = null!;

    public FieldViewModel PanelWidth { get; private set; } = null!;

    private FieldViewModel[] PanelOffsets { get; set; } = [];

    private IEnumerable<FieldViewModel> PanelFields => [PanelLength, PanelWidth, .. PanelOffsets];

    private FreePanel? SelectedPanel =>
        _document.Parameters.FreePanels.FirstOrDefault(p => p.Id == SelectedPartId);

    public bool IsPanelSelected => SelectedPanel is not null;

    public IReadOnlyList<OrientationOption> OrientationOptions { get; } =
        Enum.GetValues<PanelOrientation>().Select(o => new OrientationOption(Text.Get("Orientation" + o), o)).ToList();

    public OrientationOption? PanelOrientation
    {
        get => OrientationOptions.FirstOrDefault(o => o.Value == SelectedPanel?.Orientation);
        set
        {
            if (value is null || SelectedPanel is not { } panel || value.Value == panel.Orientation) return;
            Do(new SetFreePanel(panel with { Orientation = value.Value }));
        }
    }

    private void CreatePanelFields()
    {
        PanelLength = PanelSizeField(p => p.Length, (p, v) => p with { Length = v });
        PanelWidth = PanelSizeField(p => p.Width, (p, v) => p with { Width = v });
        PanelOffsets = AllAxes.Select(axis => PanelSizeField(p => p[axis].Offset, (p, v) => p.With(axis, p[axis] with { Offset = v })))
            .ToArray();
    }

    private FieldViewModel PanelSizeField(Func<FreePanel, decimal> read, Func<FreePanel, decimal, FreePanel> change) => new(
        () => _document,
        () => SelectedPanel is { } panel ? Format(read(panel)) : "",
        text => SelectedPanel is not { } panel ? null
            : TryParse(text, out var value) ? Execute(new SetFreePanel(change(panel, value))) : Text.Get("ErrorNotANumber"),
        Refresh);

    /// <summary>A panel of 400 × 300 of the normal board, lying on the bottom, at the front, in the middle.</summary>
    [RelayCommand]
    private void AddPanel()
    {
        CommitEdits();
        var bottom = Parts.First(p => p.Slot.Role == PartRole.Bottom);
        var panel = new FreePanel(PartId.New(), 400m, 300m, Core.Panels.PanelOrientation.Lying, _document.Standards.Board,
            new AxisAnchor(null, AnchorPoint.Center, AnchorPoint.Center, 0m),
            AxisAnchor.Body(0m),
            new AxisAnchor(bottom.Id, AnchorPoint.High, AnchorPoint.Low, 0m));
        if (Execute(new SetFreePanel(panel)) is { } error)
        {
            ErrorMessage = error;
            return;
        }

        SelectPart(panel.Id);
    }

    [RelayCommand(CanExecute = nameof(IsPanelSelected))]
    private void RemovePanel()
    {
        CommitEdits();
        if (Execute(new RemoveFreePanel(SelectedPartId!.Value)) is { } error) ErrorMessage = error;
        else SelectPart(null);
    }

    /// <summary>A drag of the selected panel in the 3D view begins. The whole drag is one undo step.</summary>
    public void BeginPanelDrag(PartId id)
    {
        CommitEdits();
        if (_document.Parameters.FreePanels.FirstOrDefault(p => p.Id == id) is not { } panel) return;
        _document.BeginGroup();
        _drag = (panel, _document.Parts);
    }

    /// <summary>Moves the panel near origin along the axes, snapped to the parts within tolerance (mm).</summary>
    public void DragPanel(Point3 origin, IReadOnlyList<Axis> axes, decimal tolerance)
    {
        if (_drag is not { } drag) return;
        var snapped = FreePanels.Snap(drag.Panel, origin, axes, tolerance, drag.Parts, FreePanels.Body(_document.Parameters));
        if (Execute(new SetFreePanel(snapped)) is { } error) ErrorMessage = error;
    }

    public void EndPanelDrag()
    {
        if (_drag is null) return;
        _drag = null;
        _document.EndGroup();
        RestoreFields();
    }

    private void ShowPanel()
    {
        OnPropertyChanged(nameof(IsPanelSelected));
        OnPropertyChanged(nameof(PanelOrientation));
        RemovePanelCommand.NotifyCanExecuteChanged();
        CopyPanelCommand.NotifyCanExecuteChanged();
        MirrorPanelCommand.NotifyCanExecuteChanged();
        if (SelectedPanel is not { } panel)
        {
            (PanelAnchors, LeadOptions, GroupText, _shownPanel) = ([], [], "", null);
            return;
        }

        // A new selection starts with one copy, next to it across the width.
        if (_shownPanel != panel.Id)
        {
            _shownPanel = panel.Id;
            CopyCount = "1";
            _copyAxis = CopyAxes[0];
            OnPropertyChanged(nameof(CopyAxis));
            CopyDistance = Format(panel.SizeAlong(Axis.X));
        }

        // A panel cannot move with a panel that moves with it.
        var panels = _document.Parameters.FreePanels;
        var group = PanelGroups.GroupOf(panels, panel.Id).Select(p => p.Id).ToHashSet();
        string Name(PartId id) => NameOf(Parts.First(p => p.Id == id));
        var leads = panels.Where(p => !group.Contains(p.Id)).Select(p => new LeadOption(Name(p.Id), p.Id))
            .Prepend(new LeadOption(Text.Get("PanelLeadNone"), null)).ToList();
        if (!leads.SequenceEqual(LeadOptions)) LeadOptions = leads;
        OnPropertyChanged(nameof(PanelLead));
        GroupText = group.Count > 1
            ? string.Format(CultureInfo.CurrentCulture, Text.Get("PanelGroup"), string.Join(", ", group.Where(id => id != panel.Id).Select(Name)))
            : "";

        if (PanelAnchors.Count == 0)
            PanelAnchors = AllAxes.Select((axis, i) => new AnchorRow(Text.Get("PanelAxis" + axis), PanelOffsets[i])).ToList();
        for (var i = 0; i < AllAxes.Length; i++) PanelAnchors[i].Description = Describe(panel, AllAxes[i]);
    }

    /// <summary>Such as "left of the panel at the right of Left side, plus".</summary>
    private string Describe(FreePanel panel, Axis axis)
    {
        var anchor = panel[axis];
        var target = anchor.Part is { } id && Parts.FirstOrDefault(p => p.Id == id) is { } part ? NameOf(part) : Text.Get("PanelBody");
        return string.Format(CultureInfo.CurrentCulture, Text.Get("PanelAnchor"),
            Text.Get($"Point{axis}{anchor.Own}"), Text.Get($"Point{axis}{anchor.Target}"), target);
    }
}
