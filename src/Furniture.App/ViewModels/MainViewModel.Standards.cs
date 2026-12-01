using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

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
            Materials = new(lists.Materials.Concat([board, back]).DistinctBy(m => m.Name)),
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

    private void CreateStandardFields()
    {
        StandardFields =
        [
            Create("DoorGap", s => s.DoorGap, (s, v) => s with { DoorGap = v }),
            Create("DoorMargin", s => s.DoorMargin, (s, v) => s with { DoorMargin = v }),
            Create("ShelfWidthClearance", s => s.ShelfWidthClearance, (s, v) => s with { ShelfWidthClearance = v }),
            Create("ShelfDepthReduction", s => s.ShelfDepthReduction, (s, v) => s with { ShelfDepthReduction = v }),
            Create("BackMargin", s => s.BackMargin, (s, v) => s with { BackMargin = v }),
            Create("PreMilling", s => s.PreMilling, (s, v) => s with { PreMilling = v }),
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
        var materials = s.Materials.Concat(_library.Standards.Materials).Concat([s.Board, s.BackPanel]).Distinct().ToList();
        if (!materials.SequenceEqual(BoardOptions)) BoardOptions = materials;

        var bands = s.Bands.Concat(_library.Standards.Bands).Append(s.Band).Distinct().ToList();
        if (!bands.SequenceEqual(BandOptions)) BandOptions = bands;

        OnPropertyChanged(nameof(Board));
        OnPropertyChanged(nameof(BackPanel));
        OnPropertyChanged(nameof(Band));
    }
}
