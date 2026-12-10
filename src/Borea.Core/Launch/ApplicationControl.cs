using System.Text.RegularExpressions;

namespace Borea.Core.Launch;

/// <summary>
/// Windows Application Control, through which Smart App Control and company
/// policies stop a program or a DLL before it runs. StarMap, KSA and Borea
/// have no signature, so Smart App Control can block each of them.
/// </summary>
public static partial class ApplicationControl
{
    /// <summary>
    /// The Win32 error ERROR_SYSTEM_INTEGRITY_POLICY_VIOLATION, "An Application
    /// Control policy has blocked this file", as HRESULT 0x800711C7.
    /// </summary>
    public const int BlockedError = 4551;

    // Windows translates its own text, and the HRESULT that .NET adds stays the same in every language
    private const string BlockedText = "An Application Control policy has blocked this file";
    private const string BlockedHResult = "0x800711C7";

    /// <summary>
    /// Why Windows blocked the file and where to look, for the user. A null
    /// file is a block that the output did not name a file for.
    /// </summary>
    public static string Explanation(string? file)
    {
        var blocked = file is null ? "Windows blocked a file that the game loads." : $"Windows blocked '{file}'.";
        return blocked + " The likely cause is Smart App Control, which blocks programs without a signature. StarMap, KSA and Borea have no signature, so the file is not broken, and validating the game files does not help. Look in Windows Security, App & browser control, Smart App Control settings. If it is on, you can turn it off there, but read the text in that dialog first, because some Windows builds cannot turn it on again without a reset of Windows. If it is off, a company policy can be the cause, and event 3077 or 3033 in the CodeIntegrity Operational log names the file and the policy.";
    }

    /// <summary>
    /// Whether the output says that an Application Control policy blocked a
    /// file, with the file that the same line names. The file is null when that
    /// line names none.
    /// </summary>
    public static bool Blocked(IEnumerable<string> output, out string? file)
    {
        ArgumentNullException.ThrowIfNull(output);

        foreach (var line in output)
        {
            if (line is null
                || (!line.Contains(BlockedText, StringComparison.OrdinalIgnoreCase) && !line.Contains(BlockedHResult, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            file = FileName(BlockedFilePattern().Match(line).Groups["name"].Value);
            return true;
        }

        file = null;
        return false;
    }

    // .NET names a native library without its extension and an assembly by its
    // assembly name, and Windows loads both from a file that ends in .dll
    private static string? FileName(string name)
    {
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..].Trim();
        if (name.Length == 0)
            return null;

        return name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".dll";
    }

    [GeneratedRegex(@"(Unable to load DLL|Could not load file or assembly) '(?<name>[^',]+)", RegexOptions.IgnoreCase)]
    private static partial Regex BlockedFilePattern();
}
