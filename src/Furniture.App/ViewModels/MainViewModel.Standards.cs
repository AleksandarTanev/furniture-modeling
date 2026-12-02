using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

public sealed record JointOption(string Name, JointType Type);

public sealed record FittingOption(string Name, Enum Value);

/// <summary>A numeric rule of the standards.</summary>
public sealed record StandardField(string Id, string Label, FieldViewModel Field);

/// <summary>The standards of the project, and the library for new projects.</summary>
public sealed partial class MainViewModel
{
    private readonly ILibraryStore _libraryStore;
    private Library _library = null!;
    private bool _isLibraryUsable;

    [ObservableProperty]
    private IReadOnlyList<Material> _boardOptions = [];

    [ObservableProperty]
    private IReadOnlyList<EdgeBand> _bandOptions = [];

    /// <summary>Something the user should know, that is not an error.</summary>
    [ObservableProperty]
    private string _notice = "";

    public IReadOnlyList<StandardField> StandardFields { get; private set; } = [];

    public Material? Board
    {
        get => _document.Standards.Board;
        set
        {
            if (value is not null && value != Board) SetStandards(_document.Standards with { Board = value });
        }
    }

    public Material? BackPanel
    {
        get => _document.Standards.BackPanel;
        set
        {
            if (value is not null && value != BackPanel) SetStandards(_document.Standards with { BackPanel = value });
        }
    }

    public EdgeBand? Band
    {
        get => _document.Standards.Band;
        set
        {
            if (value is not null && value != Band) SetStandards(_document.Standards with { Band = value });
        }
    }

    private bool IsLibraryUsable => _isLibraryUsable;

    /// <summary>Opens the library. If that fails, the examples are used and the library is not touched.</summary>
    private void LoadLibrary()
    {
        try
        {
            _library = _libraryStore.Load();
            _isLibraryUsable = true;
            FittingModels = _library.Models;
        }
        catch (LibraryException e)
        {
            _library = new Library(WorkshopStandards.Default, 0);
            Notice = Text.Get("Library" + e.Error);
        }
    }

    private CabinetDocument CreateDocument() => new(new CabinetParameters(800m, 720m, 560m), _library.Standards);

    /// <summary>Opens the editor of the library. Projects, the open one included, do not change.</summary>
    [RelayCommand(CanExecute = nameof(IsLibraryUsable))]
    private void EditLibrary()
    {
        CommitEdits();
        if (!ReloadLibrary()) return;
        if (_dialogs.EditLibrary(_library.Standards) is { } edited && edited != _library.Standards) SaveLibrary(edited);
        ShowStandards();
        ShowPart();
    }

    /// <summary>Models of manufacturers that are drawn instead of the simple shapes of fittings. Only for display.</summary>
    [ObservableProperty]
    private IReadOnlyList<FittingModel> _fittingModels = [];

    /// <summary>Opens the window of the models of fittings, beside the cabinet.</summary>
    [RelayCommand(CanExecute = nameof(IsLibraryUsable))]
    private void EditModels()
    {
        CommitEdits();
        if (!ReloadLibrary()) return;
        FittingModels = _library.Models;
        _dialogs.ShowModels(new FittingModelsViewModel(_library.Models, ApplyModels));
    }

    /// <summary>Saves the models in the library and shows them. Returns an error message, or null.</summary>
    private string? ApplyModels(IReadOnlyList<FittingModel> models)
    {
        try
        {
            _library = _libraryStore.SaveModels(models, _library.Version);
            FittingModels = _library.Models;
            return null;
        }
        catch (LibraryException e)
        {
            return Text.Get("Library" + e.Error);
        }
    }

    /// <summary>The rules of this project become the rules for new projects.</summary>
    [RelayCommand(CanExecute = nameof(IsLibraryUsable))]
    private void SaveAsDefault()
    {
        CommitEdits();
        if (!ReloadLibrary()) return;

        var lists = _library.Standards;
        var (board, back, band) = (_document.Standards.Board, _document.Standards.BackPanel, _document.Standards.Band);
        if (SaveLibrary(_document.Standards with
        {
            Materials = new(lists.Materials.Concat([board, back, _document.Standards.DrawerBoard, _document.Standards.DrawerBottom]).DistinctBy(m => m.Name)),
            Bands = new(lists.Bands.Append(band).DistinctBy(b => b.Name)),
        }))
            Notice = Text.Get("DefaultsSaved");
    }

    /// <summary>This project gets the rules for new projects. Can be undone.</summary>
    [RelayCommand]
    private void UseDefault()
    {
        if (_isLibraryUsable && !ReloadLibrary()) return;
        SetStandards(_library.Standards with
        {
            Materials = new(_document.Standards.Materials.Concat(_library.Standards.Materials).Distinct()),
            Bands = new(_document.Standards.Bands.Concat(_library.Standards.Bands).Distinct()),
        });
    }

    private bool ReloadLibrary()
    {
        try
        {
            _library = _libraryStore.Load();
            return true;
        }
        catch (LibraryException e)
        {
            _dialogs.ShowError(Text.Get("Library" + e.Error));
            return false;
        }
    }

    private bool SaveLibrary(WorkshopStandards standards)
    {
        try
        {
            _library = _libraryStore.Save(standards, _library.Version);
            return true;
        }
        catch (LibraryException e)
        {
            _dialogs.ShowError(Text.Get("Library" + e.Error));
            return false;
        }
    }

    /// <summary>Changes the standards of the project, and tells which parts lose their own material.</summary>
    private void SetStandards(WorkshopStandards standards)
    {
        CommitEdits();
        var error = ExecuteStandards(standards);
        CommitEdits();
        if (error is not null) ErrorMessage = error;
    }

    private string? ExecuteStandards(WorkshopStandards standards)
    {
        var before = _document.Parts.Where(p => _document.Parameters.Overrides[p.Id].Material is not null)
            .Select(p => p.Id).ToList();
        if (_document.Execute(new SetStandards(standards)) is { } error) return Describe(error);

        var lost = _document.Parts
            .Where(p => before.Contains(p.Id) && _document.Parameters.Overrides[p.Id].Material is null)
            .Select(NameOf).ToList();
        Notice = lost.Count == 0 ? "" : string.Format(Text.Get("MaterialsReset"), string.Join(", ", lost));
        return null;
    }

    /// <summary>The measurements of back, shelf pins and base.</summary>
    public IReadOnlyList<StandardField> FittingFields { get; private set; } = [];

    public IReadOnlyList<FittingOption> BackOptions { get; } = OptionsOf<BackType>("Back");

    public IReadOnlyList<FittingOption> PinOptions { get; } = OptionsOf<PinMode>("Pins");

    public IReadOnlyList<FittingOption> BaseOptions { get; } = OptionsOf<BaseType>("Base");

    [ObservableProperty]
    private string _fittingNotices = "";

    [ObservableProperty]
    private string _hardware = "";

    private FittingStandards Fittings => _document.Standards.Fittings;

    public FittingOption? BackChoice
    {
        get => BackOptions.First(o => o.Value.Equals(Fittings.Back));
        set => SetFitting(value, Fittings.Back, v => Fittings with { Back = (BackType)v });
    }

    public FittingOption? PinChoice
    {
        get => PinOptions.First(o => o.Value.Equals(Fittings.Pins));
        set => SetFitting(value, Fittings.Pins, v => Fittings with { Pins = (PinMode)v });
    }

    public FittingOption? BaseChoice
    {
        get => BaseOptions.First(o => o.Value.Equals(Fittings.Base));
        set => SetFitting(value, Fittings.Base, v => Fittings with { Base = (BaseType)v });
    }

    private static List<FittingOption> OptionsOf<T>(string name) where T : struct, Enum =>
        Enum.GetValues<T>().Select(v => new FittingOption(Text.Get($"Fitting{name}{v}"), v)).ToList();

    private void SetFitting(FittingOption? option, Enum current, Func<Enum, FittingStandards> change)
    {
        if (option is not null && !option.Value.Equals(current))
            SetStandards(_document.Standards with { Fittings = change(option.Value) });
    }

    private void ShowFittings()
    {
        var (p, s) = (_document.Parameters, _document.Standards);
        FittingNotices = string.Join(Environment.NewLine, FittingBuilder.FindNotices(Parts, p, s).Select(n => string.Format(
            Text.Get(n.Kind switch
            {
                FittingNoticeKind.NoPinHole => "NoticeNoPinHole",
                FittingNoticeKind.HingeWithoutBoard => "NoticeHingeWithoutBoard",
                FittingNoticeKind.HingeMeetsShelf => "NoticeHingeMeetsShelf",
                FittingNoticeKind.HingeMoved => n.Difference > 0 ? "NoticeHingeUp" : "NoticeHingeDown",
                _ => n.Difference > 0 ? "NoticeHigher" : "NoticeLower",
            }),
            NameOf(n.Part), n.Other is { } other ? NameOf(other) : Format(Math.Abs(n.Difference)))));
        var legs = FittingBuilder.Legs(p, s);
        Hardware = string.Join(", ", FittingBuilder.Hardware(Parts, p, s)
            .Select(h => $"{h.Quantity} × {Text.Get("Hardware" + h.Kind)}" + (h.Length is { } length ? " " + Format(length) : "")))
            + (legs.Count == 0 ? "" : " " + string.Format(Text.Get("LegPositions"),
                string.Join(" / ", legs.Select(l => Format(l.X)).Distinct()), string.Join(" / ", legs.Select(l => Format(l.Y)).Distinct())));
        OnPropertyChanged(nameof(BackChoice));
        OnPropertyChanged(nameof(PinChoice));
        OnPropertyChanged(nameof(BaseChoice));
        OnPropertyChanged(nameof(HingeChoice));
        OnPropertyChanged(nameof(SlideChoice));
        OnPropertyChanged(nameof(CornerChoice));
    }

    /// <summary>The measurements of joints.</summary>
    public IReadOnlyList<StandardField> JointFields { get; private set; } = [];

    public IReadOnlyList<JointOption> JointOptions { get; } =
        Enum.GetValues<JointType>().Select(t => new JointOption(Text.Get("Joint" + t), t)).ToList();

    [ObservableProperty]
    private string _jointWarnings = "";

    public JointOption? TopBottomJoint
    {
        get => OptionOf(Joints.TopBottom);
        set => SetJoint(value, Joints.TopBottom, t => Joints with { TopBottom = t });
    }

    public JointOption? ShelfJoint
    {
        get => OptionOf(Joints.Shelf);
        set => SetJoint(value, Joints.Shelf, t => Joints with { Shelf = t });
    }

    public JointOption? DividerJoint
    {
        get => OptionOf(Joints.Divider);
        set => SetJoint(value, Joints.Divider, t => Joints with { Divider = t });
    }

    private JointStandards Joints => _document.Standards.Joints;

    private JointOption OptionOf(JointType type) => JointOptions.First(o => o.Type == type);

    private void SetJoint(JointOption? option, JointType current, Func<JointType, JointStandards> change)
    {
        if (option is not null && option.Type != current)
            SetStandards(_document.Standards with { Joints = change(option.Type) });
    }

    private void ShowJoints()
    {
        var warnings = JointBuilder.FindWarnings(
            Parts, CabinetBuilder.LooseShelves(_document.Parameters, _document.Standards), Joints);
        JointWarnings = string.Join(Environment.NewLine, warnings.Select(w => string.Format(
            Text.Get("Warning" + w.Kind), NameOf(Part(w.Connection.Panel)), NameOf(Part(w.Connection.Board)))));
        OnPropertyChanged(nameof(TopBottomJoint));
        OnPropertyChanged(nameof(ShelfJoint));
        OnPropertyChanged(nameof(DividerJoint));

        Part Part(Part part) => Parts.First(p => p.Id == part.Id);
    }

    private void CreateStandardFields()
    {
        FittingFields = FittingStandards.Fields
            .Select(f => Create(f.Name, s => f.Read(s.Fittings), (s, v) => s with { Fittings = f.Write(s.Fittings, v) }))
            .ToList();
        DrawerFields = DrawerStandards.Fields
            .Select(f => Create(f.Name, s => f.Read(s.Drawers), (s, v) => s with { Drawers = f.Write(s.Drawers, v) }))
            .ToList();
        HingeFields = HingeStandards.Fields
            .Select(f => Create(f.Name, s => f.Read(s.Hinges), (s, v) => s with { Hinges = f.Write(s.Hinges, v) }))
            .ToList();
        JointFields = JointStandards.Fields
            .Select(f => Create(f.Name, s => f.Read(s.Joints), (s, v) => s with { Joints = f.Write(s.Joints, v) }))
            .ToList();
        StandardFields =
        [
            Create("DoorGap", s => s.DoorGap, (s, v) => s with { DoorGap = v }),
            Create("DoorMargin", s => s.DoorMargin, (s, v) => s with { DoorMargin = v }),
            Create("ShelfWidthClearance", s => s.ShelfWidthClearance, (s, v) => s with { ShelfWidthClearance = v }),
            Create("ShelfDepthReduction", s => s.ShelfDepthReduction, (s, v) => s with { ShelfDepthReduction = v }),
            Create("BackMargin", s => s.BackMargin, (s, v) => s with { BackMargin = v }),
            Create("PreMilling", s => s.PreMilling, (s, v) => s with { PreMilling = v }),
            Create("BandAllowance", s => s.BandAllowance, (s, v) => s with { BandAllowance = v }),
            Create("SheetLength", s => s.SheetLength, (s, v) => s with { SheetLength = v }),
            Create("SheetWidth", s => s.SheetWidth, (s, v) => s with { SheetWidth = v }),
            Create("Kerf", s => s.Kerf, (s, v) => s with { Kerf = v }),
            Create("SheetTrim", s => s.SheetTrim, (s, v) => s with { SheetTrim = v }),
        ];

        StandardField Create(
            string id, Func<WorkshopStandards, decimal> read, Func<WorkshopStandards, decimal, WorkshopStandards> write) =>
            new(id, Text.Get("Standard" + id), new FieldViewModel(
                () => _document,
                () => Format(read(_document.Standards)),
                text => TryParse(text, out var value)
                    ? ExecuteStandards(write(_document.Standards, value)) : Text.Get("ErrorNotANumber"),
                Refresh));
    }

    private void ShowStandards()
    {
        var s = _document.Standards;
        var materials = s.Materials.Concat(_library.Standards.Materials).Concat([s.Board, s.BackPanel, s.DrawerBoard, s.DrawerBottom]).Distinct().ToList();
        if (!materials.SequenceEqual(BoardOptions)) BoardOptions = materials;

        var bands = s.Bands.Concat(_library.Standards.Bands).Append(s.Band).Distinct().ToList();
        if (!bands.SequenceEqual(BandOptions)) BandOptions = bands;

        OnPropertyChanged(nameof(Board));
        OnPropertyChanged(nameof(BackPanel));
        OnPropertyChanged(nameof(DrawerBoard));
        OnPropertyChanged(nameof(DrawerBottom));
        OnPropertyChanged(nameof(Band));
        ShowJoints();
        ShowFittings();
    }
}
