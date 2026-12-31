namespace Borea.Core.Instances;

/// <summary>Replaces the settings.toml of an instance that is already there. Its HUD layouts stay as they are.</summary>
public interface IInstanceSettingsStore
{
    /// <summary>The folder where a replace keeps the old files, in a folder for each instance.</summary>
    string BackupFolder { get; }

    /// <summary>Whether <paramref name="source"/> has a settings.toml to copy.</summary>
    bool HasSettings(InstanceSettingsSource source);

    /// <summary>
    /// Copies the settings.toml of <paramref name="source"/> over the one of the instance, after it keeps the old file in
    /// <see cref="BackupFolder"/>. The caller makes sure that the game does not run, because it writes the file when it closes.
    /// </summary>
    /// <returns>The path of the backup, or null when the instance had no settings.toml.</returns>
    /// <exception cref="InvalidOperationException">The settings.toml of the source is not valid TOML.</exception>
    Task<string?> ReplaceAsync(Guid instanceId, InstanceSettingsSource source, CancellationToken cancellationToken = default);
}
