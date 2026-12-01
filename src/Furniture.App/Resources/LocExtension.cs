using System.Resources;
using System.Windows.Markup;

namespace Furniture.App.Resources;

public static class Text
{
    private static readonly ResourceManager Manager =
        new("Furniture.App.Resources.Strings", typeof(Text).Assembly);

    public static string Get(string key) =>
        Manager.GetString(key) ?? throw new MissingManifestResourceException($"Missing text: {key}");
}

/// <summary>Interface text in XAML: {r:Loc Width}</summary>
public sealed class LocExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Text.Get(Key);
}
