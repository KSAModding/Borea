using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Borea.UI;

/// <summary>
/// A button with a main action and, behind a caret, a menu of other ways to do it. It is Avalonia's own split button,
/// so its words are Content, its action Command and its menu Flyout, with one difference: the main half can be off
/// while the menu half stays on, for a main action that cannot run now beside others that can. The main half is off
/// when <see cref="IsPrimaryEnabled"/> is false and while its command cannot run.
/// </summary>
public sealed partial class SplitButton : Avalonia.Controls.SplitButton
{
    /// <summary>False turns the main half off and leaves the menu half on.</summary>
    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsPrimaryEnabled { get; set; }

    // Avalonia's split button turns off as a whole while its command cannot run; here only the main half does,
    // which takes the command in the template
    protected override bool IsEnabledCore => IsEnabled;

    // a screen reader runs the main action without passing through the main half
    protected override void OnClickPrimary(RoutedEventArgs? e)
    {
        if (IsPrimaryEnabled)
            base.OnClickPrimary(e);
    }

    // each half takes the keyboard focus and answers Enter itself; when the key comes up, Avalonia's split button
    // would answer it again, with the main action
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space))
            base.OnKeyUp(e);
    }
}
