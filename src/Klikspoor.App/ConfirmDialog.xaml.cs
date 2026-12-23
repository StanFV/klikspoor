using System.Windows;

namespace Klikspoor.App;

public partial class ConfirmDialog : Window
{
    private ConfirmDialog() => InitializeComponent();

    public static bool Ask(Window owner, string heading, string message, string action)
    {
        var dialog = new ConfirmDialog { Owner = owner };
        dialog.Heading.Text = heading;
        dialog.Message.Text = message;
        dialog.ConfirmButton.Content = action;
        // The safe choice has the focus, so Enter never confirms by accident.
        dialog.CancelButton.Focus();
        return dialog.ShowDialog() == true;
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
