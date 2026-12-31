using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Borea.Core.Instances;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Borea.App.ViewModels;

/// <summary>
/// The modal that copies HUD layouts into the instance of the instance page.
/// </summary>
public partial class MainViewModel
{
    /// <summary>The instance that gets the layouts. Null while the modal is closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCopyHudLayoutsModalOpen), nameof(CopyHudLayoutsTitle))]
    private InstanceItem? _copyingHudLayoutsTo;

    /// <summary>The game without mods and the other instances, without those that have no layouts.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHudLayoutSources))]
    private IReadOnlyList<HudLayoutSource> _hudLayoutSources = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCopyHudLayoutsCommand))]
    private HudLayoutSource? _selectedHudLayoutSource;

    [ObservableProperty]
    private string? _copyHudLayoutsError;

    public bool IsCopyHudLayoutsModalOpen => CopyingHudLayoutsTo is not null;

    public string? CopyHudLayoutsTitle => CopyingHudLayoutsTo is { } target ? Localization.FormatCopyHudLayoutsTitle(target.Name) : null;

    public bool HasHudLayoutSources => HudLayoutSources.Count > 0;

    private bool CanCopyHudLayouts => SelectedHudLayoutSource?.Layouts.Any(layout => layout.IsSelected) == true;

    /// <summary>Selects the first source with a layout that the instance does not have, and every such layout.</summary>
    internal async Task BeginCopyHudLayoutsAsync()
    {
        if (_services is not { } services || SelectedInstance is not { } target)
            return;

        var sources = new List<HudLayoutSource>();
        var targetFolder = services.Paths.GetInstanceHudLayoutsFolder(target.InstanceId);
        string? error = null;
        await AddSourceAsync(Localization.CopyHudLayoutsFromGame, services.Paths.GetSharedProfileHudLayoutsFolder());
        foreach (var instance in Instances.Where(instance => instance.InstanceId != target.InstanceId).ToList())
            await AddSourceAsync(instance.Name, services.Paths.GetInstanceHudLayoutsFolder(instance.InstanceId));

        if (SelectedInstance?.InstanceId != target.InstanceId)
            return;

        // the modal would say that there is nothing to copy
        if (sources.Count == 0 && error is not null)
        {
            ShowErrorToast(() => Localization.ToastCopyHudLayoutsFailed, error);
            return;
        }

        HudLayoutSources = sources;
        SelectedHudLayoutSource = sources.FirstOrDefault(source => source.Layouts.Any(layout => layout.IsSelected)) ?? sources.FirstOrDefault();
        CopyHudLayoutsError = null;
        CopyingHudLayoutsTo = target;

        async Task AddSourceAsync(string name, string folder)
        {
            try
            {
                var layouts = await services.HudLayouts.ListAsync(folder, targetFolder);
                if (layouts.Count > 0)
                    sources.Add(new HudLayoutSource(name, layouts.Select(layout => new HudLayoutItem(this, layout)).ToList()));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // one source Borea cannot read leaves the other sources alone
                error = exception.Message;
                services.Log.Write($"The HUD layouts in '{folder}' cannot be copied to instance {target.InstanceId}: {error}");
            }
        }
    }

    [RelayCommand]
    private void CancelCopyHudLayouts() => CopyingHudLayoutsTo = null;

    [RelayCommand(CanExecute = nameof(CanCopyHudLayouts))]
    private async Task ConfirmCopyHudLayoutsAsync()
    {
        if (CopyingHudLayoutsTo is not { } target || SelectedHudLayoutSource is not { } source)
            return;

        CopyHudLayoutsError = null;
        var chosen = source.Layouts.Where(layout => layout.IsSelected).Select(layout => layout.Layout).ToList();
        var copied = await RunGameSaveActionAsync(
            [target.InstanceId],
            () => Localization.ToastCopyHudLayoutsFailed,
            async services =>
            {
                await services.HudLayouts.CopyAsync(chosen, services.Paths.GetInstanceHudLayoutsFolder(target.InstanceId), keepDefault: true);
                return () => Localization.FormatHudLayoutsCopied(target.Name);
            },
            ShowErrorInModal);

        if (copied && CopyingHudLayoutsTo == target)
            CopyingHudLayoutsTo = null;
        await LoadGameDataRowsAsync();

        bool ShowErrorInModal(Func<string> message, string? reason)
        {
            if (reason is null || CopyingHudLayoutsTo != target)
                return false;

            CopyHudLayoutsError = reason;
            return true;
        }
    }
}

/// <summary>One place that the modal copies HUD layouts from.</summary>
public sealed record HudLayoutSource(string Name, IReadOnlyList<HudLayoutItem> Layouts);

public sealed partial class HudLayoutItem : ObservableObject
{
    private readonly MainViewModel _owner;

    public HudLayoutItem(MainViewModel owner, HudLayout layout)
    {
        _owner = owner;
        Layout = layout;
        _isSelected = CanSelect;
    }

    internal HudLayout Layout { get; }

    public string Name => Layout.Name;

    public bool CanSelect => !Layout.ExistsInTarget;

    public string DetailText => CanSelect
        ? _owner.Localization.FormatGameSaveUpdated(MainViewModel.DateTimeText(Layout.UpdatedAt))
        : _owner.Localization.GameSaveExistsInInstance;

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => _owner.ConfirmCopyHudLayoutsCommand.NotifyCanExecuteChanged();
}
