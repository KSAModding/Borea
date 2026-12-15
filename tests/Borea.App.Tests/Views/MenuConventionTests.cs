using System.Xml;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Borea.App.Tests.ViewModels;

namespace Borea.App.Tests.Views;

/// <summary>
/// The destructive items of a menu come last behind their own separator and wear the danger class, and
/// a disabled one does not look clickable.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class MenuConventionTests
{
    /// <summary>
    /// Read from the views, so a menu that a page builds only in one state is checked too. A menu
    /// with red items ends with them, after a line; a menu without them has no rule here. A menu
    /// built in code, such as the one of a screenshot, is not seen.
    /// </summary>
    [Fact]
    public void EveryMenu_EndsWithItsDangerItems_AfterASeparator()
    {
        var app = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Borea.App"));
        var menus = Directory.EnumerateFiles(app, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(app, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(element => element.Name.LocalName is "MenuFlyout" or "ContextMenu" or "Menu" or "MenuItem")
                .Select(menu => (Where: $"{Path.GetFileName(path)} line {((IXmlLineInfo)menu).LineNumber}", Entries: menu.Elements().Where(entry => entry.Name.LocalName is "MenuItem" or "Separator").ToList()))
                .Where(menu => menu.Entries.Count > 0))
            .ToList();

        Assert.NotEmpty(menus);
        Assert.Contains(menus, menu => menu.Where.StartsWith("InstanceMenu.axaml ") && menu.Entries.Any(IsDanger));
        Assert.All(menus, menu =>
        {
            var first = menu.Entries.FindIndex(IsDanger);
            if (first < 0)
                return;

            Assert.True(menu.Entries.Skip(first).All(IsDanger), $"{menu.Where}: an item follows a red one");
            Assert.True(first > 0 && menu.Entries[first - 1].Name.LocalName == "Separator", $"{menu.Where}: no line before the red items");
        });
    }

    /// <summary>A red item, also one that a binding turns red.</summary>
    private static bool IsDanger(XElement entry) =>
        entry.Name.LocalName == "MenuItem" && (ClassesOf(entry).Contains("danger") || entry.Attribute("Classes.danger") is not null);

    private static string[] ClassesOf(XElement element) =>
        ((string?)element.Attribute("Classes") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public async Task DisabledDangerItem_IsDimmed()
    {
        using var harness = await ViewModelHarness.CreateAsync();

        var opacity = await HeadlessApp.RunAsync(harness, () =>
        {
            var item = new MenuItem { Header = "Remove", IsEnabled = false };
            item.Classes.Add("danger");
            var window = new Window { Width = 300, Height = 200, Content = new Menu { Items = { item } } };
            window.Show();
            window.UpdateLayout();
            var header = item.GetVisualDescendants().OfType<ContentPresenter>().Single(presenter => presenter.Name == "PART_HeaderPresenter");
            var value = header.Opacity;
            window.Close();
            return Task.FromResult(value);
        });

        Assert.True(opacity < 1);
    }
}
