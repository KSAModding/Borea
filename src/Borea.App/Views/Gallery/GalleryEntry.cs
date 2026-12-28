using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Borea.App.SingleInstance;
using Borea.App.ViewModels;
using Borea.App.Views.Settings;

namespace Borea.App.Views.Gallery;

/// <summary>
/// The button that opens the gallery of Borea.UI, in Debug builds only: the project file leaves this folder out of every
/// other build. It sits on the About tab of Settings, after the tab's own buttons, and opens a window of its own.
/// </summary>
internal sealed class GalleryEntry
{
    private readonly MainWindow _window;
    private WindowFront? _front;

    private GalleryEntry(MainWindow window)
    {
        _window = window;
        Button = new Button { Name = "GalleryButton", Content = "Borea.UI gallery" };
        Button.Classes.Add("secondary");
        Button.Click += (_, _) => Open();

        // the app ends with its main window, so the gallery goes with it
        window.Closed += (_, _) => Gallery?.Close();
    }

    public Button Button { get; }

    /// <summary>The open gallery, or null.</summary>
    public GalleryWindow? Gallery { get; private set; }

    public static GalleryEntry AddTo(MainWindow window)
    {
        var entry = new GalleryEntry(window);
        window.GetLogicalDescendants().OfType<AboutSettings>().Single().AboutActions.Children.Add(entry.Button);
        return entry;
    }

    /// <summary>Opens the gallery, or brings the open one to the front.</summary>
    public void Open()
    {
        if (Gallery is not null)
        {
            _front!.BringToFront();
            return;
        }

        var theme = Application.Current!.RequestedThemeVariant;
        var gallery = new GalleryWindow { DataContext = (_window.DataContext as MainViewModel)?.Localization };
        gallery.Closed += (_, _) =>
        {
            Gallery = null;
            _front = null;

            // the sidebar's theme lasts while the gallery is open
            Application.Current!.RequestedThemeVariant = theme;
        };
        Gallery = gallery;
        _front = new WindowFront(gallery);
        gallery.Show();
    }
}
