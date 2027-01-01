using Avalonia.Controls;

namespace Borea.App.Views;

/// <summary>What a row or a page shows while it installs: how far the install is, with Pause and Cancel. What installs is its data context; the class <c>long</c> is for a page.</summary>
public partial class InstallProgressView : UserControl
{
    public InstallProgressView()
    {
        InitializeComponent();
    }
}
