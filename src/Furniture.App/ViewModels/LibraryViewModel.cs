using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

/// <summary>A material or band that is being edited. Grain has no meaning for a band.</summary>
public sealed partial class LibraryRow : ObservableObject
{
    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private string _thickness = "";

    [ObservableProperty]
    private bool _hasGrain;

    /// <summary>What the row was before, to update the standards that use it.</summary>
    public object? Original { get; init; }
}

/// <summary>Edits a copy of the library. Nothing is changed until it is saved.</summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private WorkshopStandards _standards;

    [ObservableProperty]
    private string _errorMessage = "";

    public LibraryViewModel(WorkshopStandards library)
    {
        _standards = library;
        Show(library);
    }

    public ObservableCollection<LibraryRow> Materials { get; } = [];

    public ObservableCollection<LibraryRow> Bands { get; } = [];

    /// <summary>The edited library, or null with an error message if something is not valid.</summary>
    public WorkshopStandards? GetResult()
    {
        ErrorMessage = "";
        var materials = Read(Materials, (n, t, row) => new Material(n, t, row.HasGrain));
        var bands = Read(Bands, (n, t, _) => new EdgeBand(n, t));
        if (materials is null || bands is null) return null;

        // The standards for new projects follow a material that was renamed or changed.
        return _standards with
        {
            Materials = new(materials),
            Bands = new(bands),
            Board = Follow(Materials, materials, _standards.Board),
            BackPanel = Follow(Materials, materials, _standards.BackPanel),
            DrawerBoard = Follow(Materials, materials, _standards.DrawerBoard),
            DrawerBottom = Follow(Materials, materials, _standards.DrawerBottom),
            Band = Follow(Bands, bands, _standards.Band),
        };
    }

    /// <summary>Adds the items of an exported library. An item with the same name is replaced.</summary>
    public void Import(string path)
    {
        try
        {
            var imported = LibraryFile.Import(path);
            foreach (var m in imported.Materials) Merge(Materials, m.Name, m.Thickness, m.HasGrain);
            foreach (var b in imported.Bands) Merge(Bands, b.Name, b.Thickness, false);
            _standards = imported;
            ErrorMessage = "";
        }
        catch (ProjectFileException e)
        {
            ErrorMessage = Text.Get("Library" + e.Error);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = e.Message;
        }
    }

    public void Export(string path)
    {
        if (GetResult() is not { } library) return;

        try
        {
            LibraryFile.Export(path, library);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = e.Message;
        }
    }

    [RelayCommand]
    private void AddMaterial() => Materials.Add(new LibraryRow());

    [RelayCommand]
    private void AddBand() => Bands.Add(new LibraryRow());

    [RelayCommand]
    private void Remove(LibraryRow row)
    {
        Materials.Remove(row);
        Bands.Remove(row);
    }

    private static T Follow<T>(IEnumerable<LibraryRow> rows, IEnumerable<T> items, T current) where T : class =>
        rows.Zip(items).Where(x => current.Equals(x.First.Original)).Select(x => x.Second).FirstOrDefault() ?? current;

    private static void Merge(ObservableCollection<LibraryRow> rows, string name, decimal thickness, bool hasGrain)
    {
        var row = rows.FirstOrDefault(r => string.Equals(r.Name.Trim(), name, StringComparison.CurrentCultureIgnoreCase));
        if (row is null) rows.Add(row = new LibraryRow());
        (row.Name, row.Thickness, row.HasGrain) = (name, MainViewModel.Format(thickness), hasGrain);
    }

    private void Show(WorkshopStandards library)
    {
        foreach (var m in library.Materials)
            Materials.Add(new LibraryRow
            {
                Name = m.Name, Thickness = MainViewModel.Format(m.Thickness), HasGrain = m.HasGrain, Original = m,
            });
        foreach (var b in library.Bands)
            Bands.Add(new LibraryRow { Name = b.Name, Thickness = MainViewModel.Format(b.Thickness), Original = b });
    }

    private List<T>? Read<T>(IEnumerable<LibraryRow> rows, Func<string, decimal, LibraryRow, T> create)
    {
        var result = new List<T>();
        var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var row in rows)
        {
            var name = row.Name.Trim();
            var error = !StandardsValidator.IsName(name) ? "LibraryName"
                : !names.Add(name) ? "LibraryDuplicate"
                : !MainViewModel.TryParse(row.Thickness, out var t) || !StandardsValidator.IsThickness(t)
                    ? "LibraryThickness" : null;
            if (error is not null)
            {
                ErrorMessage = string.Format(Text.Get(error), name);
                return null;
            }

            MainViewModel.TryParse(row.Thickness, out var thickness);
            result.Add(create(name, thickness, row));
        }

        return result;
    }
}
