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

    string? PickSave(string suggestedName);

    void ShowError(string message);
}
