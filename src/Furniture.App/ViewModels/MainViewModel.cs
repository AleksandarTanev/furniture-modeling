using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

public sealed record PartRowViewModel(
    int Number, string Name, int Quantity, string Finished, string Cut, string Thickness, string Material, string Grain, string Bands);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IDialogs _dialogs;
    private readonly RecoveryStore _recovery;
    private CabinetDocument _document;

    private readonly FieldViewModel[] _fields;

    [ObservableProperty]
    private bool _showDoors = true;

    [ObservableProperty]
    private IReadOnlyList<Part> _parts = [];

    [ObservableProperty]
    private IReadOnlyList<PartRowViewModel> _rows = [];

    [ObservableProperty]
    private string _errorMessage = "";

    /// <param name="library">The library. By default, examples that are not kept.</param>
    public MainViewModel(IDialogs dialogs, RecoveryStore recovery, ILibraryStore? library = null,
        ProjectLocks? locks = null)
    {
        _dialogs = dialogs;
        _recovery = recovery;
        _locks = locks;
        _libraryStore = library ?? new MemoryLibraryStore();
        LoadLibrary();
        _document = CreateDocument();
        _savedState = _document.CurrentState;
        _selectedSection = Interior.Id;
        Width = SizeField(p => p.Width, v => new SetWidth(v));
        Height = SizeField(p => p.Height, v => new SetHeight(v));
        Depth = SizeField(p => p.Depth, v => new SetDepth(v));
        Shelves = CountField(_ => CountOf(SplitDirection.Rows), v => new SetShelfCount(v, _selectedSection));
        Dividers = CountField(_ => CountOf(SplitDirection.Columns), v => new SetDividerCount(_selectedSection, v));
        SectionSize = CreateSectionSizeField();
        PartName = CreatePartNameField();
        Doors = CountField(p => p.DoorCount, v => new SetDoorCount(v), () => SectionDoors!.Restore());
        SectionDoors = CountField(p => SelectedDoors?.Count ?? 0, v => new SetDoorCount(v, _selectedSection), () => Doors!.Restore());
        SectionDrawers = CountField(p => SelectedDrawers?.Count ?? 0, v => new SetDrawerCount(_selectedSection, v), () =>
        {
            Doors!.Restore();
            SectionDoors.Restore();
            DrawerHeights!.Restore();
        });
        DrawerHeights = CreateDrawerHeightsField();
        CreateStandardFields();
        CreateOperationFields();
        CreatePanelFields();
        CreateRoomFields();
        CreateDesignFields();
        CreateMarks();
        _fields = [Width, Height, Depth, Doors, Shelves, Dividers, SectionSize, SectionDoors, SectionDrawers, DrawerHeights, PartName, .. StandardFields.Concat(JointFields).Concat(FittingFields).Concat(HingeFields).Concat(DrawerFields).Concat(HoleFields).Concat(GrooveFields).Select(f => f.Field), .. PanelFields, .. RoomFields, DesignName];

        _document.Changed += OnDocumentChanged;
        ShowCabinet();
        Refresh();
    }

    public FieldViewModel Width { get; }

    public FieldViewModel Height { get; }

    public FieldViewModel Depth { get; }

    public FieldViewModel Shelves { get; }

    public FieldViewModel Doors { get; }

    public FieldViewModel Dividers { get; }

    /// <summary>The number of doors of the selected section.</summary>
    public FieldViewModel SectionDoors { get; }

    public FieldViewModel SectionSize { get; }

    private bool HasInvalidText => _fields.Any(f => f.Error is not null);

    private bool CanUndo => HasInvalidText || _document.CanUndo;

    private bool CanRedo => _document.CanRedo;

    /// <summary>Invalid text, and anything typed before it in the same visit, is discarded first.</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        Notice = "";
        if (HasInvalidText) _document.RevertGroup();
        else _document.Undo();
        RestoreFields();
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        Notice = "";
        _document.Redo();
        RestoreFields();
    }

    private void RestoreFields()
    {
        foreach (var field in _fields) field.Restore();
        Refresh();
    }

    private void OnDocumentChanged(object? sender, EventArgs e) => ShowCabinet();

    private void ShowCabinet()
    {
        ShowDesigns();
        Parts = _document.Parts;
        Rows = PartList.From(Parts, _document.Standards).Select(ToRow).ToList();
        ShowSections();
        ShowViewOfCabinet();
        ShowStandards();
        ShowWarnings();
        ShowCutListTotals();
        ShowRoom();
    }

    private void Refresh()
    {
        var error = _fields.Select(f => f.Error).FirstOrDefault(e => e is not null);
        ErrorMessage = error is null ? "" : error + " " + Text.Get("ShowingLastValid");
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        UpdateTitle();
    }

    private FieldViewModel SizeField(Func<CabinetParameters, decimal> read, Func<decimal, ICabinetCommand> command) =>
        new(() => _document, () => Format(read(_document.Parameters)),
            text => TryParse(text, out var value) ? Execute(command(value)) : Text.Get("ErrorNotANumber"),
            Refresh);

    private FieldViewModel CountField(
        Func<CabinetParameters, int> read, Func<int, ICabinetCommand> command, Action? changed = null) =>
        new(() => _document, () => read(_document.Parameters).ToString(CultureInfo.CurrentCulture),
            text => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? Execute(command(value)) : Text.Get("ErrorInvalidCount"),
            () =>
            {
                // Another field can show the same number.
                changed?.Invoke();
                Refresh();
            });

    private string? Execute(ICabinetCommand command) =>
        _document.Execute(command) is { } error ? Describe(error) : null;

    private string Describe(CabinetError error)
    {
        var text = Text.Get("Error" + error);
        return error switch
        {
            CabinetError.TooLarge => string.Format(text, Format(_document.Standards.MaxDimension)),
            CabinetError.TooPrecise => string.Format(text, Format(_document.Standards.SizeStep)),
            _ => text,
        };
    }

    private static PartRowViewModel ToRow(PartListRow row) => new(
        row.Number,
        row.Name ?? Text.Get("Part" + row.Kind),
        row.Quantity,
        Format(row.Finished),
        Format(row.Cut),
        Format(row.Material.Thickness),
        row.Material.Name,
        Text.Get("Grain" + row.Grain),
        BandsOf(row.Banding));

    /// <summary>Such as "Band 1: 2 long, 2 short".</summary>
    private static string BandsOf(EdgeBanding b) => string.Join("; ",
        new[] { (b.Front, true), (b.Back, true), (b.Start, false), (b.End, false) }
            .Where(e => e.Item1 is not null).GroupBy(e => e.Item1!)
            .Select(g => string.Format(Text.Get("BandEdges"), g.Key.Name, g.Count(e => e.Item2), g.Count(e => !e.Item2))));

    private static string Format(PanelSize size) => $"{Format(size.Length)} × {Format(size.Width)}";

    internal static string Format(decimal value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>Accepts both comma and point as decimal separator, and no thousands separators.</summary>
    internal static bool TryParse(string text, out decimal value) =>
        decimal.TryParse(
            text.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign
                | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture,
            out value);
}
