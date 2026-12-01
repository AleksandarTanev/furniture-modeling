using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Furniture.App.Views;

/// <summary>
/// A list to choose one value from. Bind Choice instead of SelectedItem.
/// A choice is applied after the list has finished changing its selection. Applying it at once changes the cabinet,
/// which updates this list again, and WPF does not allow that (it crashed the program).
/// </summary>
public sealed class ChoiceBox : ComboBox
{
    public static readonly DependencyProperty ChoiceProperty = DependencyProperty.Register(
        nameof(Choice), typeof(object), typeof(ChoiceBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((ChoiceBox)d).ShowChoice()));

    /// <summary>What the choice is for, such as the ID of the part. A choice made for something else is dropped.</summary>
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(object), typeof(ChoiceBox),
        new PropertyMetadata(null, (d, _) => ((ChoiceBox)d).ShowChoice()));

    private bool _showing;

    public ChoiceBox() => SetResourceReference(StyleProperty, typeof(ComboBox));

    public object? Choice
    {
        get => GetValue(ChoiceProperty);
        set => SetValue(ChoiceProperty, value);
    }

    public object? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (_showing || SelectedItem is not { } item || Equals(item, Choice)) return;

        var (context, target) = (DataContext, Target);
        Dispatcher.BeginInvoke(() =>
        {
            // The list may show something else by now.
            if (ReferenceEquals(context, DataContext) && Equals(target, Target)) SetCurrentValue(ChoiceProperty, item);
            ShowChoice();
        });
    }

    protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
    {
        _showing = true;
        base.OnItemsSourceChanged(oldValue, newValue);
        ShowChoice();
    }

    /// <summary>
    /// Scrolling over a closed list would change its value without being noticed. The panel scrolls instead.
    /// </summary>
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (IsDropDownOpen || e.Handled) return;

        e.Handled = true;
        (VisualTreeHelper.GetParent(this) as UIElement)?.RaiseEvent(
            new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    private void ShowChoice()
    {
        _showing = true;
        SelectedItem = Choice;
        _showing = false;
    }
}
