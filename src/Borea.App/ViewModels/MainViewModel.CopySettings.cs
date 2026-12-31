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
/// The modal that replaces the game settings of the instance of the instance page.
/// </summary>
public partial class MainViewModel
{
    /// <summary>The instance that gets the settings. Null while the modal is closed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCopySettingsModalOpen), nameof(CopySettingsTitle), nameof(CopySettingsText))]
    private InstanceItem? _copyingSettingsTo;

    /// <summary>The game without mods, the other instances and the presets, without those that have no settings.toml.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSettingsSources))]
    private IReadOnlyList<SettingsSource> _settingsSources = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCopySettingsCommand))]
    private SettingsSource? _selectedSettingsSource;

    [ObservableProperty]
    private string? _copySettingsError;

    public bool IsCopySettingsModalOpen => CopyingSettingsTo is not null;

    public string? CopySettingsTitle => CopyingSettingsTo is { } target ? Localization.FormatCopySettingsTitle(target.Name) : null;

    public string? CopySettingsText => CopyingSettingsTo is { } target && _services is { } services
        ? Localization.FormatCopySettingsText(target.Name, WithoutUserProfile(services.InstanceSettings.BackupFolder))
        : null;

    public bool HasSettingsSources => SettingsSources.Count > 0;

    private bool CanCopySettings => SelectedSettingsSource is not null;

    internal async Task BeginCopySettingsAsync()
    {
        if (_services is not { } services || SelectedInstance is not { } target)
            return;

        var sources = new List<SettingsSource> { new(Localization.GameDataCopyFromGame, InstanceSettingsSource.FromGame.Value) };
        sources.AddRange(Instances
            .Where(instance => instance.InstanceId != target.InstanceId)
            .Select(instance => new SettingsSource(instance.Name, new InstanceSettingsSource.FromInstance(instance.InstanceId))));
        try
        {
            var presets = await services.GameSettingsPresets.ListAsync();
            sources.AddRange(presets
                .OrderBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(preset => new SettingsSource(Localization.FormatCopySettingsFromPreset(preset.Name), new InstanceSettingsSource.FromPreset(preset.Id), preset.Version.ToString())));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // presets that Borea cannot read leave the other sources alone
            services.Log.Write($"The settings presets cannot be copied to instance {target.InstanceId}: {exception.Message}");
        }

        if (SelectedInstance?.InstanceId != target.InstanceId)
            return;

        SettingsSources = sources.Where(source => services.InstanceSettings.HasSettings(source.Source)).ToList();
        SelectedSettingsSource = SettingsSources.FirstOrDefault();
        CopySettingsError = null;
        CopyingSettingsTo = target;
    }

    [RelayCommand]
    private void CancelCopySettings() => CopyingSettingsTo = null;

    [RelayCommand(CanExecute = nameof(CanCopySettings))]
    private async Task ConfirmCopySettingsAsync()
    {
        if (CopyingSettingsTo is not { } target || SelectedSettingsSource is not { } source)
            return;

        CopySettingsError = null;
        string? backup = null;
        var copied = await RunGameSaveActionAsync(
            [target.InstanceId],
            () => Localization.ToastCopySettingsFailed,
            async services =>
            {
                backup = await services.InstanceSettings.ReplaceAsync(target.InstanceId, source.Source);
                services.Log.Write($"Replaced the settings.toml of instance {target.InstanceId}. Old file: {backup ?? "none"}.");
                return () => Localization.FormatSettingsCopied(target.Name);
            },
            Report);

        if (copied && CopyingSettingsTo == target)
            CopyingSettingsTo = null;
        await LoadGameDataRowsAsync();

        bool Report(Func<string> message, string? reason)
        {
            if (reason is null)
            {
                ShowSettingsCopied(message, backup);
                return true;
            }

            if (CopyingSettingsTo != target)
                return false;

            CopySettingsError = reason;
            return true;
        }
    }
}

/// <summary>One place that the modal copies the game settings from.</summary>
/// <param name="VersionText">The game version a preset was saved from, because two presets can have the same name. Null on the other sources.</param>
public sealed record SettingsSource(string Name, InstanceSettingsSource Source, string? VersionText = null);
