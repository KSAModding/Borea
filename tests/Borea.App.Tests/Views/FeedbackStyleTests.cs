using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;
using Borea.App.Views;

namespace Borea.App.Tests.Views;

/// <summary>
/// A question that asks to confirm in place is not red. The button that deletes, removes or ends
/// carries the danger, and red words stay for errors, so an error that shows in the same row after
/// the question does not look like the question. A toast is a card, so its grey buttons show on it.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed partial class FeedbackStyleTests
{
    [Fact]
    public void NoQuestionThatAsksToConfirm_IsRed()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var questions = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName is "TextBlock" or "SelectableTextBlock")
                // the words of a button carry an action-* class; a question can sit inside a row that is a button
                .Where(text => !ClassesOf(text).Any(name => name.StartsWith("action-", StringComparison.Ordinal)))
                .Where(text => BoundName(text) is { } name && Question().IsMatch(name))
                .Select(text => (Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)text).LineNumber}", Text: text)))
            .ToList();

        Assert.NotEmpty(questions);
        Assert.All(questions, question => Assert.False(ClassesOf(question.Text).Contains("danger"), question.Where));
    }

    /// <summary>
    /// A toast is drawn in the card color, so its grey button shows at rest and its close button shows
    /// its grey under the pointer: both take the raised color, which a toast in that color hid.
    /// </summary>
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task AToast_ShowsItsGreyButtonAndTheGreyOfItsCloseButton(string theme)
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var seen = await HeadlessApp.RunAsync(harness, async () =>
        {
            var original = Application.Current!.RequestedThemeVariant;
            Application.Current.RequestedThemeVariant = theme == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var viewModel = harness.ViewModel;
            viewModel.ShowErrorToast(() => "Could not install", "The folder is in use.");
            var toast = new ToastView { DataContext = viewModel.Toasts.Items.Single() };
            var window = new Window { Width = 400, Height = 300, Content = toast, DataContext = viewModel };
            window.Show();
            try
            {
                await HeadlessApp.FramesAsync(2);
                var card = toast.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("card"));
                var buttons = toast.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible).ToList();
                var grey = buttons.Single(button => button.Classes.Contains("secondary"));
                var close = buttons.Single(button => button.Classes.Contains("icon"));
                var greyAtRest = Colour(Presenter(grey).Background);
                window.MouseMove(close.TranslatePoint(new Point(close.Bounds.Width / 2, close.Bounds.Height / 2), window)!.Value);
                await HeadlessApp.FramesAsync(20);
                return (Toast: Colour(card.Background), GreyAtRest: greyAtRest, CloseOver: Colour(Presenter(close).Background),
                    Raised: Colour(window.FindResource("Brush.SurfaceRaised")));
            }
            finally
            {
                window.Close();
                Application.Current.RequestedThemeVariant = original;
            }
        });

        Assert.Equal(seen.Raised, seen.GreyAtRest);
        Assert.Equal(seen.Raised, seen.CloseOver);
        Assert.NotEqual(seen.Raised, seen.Toast);
    }

    private static string[] ClassesOf(XElement element)
        => ((string?)element.Attribute("Classes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The last name in the path of a Text binding, as RemoveConfirmText in "{Binding SelectedContent.RemoveConfirmText}".</summary>
    private static string? BoundName(XElement text)
        => (string?)text.Attribute("Text") is { } value && BindingPath().Match(value) is { Success: true } match
            ? match.Groups[1].Value.Split('.')[^1]
            : null;

    private static ContentPresenter Presenter(Button button) => button.GetVisualDescendants().OfType<ContentPresenter>().First();

    private static Color Colour(object? brush) => brush is ISolidColorBrush solid ? solid.Color : default;

    [GeneratedRegex(@"^\{Binding\s+([^,}\s]+)")]
    private static partial Regex BindingPath();

    /// <summary>The texts of the questions: a name with Confirm in it, and the questions before a replace.</summary>
    [GeneratedRegex("Confirm|^Replace(Warning)?Text$|^GameSaveProfileReplace$")]
    private static partial Regex Question();
}
