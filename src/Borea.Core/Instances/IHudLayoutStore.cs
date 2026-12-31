namespace Borea.Core.Instances;

/// <summary>
/// Copies HUD layouts between the HUDLayouts folders of the game without mods, the instances and the settings presets.
/// It never replaces a layout and never writes into the source.
/// </summary>
public interface IHudLayoutStore
{
    /// <summary>Newest first, without the folders that the game does not list.</summary>
    Task<IReadOnlyList<HudLayout>> ListAsync(string sourceFolder, string targetFolder, CancellationToken cancellationToken = default);

    /// <summary>
    /// Skips a layout that the target already has. A copy is not a default layout when the target has one, because the
    /// game starts with only one of them.
    /// </summary>
    /// <param name="keepDefault">False when no copy may be a default layout, even in a target that has none. The game then starts with its built-in one.</param>
    Task CopyAsync(IEnumerable<HudLayout> layouts, string targetFolder, bool keepDefault, CancellationToken cancellationToken = default);

    /// <summary>Copies every layout that the target does not have, as <see cref="CopyAsync"/> does. A source folder that is not there has none.</summary>
    Task CopyMissingAsync(string sourceFolder, string targetFolder, bool keepDefault, CancellationToken cancellationToken = default);
}
