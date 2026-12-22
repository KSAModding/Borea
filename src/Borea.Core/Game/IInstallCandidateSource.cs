namespace Borea.Core.Game;

/// <summary>
/// Folders where the game or a mod loader may be installed. Nothing here is
/// checked yet.
/// </summary>
public interface IInstallCandidateSource
{
    IReadOnlyList<string> GetGameDirectories();

    IReadOnlyList<string> GetLoaderDirectories();

    /// <summary>The game folders that the Ahwoo client installed and updates. None where the source does not know that client.</summary>
    IReadOnlyList<string> GetAhwooGameDirectories() => [];
}
