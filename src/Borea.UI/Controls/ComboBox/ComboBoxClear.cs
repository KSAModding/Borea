using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Borea.UI;

/// <summary>
/// The x of a <see cref="ComboBox"/> with a <see cref="ClearButton.TextProperty"/>. Fluent draws the box of a select and
/// has no place for a button, so the x joins the parts of the box, before the caret.
/// </summary>
internal static class ComboBoxClear
{
    private const string Caret = "DropDownGlyph";

    /// <summary>Whether the select shows its x, so its theme can keep the words clear of it.</summary>
    public static readonly AttachedProperty<bool> IsShownProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("IsShown", typeof(ComboBoxClear));

    internal static void Register()
    {
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<ComboBox>((box, args) =>
        {
            AddTo(box, args.NameScope.Find<Control>(Caret));
            ShowWhileChosen(box);
        });
        ClearButton.TextProperty.Changed.AddClassHandler<ComboBox>((box, _) =>
        {
            AddTo(box, box.GetVisualDescendants().OfType<Control>().FirstOrDefault(part => part.Name == Caret));
            ShowWhileChosen(box);
        });
        SelectingItemsControl.SelectedItemProperty.Changed.AddClassHandler<ComboBox>((box, _) => ShowWhileChosen(box));
    }

    public static bool GetIsShown(ComboBox box) => box.GetValue(IsShownProperty);

    public static void SetIsShown(ComboBox box, bool value) => box.SetValue(IsShownProperty, value);

    private static void AddTo(ComboBox box, Control? caret)
    {
        if (ClearButton.GetText(box) is null || caret?.Parent is not Grid parts || parts.Children.OfType<ClearButton>().Any())
            return;

        var clear = new ClearButton { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        clear.Bind(ClearButton.TextProperty, box.GetObservable(ClearButton.TextProperty));
        clear.Bind(Visual.IsVisibleProperty, box.GetObservable(IsShownProperty));
        clear.Click += (_, _) => box.Clear();
        parts.Children.Add(clear);
    }

    private static void ShowWhileChosen(ComboBox box) =>
        SetIsShown(box, ClearButton.GetText(box) is not null && box.SelectedItem is not null);
}
