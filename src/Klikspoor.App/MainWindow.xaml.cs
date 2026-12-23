using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Klikspoor.App.ViewModels;
using Klikspoor.Capture;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel;

    public MainWindow()
    {
        InitializeComponent();
        var night = (Color)FindResource("NachtColor");
        viewModel = new MainViewModel(
            new GuideStore(AppFolders.Guides),
            new RenderPalette((Color)FindResource("KlikColor"), night, Colors.White, Colors.White, (FontFamily)FindResource("KlikspoorFont")));
        viewModel.PropertyChanged += OnViewModelChanged;
        DataContext = viewModel;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!viewModel.IsRecording)
        {
            return;
        }

        // Finish the recording first, so no captured step gets lost.
        e.Cancel = true;
        if (viewModel.StopCommand.CanExecute(null))
        {
            await viewModel.StopCommand.ExecuteAsync(null);
            Close();
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsRecording)
            && !OwnWindows.SetHiddenFromCapture(new WindowInteropHelper(this).Handle, viewModel.IsRecording)
            && viewModel.IsRecording)
        {
            viewModel.Error = "Dit venster kan op de beelden komen. Sleep het uit de weg.";
        }
    }
}
