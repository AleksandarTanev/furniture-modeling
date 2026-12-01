using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Furniture.App.Resources;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Rendering;

namespace Furniture.App.ViewModels;

/// <summary>A row of the legend: a color, its meaning, and whether it is drawn.</summary>
public sealed partial class MarkViewModel(string id, string color, bool isShown) : ObservableObject
{
    [ObservableProperty]
    private bool _isShown = isShown;

    public string Id { get; } = id;

    public string Name { get; } = Text.Get(id);

    public string Color { get; } = color;
}

/// <summary>What is drawn on and in the parts. Like the rest of the view, it never changes the project.</summary>
public sealed partial class MainViewModel
{
    private readonly Dictionary<HolePurpose, MarkViewModel> _holeMarks = Enum.GetValues<HolePurpose>()
        .ToDictionary(p => p, p => new MarkViewModel("Mark" + p, MarkColors.Of(p).ToString(), true));

    private readonly MarkViewModel _bandMark = new("MarkBands", MarkColors.Band.ToString(), true);
    private readonly MarkViewModel _grainMark = new("MarkGrain", MarkColors.Grain.ToString(), false);
    private readonly MarkViewModel _fittingMark = new("MarkFittings", MarkColors.Of(HardwareKind.Leg).ToString(), true);

    [ObservableProperty]
    private ViewMarks _marks = ViewMarks.Default;

    /// <summary>The fittings to draw. Empty when they are switched off.</summary>
    [ObservableProperty]
    private IReadOnlyList<FittingShape> _fittingShapes = [];

    /// <summary>The legend.</summary>
    public IReadOnlyList<MarkViewModel> MarkItems { get; private set; } = [];

    private void CreateMarks()
    {
        MarkItems = [.. _holeMarks.Values, _fittingMark, _bandMark, _grainMark];
        foreach (var mark in MarkItems) mark.PropertyChanged += OnMarkChanged;
    }

    private void OnMarkChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender == _fittingMark)
        {
            ShowFittingShapes();
            return;
        }

        Marks = new ViewMarks(
            _holeMarks.Where(m => !m.Value.IsShown).Select(m => m.Key).ToHashSet(), _bandMark.IsShown, _grainMark.IsShown);
    }

    private void ShowFittingShapes() => FittingShapes = _fittingMark.IsShown
        ? FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards) : [];
}
