using Avalonia.Data.Converters;
using Borea.UI;

namespace Borea.App.Views;

/// <summary>
/// The icon of a link in the detail panel, by the key the listing gives the
/// link. A key the design in #8 does not draw shows the plain link icon.
/// </summary>
public static class LinkIcon
{
    public static FuncValueConverter<string?, IconKind?> FromKey { get; } = new(key =>
        key?.ToLowerInvariant() switch
        {
            "forums" => IconKind.Chats,
            "repository" => IconKind.GithubLogo,
            "spacedock" => IconKind.Lightning,
            "bugtracker" => IconKind.Bug,
            "homepage" => IconKind.House,
            "discussions" => IconKind.ChatCircle,
            _ => IconKind.LinkSimple,
        });
}
