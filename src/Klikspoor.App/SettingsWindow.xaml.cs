using System.Windows;
using Klikspoor.App.ViewModels;

namespace Klikspoor.App;

/// <summary>Every change is saved at once, so the window only needs a button to close it.</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel settings;

    public SettingsWindow(SettingsViewModel settings)
    {
        this.settings = settings;
        InitializeComponent();
        DataContext = settings;
    }

    private void OnReset(object sender, RoutedEventArgs e) => settings.ResetHotkeys();
}
