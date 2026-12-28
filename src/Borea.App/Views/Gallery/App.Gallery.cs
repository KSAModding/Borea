using Borea.App.Views;
using Borea.App.Views.Gallery;

namespace Borea.App;

public partial class App
{
    partial void AddGalleryEntry(MainWindow window) => GalleryEntry.AddTo(window);
}
