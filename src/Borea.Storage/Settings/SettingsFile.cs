using System.Globalization;
using Borea.Core.Paths;
using Borea.Storage.Files;
using Tomlyn;
using Tomlyn.Parsing;

namespace Borea.Storage.Settings;

/// <summary>Replaces a settings.toml of the game and keeps the old file as a backup.</summary>
internal static class SettingsFile
{
    /// <summary>
    /// A folder of its own under the Backups folder of the library, so the backups do not pile up in the game's profile.
    /// Its name is not an instance id, so the age cleanup of the save backups skips it.
    /// </summary>
    public static string BackupFolder(IGamePathProvider paths) => Path.Combine(paths.GetBackupsRoot(), "GameSettings");

    /// <exception cref="InvalidOperationException">The file is not valid TOML.</exception>
    public static async Task<byte[]> ReadValidAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        try
        {
            // the reader drops a byte order mark, as File.ReadAllText does, and the game gets the bytes as they are
            using var reader = new StreamReader(new MemoryStream(bytes));
            SyntaxParser.ParseStrict(await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (TomlException exception)
        {
            throw new InvalidOperationException($"'{path}' is not valid TOML. {exception.Message}", exception);
        }

        return bytes;
    }

    /// <returns>The path of the backup, or null when there was no file to replace.</returns>
    public static async Task<string?> ReplaceAsync(string path, byte[] bytes, string backupFolder, CancellationToken cancellationToken)
    {
        var backupPath = File.Exists(path) ? Backup(path, backupFolder) : null;
        await AtomicFile.WriteAllBytesAsync(path, bytes, cancellationToken).ConfigureAwait(false);
        return backupPath;
    }

    /// <summary>Copies the file to a new one in the backup folder, named by the UTC time of the copy.</summary>
    private static string Backup(string path, string folder)
    {
        Directory.CreateDirectory(folder);
        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        for (var attempt = 1; ; attempt++)
        {
            var name = attempt == 1 ? $"settings-{stamp}.toml" : $"settings-{stamp}-{attempt}.toml";
            var backupPath = Path.Combine(folder, name);
            if (File.Exists(backupPath))
                continue;

            try
            {
                File.Copy(path, backupPath, overwrite: false);
                return backupPath;
            }
            catch (IOException) when (File.Exists(backupPath))
            {
                // another copy took this name between the check and the copy, so the next attempt takes the next name
            }
        }
    }
}
