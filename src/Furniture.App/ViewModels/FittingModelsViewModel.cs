using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Rendering;

namespace Furniture.App.ViewModels;

public sealed record UnitOption(string Name, ModelUnit Unit);

public sealed record TurnOption(string Name, int Turns);

/// <summary>One kind of fitting: its model, if it has one, and how the model lies.</summary>
public sealed partial class FittingModelRow : ObservableObject
{
    public FittingModelRow(HardwareKind kind, FittingModel? model)
    {
        Kind = kind;
        var name = Text.Get("Hardware" + kind);
        KindName = name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.CurrentCulture) + name[1..];
        _unit = Units[0];
        (_turnX, _turnY, _turnZ) = (Turns[0], Turns[0], Turns[0]);
        if (model is not null) Show(model);
    }

    public static IReadOnlyList<UnitOption> Units { get; } =
        Enum.GetValues<ModelUnit>().Select(u => new UnitOption(Text.Get("Unit" + u), u)).ToList();

    public static IReadOnlyList<TurnOption> Turns { get; } =
        Enumerable.Range(0, 4).Select(t => new TurnOption((t * 90).ToString(CultureInfo.CurrentCulture) + "°", t)).ToList();

    public HardwareKind Kind { get; }

    public string KindName { get; }

    /// <summary>The file and its data, without the settings of this row.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModelName), nameof(HasModel))]
    private FittingModel? _file;

    public string ModelName => File?.Name ?? Text.Get("ModelsNone");

    public bool HasModel => File is not null;

    [ObservableProperty]
    private UnitOption _unit;

    [ObservableProperty]
    private TurnOption _turnX;

    [ObservableProperty]
    private TurnOption _turnY;

    [ObservableProperty]
    private TurnOption _turnZ;

    [ObservableProperty]
    private string _offsetX = "0";

    [ObservableProperty]
    private string _offsetY = "0";

    [ObservableProperty]
    private string _offsetZ = "0";

    private void Show(FittingModel model)
    {
        File = model;
        Unit = Units.First(u => u.Unit == model.Unit);
        (TurnX, TurnY, TurnZ) = (Turns[model.TurnX], Turns[model.TurnY], Turns[model.TurnZ]);
        (OffsetX, OffsetY, OffsetZ) = (Format(model.Offset.X), Format(model.Offset.Y), Format(model.Offset.Z));
    }

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>The model with the settings of the row, or null if there is none. False if a setting is not valid.</summary>
    public bool TryGetModel(out FittingModel? model)
    {
        model = null;
        if (File is null) return true;
        if (!TryParse(OffsetX, out var x) || !TryParse(OffsetY, out var y) || !TryParse(OffsetZ, out var z)) return false;
        model = File with
        {
            Unit = Unit.Unit, TurnX = TurnX.Turns, TurnY = TurnY.Turns, TurnZ = TurnZ.Turns, Offset = new Point3(x, y, z),
        };
        return model.IsValid;
    }

    private static bool TryParse(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
}

/// <summary>
/// The models of manufacturers for the fittings, in the library. Apply saves them and shows them in the cabinet at once,
/// so that a model can be turned until it lies right. Projects do not change.
/// </summary>
public sealed partial class FittingModelsViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<FittingModel>, string?> _apply;

    [ObservableProperty]
    private string _errorMessage = "";

    [ObservableProperty]
    private string _notice = "";

    /// <param name="apply">Saves the models; returns an error message, or null when they were saved.</param>
    public FittingModelsViewModel(IReadOnlyList<FittingModel> models, Func<IReadOnlyList<FittingModel>, string?> apply)
    {
        _apply = apply;
        foreach (var kind in Enum.GetValues<HardwareKind>())
            Rows.Add(new FittingModelRow(kind, models.FirstOrDefault(m => m.Kind == kind)));
    }

    public ObservableCollection<FittingModelRow> Rows { get; } = [];

    /// <summary>Reads a model file for a row. A file that cannot be shown is refused with a message.</summary>
    public void Load(FittingModelRow row, string path)
    {
        Notice = "";
        try
        {
            var format = ModelMeshes.FormatOf(path) ?? throw new InvalidDataException(Text.Get("ModelsWrongType"));
            if (new FileInfo(path).Length > FittingModel.MaxBytes)
                throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, Text.Get("ModelsTooLarge"), FittingModel.MaxBytes / 1024 / 1024));
            var data = new ModelData(File.ReadAllBytes(path));
            var mesh = ModelMeshes.Read(data, format);
            row.File = new FittingModel(row.Kind, Path.GetFileName(path), format, data);
            ErrorMessage = "";
            Notice = string.Format(CultureInfo.CurrentCulture, Text.Get("ModelsLoaded"), Path.GetFileName(path), mesh.Triangles);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = string.Format(CultureInfo.CurrentCulture, Text.Get("ModelsNotRead"), Path.GetFileName(path), e.Message);
        }
    }

    [RelayCommand]
    private void Remove(FittingModelRow? row)
    {
        if (row is null) return;
        row.File = null;
    }

    /// <summary>The models of all rows, or null with an error message if a setting is not valid.</summary>
    public IReadOnlyList<FittingModel>? GetResult()
    {
        var models = new List<FittingModel>();
        foreach (var row in Rows)
        {
            if (!row.TryGetModel(out var model))
            {
                ErrorMessage = string.Format(CultureInfo.CurrentCulture, Text.Get("ModelsOffsetInvalid"), row.KindName);
                return null;
            }

            if (model is not null) models.Add(model);
        }

        ErrorMessage = "";
        return models;
    }

    [RelayCommand]
    private void Apply()
    {
        Notice = "";
        if (GetResult() is not { } models) return;
        if (_apply(models) is { } error) ErrorMessage = error;
        else Notice = Text.Get("ModelsApplied");
    }
}
