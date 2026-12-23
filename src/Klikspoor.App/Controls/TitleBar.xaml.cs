using System.Windows;
using System.Windows.Controls;

namespace Klikspoor.App.Controls;

/// <summary>The dark title bar of the large windows.</summary>
public partial class TitleBar : UserControl
{
    public TitleBar() => InitializeComponent();

    private Window Owner => Window.GetWindow(this)!;

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(Owner);

    private void OnMaximize(object sender, RoutedEventArgs e)
    {
        if (Owner.WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(Owner);
        }
        else
        {
            SystemCommands.MaximizeWindow(Owner);
        }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Owner.Close();
}
