namespace Borea.Core.Instances;

/// <summary>
/// Where the settings.toml and the HUD layouts of a new instance come from. Borea copies them once, when it creates the
/// instance, so a later change in the instance or in the source does not reach the other.
/// <see cref="IInstanceSettingsStore"/> takes only the settings.toml of a source, for an instance that is
/// already there.
/// </summary>
public abstract record InstanceSettingsSource
{
    private InstanceSettingsSource()
    {
    }

    /// <summary>The settings.toml and the HUD layouts of the game without mods. When the game has no settings.toml, the instance starts without one and the game writes its defaults.</summary>
    public sealed record FromGame : InstanceSettingsSource
    {
        public static readonly FromGame Value = new();

        private FromGame()
        {
        }
    }

    /// <summary>No settings.toml and no HUD layouts, so the game writes its defaults on the first start.</summary>
    public sealed record GameDefaults : InstanceSettingsSource
    {
        public static readonly GameDefaults Value = new();

        private GameDefaults()
        {
        }
    }

    /// <summary>The settings.toml and the HUD layouts of a preset.</summary>
    public sealed record FromPreset(Guid PresetId) : InstanceSettingsSource;

    /// <summary>The HUD layouts and the settings.toml of another instance, or the settings.toml of the game when that instance has none.</summary>
    public sealed record FromInstance(Guid InstanceId) : InstanceSettingsSource;
}
