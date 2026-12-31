using Borea.Core.Instances;

namespace Borea.App.Tests.ViewModels;

public sealed class HudLayoutsViewModelTests
{
    [Fact]
    public async Task Copy_OffersTheSourcesWithLayouts_AndCopiesTheChosenOnesOnceTheGameIsClosed()
    {
        using var harness = await ViewModelHarness.CreateAsync();
        var viewModel = harness.ViewModel;
        var paths = harness.Services.Paths;
        var main = await CreateAsync(harness, "Main");
        var other = await CreateAsync(harness, "Other");
        var locked = await CreateAsync(harness, "Locked");
        await CreateAsync(harness, "Empty");
        WriteLayout(paths.GetInstanceHudLayoutsFolder(locked), "Flight");
        WriteLayout(paths.GetInstanceHudLayoutsFolder(main), "Flight");
        WriteLayout(paths.GetSharedProfileHudLayoutsFolder(), "Flight");
        foreach (var name in new[] { "Flight", "Docking", "Landing" })
            WriteLayout(paths.GetInstanceHudLayoutsFolder(other), name);
        await viewModel.LoadAsync();
        await viewModel.Instances.Single(instance => instance.Name == "Main").OpenCommand.ExecuteAsync(null);
        await viewModel.ShowInstanceGameDataCommand.ExecuteAsync(null);

        using (new FileStream(Path.Combine(paths.GetInstanceHudLayoutsFolder(locked), "Flight", "meta.toml"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            await viewModel.GameDataItems.Single(item => item.Kind == GameDataKind.HudLayouts).CopyCommand.ExecuteAsync(null);

        Assert.Equal([harness.Localization.GameDataCopyFromGame, "Other"], viewModel.HudLayoutSources.Select(source => source.Name));
        Assert.Equal("Other", viewModel.SelectedHudLayoutSource!.Name);
        var layouts = viewModel.SelectedHudLayoutSource.Layouts;
        Assert.Equal(["Docking", "Landing"], layouts.Where(layout => layout.IsSelected).Select(layout => layout.Name).Order());
        Assert.False(layouts.Single(layout => layout.Name == "Flight").CanSelect);

        layouts.Single(layout => layout.Name == "Landing").IsSelected = false;
        harness.IsGameProcessRunning = () => true;
        await viewModel.ConfirmCopyHudLayoutsCommand.ExecuteAsync(null);

        Assert.Equal(harness.Localization.GameSaveCloseGame, viewModel.CopyHudLayoutsError);
        Assert.Equal(["Flight"], LayoutsOf(main));

        harness.IsGameProcessRunning = () => false;
        await viewModel.ConfirmCopyHudLayoutsCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsCopyHudLayoutsModalOpen);
        Assert.Equal(["Docking", "Flight"], LayoutsOf(main));

        IEnumerable<string?> LayoutsOf(Guid instanceId) => Directory.GetDirectories(paths.GetInstanceHudLayoutsFolder(instanceId)).Select(Path.GetFileName).Order();
    }

    private static async Task<Guid> CreateAsync(ViewModelHarness harness, string name) =>
        (await harness.Services.Instances.CreateAsync(name, InstanceSource.Custom.Value)).Instance.InstanceId;

    private static void WriteLayout(string folder, string name)
    {
        var path = Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        File.WriteAllText(Path.Combine(path, "meta.toml"), $"name = \"{name}\"\nupdated = 2026-12-02T14:34:32.4054896\n");
        File.WriteAllText(Path.Combine(path, "layout.xml"), "<Layout />");
    }
}
