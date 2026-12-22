using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Borea.App.Links;

/// <summary>The ahwoo:// link to the page of KSA in the Ahwoo client, and whether a program on this system opens such links.</summary>
internal static class AhwooLink
{
    /// <summary>Names KSA by its game id at Ahwoo, which is not the package id of its install entry.</summary>
    internal const string GamePage = "ahwoo://nav/games/details/0197f25e-1171-7476-944d-fdf8091a8edc";

    private const string CommandPath = @"ahwoo\shell\open\command";

    /// <summary>False on macOS, which has no Ahwoo client, and when the system cannot say it. On Linux this runs xdg-mime.</summary>
    internal static bool HasHandler()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return HasWindowsHandler(Registry.ClassesRoot);

            return OperatingSystem.IsLinux() && HasLinuxHandler(LinkHandler.RunXdgMime);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <param name="classes">HKEY_CLASSES_ROOT outside tests, which holds the classes of the user and of the computer.</param>
    [SupportedOSPlatform("windows")]
    internal static bool HasWindowsHandler(RegistryKey classes)
    {
        using var command = classes.OpenSubKey(CommandPath);
        return !string.IsNullOrWhiteSpace(command?.GetValue(null) as string);
    }

    /// <param name="runXdgMime">Runs xdg-mime with the arguments and returns its output, or null when xdg-mime is missing.</param>
    internal static bool HasLinuxHandler(Func<IReadOnlyList<string>, string?> runXdgMime)
        => !string.IsNullOrWhiteSpace(runXdgMime(["query", "default", "x-scheme-handler/ahwoo"]));
}
