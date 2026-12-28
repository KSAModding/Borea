using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Metadata;

namespace Borea.UI;

/// <summary>
/// A control with a row of buttons that the screen writes inside it, a banner or a toast. Its look places
/// the row in <c>PART_Actions</c>, and the pseudo-class <c>:actions</c> says that a button shows.
/// </summary>
[PseudoClasses(":actions")]
public abstract class ActionsControl : TemplatedControl
{
    private readonly WrapPanel _actions = new() { ItemSpacing = 8 };
    private ContentPresenter? _actionsPlace;

    private protected ActionsControl()
    {
        // the buttons belong to the control whether their row shows or not, so they find the screen's data, names
        // and styles
        LogicalChildren.Add(_actions);
        Actions.CollectionChanged += OnActionsChanged;
    }

    /// <summary>The buttons, in reading order and 8 apart. They go on to a next line when they do not fit.</summary>
    [Content]
    public Controls Actions => _actions.Children;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_actionsPlace is { } old)
            old.Content = null;
        _actionsPlace = e.NameScope.Find<ContentPresenter>("PART_Actions");
        if (_actionsPlace is { } place)
            place.Content = _actions;
    }

    private void OnActionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var action in e.OldItems?.OfType<Control>() ?? [])
            action.PropertyChanged -= OnActionChanged;
        foreach (var action in e.NewItems?.OfType<Control>() ?? [])
            action.PropertyChanged += OnActionChanged;
        ShowTheRowWithAnAction();
    }

    private void OnActionChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty)
            ShowTheRowWithAnAction();
    }

    private void ShowTheRowWithAnAction() => PseudoClasses.Set(":actions", Actions.Any(action => action.IsVisible));
}
