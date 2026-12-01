using Furniture.App.Resources;
using Furniture.Core.Doors;
using Furniture.Core.Editing;
using Furniture.Core.Sections;

namespace Furniture.App.ViewModels;

/// <summary>The doors of the selected section, and hinges.</summary>
public sealed partial class MainViewModel
{
    public IReadOnlyList<FittingOption> MountOptions { get; } = OptionsOf<DoorMount>("Mount");

    public IReadOnlyList<FittingOption> HingeSideOptions { get; } = OptionsOf<DoorSide>("HingeSide");

    public IReadOnlyList<FittingOption> HingeOptions { get; } = OptionsOf<HingeType>("Hinge");

    /// <summary>The measurements of inset doors and hinges.</summary>
    public IReadOnlyList<StandardField> HingeFields { get; private set; } = [];

    /// <summary>What the lists of doors are for.</summary>
    public SectionId DoorTarget => _selectedSection;

    public bool HasSectionDoors => SelectedDoors is not null;

    /// <summary>With two or more doors, the outer ones open outwards.</summary>
    public bool CanSetHingeSide => SelectedDoors is { Count: 1 };

    public FittingOption? SectionMount
    {
        get => SelectedDoors is { } doors ? MountOptions.First(o => o.Value.Equals(doors.Mount)) : null;
        set
        {
            if (value is not null && SelectedDoors is { } doors && !value.Value.Equals(doors.Mount))
                Do(new SetDoorMount(_selectedSection, (DoorMount)value.Value));
        }
    }

    public FittingOption? SectionHinges
    {
        get => SelectedDoors is { } doors ? HingeSideOptions.First(o => o.Value.Equals(doors.Hinges)) : null;
        set
        {
            if (value is not null && SelectedDoors is { } doors && !value.Value.Equals(doors.Hinges))
                Do(new SetDoorHinges(_selectedSection, (DoorSide)value.Value));
        }
    }

    public FittingOption? HingeChoice
    {
        get => HingeOptions.First(o => o.Value.Equals(_document.Standards.Hinges.Type));
        set
        {
            var s = _document.Standards;
            if (value is not null && !value.Value.Equals(s.Hinges.Type))
                SetStandards(s with { Hinges = s.Hinges with { Type = (HingeType)value.Value } });
        }
    }

    private DoorSet? SelectedDoors => DoorSet.Find(
        _document.Parameters.Doors, _selectedSection == Interior.Id ? null : _selectedSection);

    private void ShowDoorChoices()
    {
        OnPropertyChanged(nameof(DoorTarget));
        OnPropertyChanged(nameof(HasSectionDoors));
        OnPropertyChanged(nameof(CanSetHingeSide));
        OnPropertyChanged(nameof(SectionMount));
        OnPropertyChanged(nameof(SectionHinges));
    }
}
