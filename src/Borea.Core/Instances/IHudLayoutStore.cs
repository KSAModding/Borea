namespace Borea.Core.Instances;

/// <summary>
/// Copies the HUD layouts of the game into an instance. It never replaces a layout and never writes into the source.
/// </summary>
public interface IHudLayoutStore
{
    /// <summary>Newest first, without the folders that the game does not list.</summary>
    /// <param name="sourceInstanceId">Null means the game without mods.</param>
    Task<IReadOnlyList<HudLayout>> ListAsync(Guid? sourceInstanceId, Guid targetInstanceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Skips a layout that the instance already has. A copy is not a default layout when the instance has one, because the
    /// game starts with only one of them.
    /// </summary>
    Task CopyAsync(IEnumerable<HudLayout> layouts, Guid targetInstanceId, CancellationToken cancellationToken = default);
}
