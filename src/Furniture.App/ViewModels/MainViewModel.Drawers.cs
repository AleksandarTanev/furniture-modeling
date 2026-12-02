using Furniture.App.Resources;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.App.ViewModels;

/// <summary>The drawers of the selected section, and slides.</summary>
public sealed partial class MainViewModel
{
    /// <summary>The number of drawers of the selected section.</summary>
    public FieldViewModel SectionDrawers { get; }

    /// <summary>Such as "300; ; 140", from the bottom. Empty is automatic.</summary>
    public FieldViewModel DrawerHeights { get; }

    public IReadOnlyList<FittingOption> DrawerFrontOptions { get; } = OptionsOf<DrawerFront>("DrawerFront");

    public IReadOnlyList<FittingOption> SlideOptions { get; } = OptionsOf<SlideType>("Slides");

    public IReadOnlyList<FittingOption> CornerOptions { get; } = OptionsOf<BoxCorners>("Corners");

    public FittingOption? CornerChoice
    {
        get => CornerOptions.First(o => o.Value.Equals(_document.Standards.Drawers.Corners));
        set
        {
            var s = _document.Standards;
            if (value is not null && !value.Value.Equals(s.Drawers.Corners))
                SetStandards(s with { Drawers = s.Drawers with { Corners = (BoxCorners)value.Value } });
        }
    }

    /// <summary>The measurements of drawers and slides.</summary>
    public IReadOnlyList<StandardField> DrawerFields { get; private set; } = [];

    public bool CanSetDrawers => IsSectionSelected && SelectedSection is Space;

    public bool HasSectionDrawers => SelectedDrawers is not null;

    public FittingOption? SectionDrawerFront
    {
        get => SelectedDrawers is { } drawers ? DrawerFrontOptions.First(o => o.Value.Equals(drawers.Front)) : null;
        set
        {
            if (value is null || SelectedDrawers is not { } drawers || value.Value.Equals(drawers.Front)) return;
            Do(new SetDrawerFront(_selectedSection, (DrawerFront)value.Value));
            Doors.Restore();
            SectionDoors.Restore();
        }
    }

    public FittingOption? SlideChoice
    {
        get => SlideOptions.First(o => o.Value.Equals(_document.Standards.Drawers.Type));
        set
        {
            var s = _document.Standards;
            if (value is not null && !value.Value.Equals(s.Drawers.Type))
                SetStandards(s with { Drawers = s.Drawers with { Type = (SlideType)value.Value } });
        }
    }

    public Material? DrawerBoard
    {
        get => _document.Standards.DrawerBoard;
        set
        {
            if (value is not null && value != DrawerBoard) SetStandards(_document.Standards with { DrawerBoard = value });
        }
    }

    public Material? DrawerBottom
    {
        get => _document.Standards.DrawerBottom;
        set
        {
            if (value is not null && value != DrawerBottom) SetStandards(_document.Standards with { DrawerBottom = value });
        }
    }

    private DrawerSet? SelectedDrawers => DrawerSet.Find(_document.Parameters.Drawers, _selectedSection);

    private FieldViewModel CreateDrawerHeightsField() => new(
        () => _document,
        () => SelectedDrawers is { Heights.Count: > 0 } drawers
            ? string.Join("; ", drawers.Heights.Select(h => h is { } height ? Format(height) : "")).TrimEnd() : "",
        text =>
        {
            if (SelectedDrawers is null) return null;
            if (string.IsNullOrWhiteSpace(text)) return Execute(new SetDrawerHeights(_selectedSection, ValueList<decimal?>.Empty));

            var heights = new List<decimal?>();
            foreach (var item in text.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(item)) heights.Add(null);
                else if (TryParse(item, out var value)) heights.Add(value);
                else return Text.Get("ErrorNotANumber");
            }

            return Execute(new SetDrawerHeights(_selectedSection, new(heights)));
        },
        Refresh);

    private void ShowDrawerChoices()
    {
        OnPropertyChanged(nameof(CanSetDrawers));
        OnPropertyChanged(nameof(HasSectionDrawers));
        OnPropertyChanged(nameof(SectionDrawerFront));
    }
}
