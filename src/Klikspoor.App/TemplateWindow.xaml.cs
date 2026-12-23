using System.Windows;
using Klikspoor.App.ViewModels;
using Klikspoor.Core.Rendering;
using Microsoft.Win32;

namespace Klikspoor.App;

public partial class TemplateWindow : Window
{
    private readonly TemplateViewModel viewModel;

    public TemplateWindow(TemplateViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Closed += Close;
        Loaded += async (_, _) =>
        {
            NameBox.Focus();
            await viewModel.LoadFontsAsync();
        };
    }

    private void OnChooseLogo(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Logo kiezen", Filter = "Afbeeldingen|*.png;*.jpg;*.jpeg;*.svg" };
        if (dialog.ShowDialog(this) == true)
        {
            viewModel.ChooseLogo(dialog.FileName);
        }
    }

    private void OnChooseAccent(object sender, RoutedEventArgs e)
    {
        if (ColorDialog.Ask(this, viewModel.AccentColor) is { } color)
        {
            viewModel.Accent = ColorTools.ToText(color);
        }
    }

    private void OnChooseText(object sender, RoutedEventArgs e)
    {
        if (ColorDialog.Ask(this, viewModel.TextColor) is { } color)
        {
            viewModel.Text = ColorTools.ToText(color);
        }
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (ConfirmDialog.Ask(this, "Sjabloon naar de prullenbak?", "Je handleidingen en eerdere exports veranderen niet.", "Naar prullenbak"))
        {
            viewModel.Delete();
        }
    }
}
