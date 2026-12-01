using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;

namespace Furniture.App.ViewModels;

public sealed record PartRowViewModel(
    int Number, string Name, int Quantity, string Finished, string Cut, string Thickness, string Material);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly WorkshopStandards _standards = WorkshopStandards.Default;

    [ObservableProperty]
    private string _width = "800";

    [ObservableProperty]
    private string _height = "720";

    [ObservableProperty]
    private string _depth = "560";

    [ObservableProperty]
    private bool _showDoors = true;

    [ObservableProperty]
    private IReadOnlyList<Part> _parts = [];

    [ObservableProperty]
    private IReadOnlyList<PartRowViewModel> _rows = [];

    [ObservableProperty]
    private string _errorMessage = "";

    public MainViewModel() => Update();

    partial void OnWidthChanged(string value) => Update();

    partial void OnHeightChanged(string value) => Update();

    partial void OnDepthChanged(string value) => Update();

    private void Update()
    {
        if (!TryParse(Width, out var w) || !TryParse(Height, out var h) || !TryParse(Depth, out var d))
        {
            ShowError(Text.Get("ErrorNotANumber"));
            return;
        }

        var parameters = new CabinetParameters(w, h, d);
        if (CabinetValidator.Validate(parameters, _standards) is { } error)
        {
            ShowError(Describe(error));
            return;
        }

        ErrorMessage = "";
        Parts = CabinetBuilder.Build(parameters, _standards);
        Rows = PartList.From(Parts, _standards).Select(ToRow).ToList();
    }

    private void ShowError(string message) =>
        ErrorMessage = message + " " + Text.Get("ShowingLastValid");

    private string Describe(CabinetError error)
    {
        var text = Text.Get("Error" + error);
        return error switch
        {
            CabinetError.TooLarge => string.Format(text, Format(_standards.MaxDimension)),
            CabinetError.TooPrecise => string.Format(text, Format(_standards.SizeStep)),
            _ => text,
        };
    }

    private static PartRowViewModel ToRow(PartListRow row) => new(
        row.Number,
        Text.Get("Part" + row.Kind),
        row.Quantity,
        Format(row.Finished),
        Format(row.Cut),
        Format(row.Material.Thickness),
        row.Material.Name);

    private static string Format(PanelSize size) => $"{Format(size.Length)} × {Format(size.Width)}";

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    /// <summary>Accepts both comma and point as decimal separator, and no thousands separators.</summary>
    private static bool TryParse(string text, out decimal value) =>
        decimal.TryParse(
            text.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign
                | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture,
            out value);
}
