using System.Windows;
using System.Windows.Controls;

namespace Klikspoor.App;

public partial class TitleDialog : Window
{
    private TitleDialog() => InitializeComponent();

    /// <summary>Gives the new text, or null when the user cancels.</summary>
    public static string? Ask(Window owner, string heading, string label, string value)
    {
        var dialog = new TitleDialog { Owner = owner };
        dialog.Heading.Text = heading;
        dialog.Label.Text = label;
        dialog.Value.Text = value;
        dialog.Value.SelectAll();
        dialog.Value.Focus();
        return dialog.ShowDialog() == true ? dialog.Value.Text.Trim() : null;
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) => SaveButton.IsEnabled = Value.Text.Trim().Length > 0;

    private void OnSave(object sender, RoutedEventArgs e) => DialogResult = true;
}
