using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Borea.App.Tests.Views;

/// <summary>
/// A question that asks to confirm in place is not red. The button that deletes, removes or ends
/// carries the danger, and red words stay for errors, so an error that shows in the same row after
/// the question does not look like the question.
/// </summary>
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

    private static string[] ClassesOf(XElement element)
        => ((string?)element.Attribute("Classes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The last name in the path of a Text binding, as RemoveConfirmText in "{Binding SelectedContent.RemoveConfirmText}".</summary>
    private static string? BoundName(XElement text)
        => (string?)text.Attribute("Text") is { } value && BindingPath().Match(value) is { Success: true } match
            ? match.Groups[1].Value.Split('.')[^1]
            : null;

    [GeneratedRegex(@"^\{Binding\s+([^,}\s]+)")]
    private static partial Regex BindingPath();

    /// <summary>The texts of the questions: a name with Confirm in it, and the questions before a replace.</summary>
    [GeneratedRegex("Confirm|^Replace(Warning)?Text$|^GameSaveProfileReplace$")]
    private static partial Regex Question();
}
