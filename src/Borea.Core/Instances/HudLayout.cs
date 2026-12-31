namespace Borea.Core.Instances;

/// <param name="Name">The name in meta.toml, which the game lists the layout by.</param>
/// <param name="ExistsInTarget">The instance to copy into has a layout of this name or a folder of the same name, in any letter case.</param>
public sealed record HudLayout(string Path, string Name, DateTimeOffset UpdatedAt, bool ExistsInTarget);
