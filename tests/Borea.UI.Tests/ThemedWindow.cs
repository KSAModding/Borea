using Avalonia.Controls;

namespace Borea.UI.Tests;

/// <summary>A window that holds the library's theme, as the app does.</summary>
internal static class ThemedWindow
{
    /// <summary>Shows <paramref name="content"/> in the window and reads it once it is laid out.</summary>
    public static T Read<TControl, T>(TControl content, Func<TControl, T> read)
        where TControl : Control
    {
        var window = new Window { Styles = { new BoreaTheme() }, Content = content, Width = 400, Height = 200 };
        window.Show();
        try
        {
            window.UpdateLayout();
            return read(content);
        }
        finally
        {
            window.Close();
        }
    }
}
