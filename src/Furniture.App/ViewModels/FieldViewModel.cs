using CommunityToolkit.Mvvm.ComponentModel;
using Furniture.Core.Editing;

namespace Furniture.App.ViewModels;

/// <summary>A text field for one value. A visit to the field is one undo step.</summary>
public sealed class FieldViewModel(
    Func<CabinetDocument> document, Func<string> read, Func<string, string?> apply, Action refresh) : ObservableObject
{
    private string _text = read();

    /// <summary>Each change is applied at once. Text that cannot be applied is kept, with an error.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (!SetProperty(ref _text, value)) return;
            Error = apply(value);
            refresh();
        }
    }

    /// <summary>Why the text is not valid, or null.</summary>
    public string? Error { get; private set; }

    public void BeginEdit() => document().BeginGroup();

    /// <summary>With invalid text, the value from before the visit returns, not a half-typed one.</summary>
    public void EndEdit()
    {
        if (Error is not null) document().RevertGroup();
        document().EndGroup();
        Restore();
        refresh();
    }

    /// <summary>Replaces the text with the value of the cabinet.</summary>
    public void Restore()
    {
        Error = null;
        SetProperty(ref _text, read(), nameof(Text));
    }
}
