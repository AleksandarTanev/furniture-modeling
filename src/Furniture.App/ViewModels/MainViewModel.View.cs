using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Parts;
using Furniture.Rendering;

namespace Furniture.App.ViewModels;

/// <summary>A dimension line in the 3D view.</summary>
public sealed record DimensionLine(Point3 From, Point3 To, string Text);

/// <summary>What the 3D view shows. Nothing here changes the project or its history.</summary>
public sealed partial class MainViewModel
{
    private readonly HashSet<PartId> _hidden = [];

    [ObservableProperty]
    private ViewKind _view = ViewKind.Perspective;

    [ObservableProperty]
    private bool _isTransparent;

    [ObservableProperty]
    private bool _showDimensions;

    [ObservableProperty]
    private bool _isMeasuring;

    [ObservableProperty]
    private string _measureText = "";

    /// <summary>The parts that are not shown, doors included when they are switched off.</summary>
    [ObservableProperty]
    private IReadOnlySet<PartId> _hiddenParts = new HashSet<PartId>();

    [ObservableProperty]
    private IReadOnlyList<DimensionLine> _dimensions = [];

    /// <summary>None, one or two points.</summary>
    [ObservableProperty]
    private IReadOnlyList<Point3> _measuredPoints = [];

    /// <summary>Whether only one part is shown. The camera then looks at that part, and turns around it.</summary>
    [ObservableProperty]
    private bool _isIsolated;

    /// <summary>The camera should show everything that is visible.</summary>
    public event Action? FitRequested;

    private bool CanShowAll => HiddenParts.Count > 0 || !ShowDoors;

    /// <summary>Takes a clicked point. Null means that there is no point there.</summary>
    public void Measure(Point3? point)
    {
        if (!IsMeasuring || point is not { } p) return;

        MeasuredPoints = MeasuredPoints.Count == 1 ? [MeasuredPoints[0], p] : [p];
        ShowMeasurement();
    }

    partial void OnIsMeasuringChanged(bool value) => ClearMeasurement();

    partial void OnShowDimensionsChanged(bool value) => ShowBodyDimensions();

    partial void OnShowDoorsChanged(bool value) => ShowHidden();

    [RelayCommand]
    private void SetView(ViewKind view) => View = view;

    [RelayCommand(CanExecute = nameof(IsPartSelected))]
    private void HidePart()
    {
        _hidden.Add(SelectedPartId!.Value);
        SelectPart(null);
        ShowHidden();
    }

    [RelayCommand(CanExecute = nameof(IsPartSelected))]
    private void IsolatePart()
    {
        _hidden.Clear();
        _hidden.UnionWith(Parts.Select(p => p.Id).Where(id => id != SelectedPartId));
        if (SelectedPart is { Kind: PartKind.Door or PartKind.DrawerFront }) ShowDoors = true;
        ShowHidden();
        IsIsolated = true;
        FitRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanShowAll))]
    private void ShowAll()
    {
        _hidden.Clear();
        ShowDoors = true;
        ShowHidden();
        EndIsolation();
    }

    /// <summary>The camera was close to one part, so it returns to the whole cabinet.</summary>
    private void EndIsolation()
    {
        if (!IsIsolated) return;

        IsIsolated = false;
        FitRequested?.Invoke();
    }

    private void ShowHidden()
    {
        var hidden = Parts.Where(p => _hidden.Contains(p.Id) || (!ShowDoors && p.Kind is PartKind.Door or PartKind.DrawerFront))
            .Select(p => p.Id).ToHashSet();
        if (!hidden.SetEquals(HiddenParts)) HiddenParts = hidden;

        foreach (var item in Tree) Mark(item);
        ShowAllCommand.NotifyCanExecuteChanged();

        void Mark(TreeItem item)
        {
            item.IsHidden = item.Part is { } id && hidden.Contains(id);
            foreach (var child in item.Children) Mark(child);
        }
    }

    /// <summary>Called when the cabinet has changed. A measurement of the old cabinet would be wrong.</summary>
    private void ShowViewOfCabinet()
    {
        ClearMeasurement();
        ShowFittingShapes();
        ShowHidden();
        ShowBodyDimensions();
    }

    private void ShowBodyDimensions()
    {
        if (!ShowDimensions)
        {
            Dimensions = [];
            return;
        }

        var p = _document.Parameters;
        var gap = Math.Max(60m, Math.Round(Math.Max(p.Width, Math.Max(p.Height, p.Depth)) * 0.07m));
        Dimensions =
        [
            new(new(0m, -gap, -gap), new(p.Width, -gap, -gap), Format(p.Width)),
            new(new(-gap, p.Depth + gap, 0m), new(-gap, p.Depth + gap, p.Height), Format(p.Height)),
            new(new(-gap, 0m, -gap), new(-gap, p.Depth, -gap), Format(p.Depth)),
        ];
    }

    private void ClearMeasurement()
    {
        MeasuredPoints = [];
        ShowMeasurement();
    }

    private void ShowMeasurement()
    {
        if (!IsMeasuring)
        {
            MeasureText = "";
        }
        else if (MeasuredPoints.Count == 2)
        {
            var m = new Measurement(MeasuredPoints[0], MeasuredPoints[1]);
            MeasureText = string.Format(
                Text.Get("MeasureResult"), Format(m.Distance), Format(m.X), Format(m.Y), Format(m.Z));
        }
        else
        {
            MeasureText = Text.Get(MeasuredPoints.Count == 0 ? "MeasureFirst" : "MeasureSecond");
        }
    }
}
