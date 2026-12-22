using System.Runtime.Versioning;
using Borea.App.Links;
using Microsoft.Win32;

namespace Borea.App.Tests.Links;

public sealed class AhwooLinkTests
{
    /// <summary>Runs against a throwaway key under HKEY_CURRENT_USER\Software, never against the real classes.</summary>
    [SupportedOSPlatform("windows")]
    [WindowsFact("The registry exists only on Windows.")]
    public void HasWindowsHandler_NeedsAnOpenCommand()
    {
        var path = @"Software\Borea.Tests\" + Guid.NewGuid();
        try
        {
            using var classes = Registry.CurrentUser.CreateSubKey(path);
            using var protocol = classes.CreateSubKey("ahwoo");
            protocol.SetValue("URL Protocol", string.Empty);
            Assert.False(AhwooLink.HasWindowsHandler(classes));

            using var command = protocol.CreateSubKey(@"shell\open\command");
            command.SetValue(null, string.Empty);
            Assert.False(AhwooLink.HasWindowsHandler(classes));

            command.SetValue(null, "\"C:\\Games\\Ahwoo\\ahwoo.exe\" \"%1\"");
            Assert.True(AhwooLink.HasWindowsHandler(classes));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
    }

    [Theory]
    [InlineData("ahwoo.desktop\n", true)]
    [InlineData("\n", false)]
    [InlineData(null, false)]
    public void HasLinuxHandler_NeedsADefaultEntry(string? output, bool expected)
    {
        IReadOnlyList<string>? asked = null;

        Assert.Equal(expected, AhwooLink.HasLinuxHandler(arguments =>
        {
            asked = arguments;
            return output;
        }));

        Assert.Equal(["query", "default", "x-scheme-handler/ahwoo"], asked);
    }
}
