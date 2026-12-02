using Furniture.Core.Cabinets;

namespace Furniture.App.ViewModels;

public enum SaveChoice
{
    Save,
    Discard,
    Cancel,
}

public enum RecoverChoice
{
    Restore,
    Delete,
    Later,
}

/// <summary>Questions to the user. Separate from the view model so that it can be tested.</summary>
public interface IDialogs
{
    SaveChoice AskSave(string projectName);

    RecoverChoice AskRecover(string projectName, DateTimeOffset savedAt);

    string? PickOpen();

    /// <summary>Project files to add, or none.</summary>
    IReadOnlyList<string> PickOpenMany();

    string? PickSave(string suggestedName);

    /// <summary>A file to export to, or null. The extension is that of the format, such as csv or xlsx.</summary>
    string? PickExport(string suggestedName, string extension);

    /// <summary>Lets the user edit the library. Returns null if it was cancelled.</summary>
    WorkshopStandards? EditLibrary(WorkshopStandards library);

    /// <summary>The file was changed by another program. Whether to replace it with the open project.</summary>
    bool AskOverwrite(string projectName);

    void ShowError(string message);

    /// <summary>Shows the part drawings in a window of their own.</summary>
    void ShowDrawings(DrawingsViewModel drawings);

    /// <summary>Shows the labels in a window of their own.</summary>
    void ShowLabels(LabelsViewModel labels);

    /// <summary>Shows the cutting plan in a window of its own.</summary>
    void ShowCutting(CuttingViewModel cutting);

    /// <summary>Shows the models of fittings in a window beside the cabinet.</summary>
    void ShowModels(FittingModelsViewModel models);

    /// <summary>Shows the room of the project in a window beside the cabinet. One window at a time.</summary>
    void ShowRoom(MainViewModel viewModel);
}
