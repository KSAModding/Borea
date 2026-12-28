using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Borea.App.Views.Legacy;

/// <summary>Fluent's own control themes, which the old styles were written for, in place of the ones of Borea.UI.</summary>
public sealed class LegacyControlThemes : ResourceDictionary
{
    private static readonly Lazy<FluentTheme> Fluent = new(() => new FluentTheme());

    private static readonly Type[] Controls =
    [
        typeof(Button), typeof(ComboBox), typeof(ComboBoxItem), typeof(ToggleSwitch), typeof(CheckBox), typeof(RadioButton),
        typeof(TextBox), typeof(DataValidationErrors), typeof(ProgressBar), typeof(MenuFlyoutPresenter), typeof(MenuItem), typeof(Separator), typeof(FlyoutPresenter),
    ];

    public LegacyControlThemes()
    {
        foreach (var control in Controls)
        {
            if (Fluent.Value.TryGetResource(control, ThemeVariant.Dark, out var theme) && theme is ControlTheme)
                Add(control, theme);
            else
                throw new InvalidOperationException($"Fluent has no theme for {control.Name}.");
        }
    }
}
