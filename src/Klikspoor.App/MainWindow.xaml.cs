using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Klikspoor.App;

/// <summary>Phase 0 style sheet. The first column has live buttons, the others show a fixed state.</summary>
public partial class MainWindow : Window
{
    private static readonly string[] Columns = ["Rust", "Aanwijzen", "Ingedrukt", "Toetsenbordfocus", "Uitgeschakeld"];

    public MainWindow()
    {
        InitializeComponent();
        States.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(186) });
        foreach (var _ in Columns)
        {
            States.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(222) });
        }

        States.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < Columns.Length; i++)
        {
            Place(new TextBlock { Text = Columns[i], Style = Find<Style>("TekstBijschrift"), FontSize = 15 }, 0, i + 1);
        }

        AddRow("Hoofdactie", "KnopHoofd", "Exporteren", "KlikHoverBrush", "KlikPressedBrush");
        AddRow("Tweede actie", "KnopTweede", "Zoom op klik", "NevelBrush", "LijnBrush");
        AddRow("Rustige actie", "KnopRustig", "Annuleren", "NevelBrush", "LijnBrush");
        AddRow("Verwijderen", "KnopVerwijderen", "Stap verwijderen", "FoutTintBrush", "FoutPressedBrush", "FoutPressedTextBrush");
    }

    private void AddRow(string name, string style, string text, string hover, string pressed, string? pressedText = null)
    {
        States.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var row = States.RowDefinitions.Count - 1;
        Place(new TextBlock { Text = name, Style = Find<Style>("TekstBasis"), FontSize = 16, FontWeight = FontWeights.Bold }, row, 0);
        for (var i = 0; i < Columns.Length; i++)
        {
            var button = new Button { Content = text, Style = Find<Style>(style), Focusable = i == 0, IsEnabled = i != 4 };
            switch (i)
            {
                case 1:
                    button.Background = Find<Brush>(hover);
                    break;
                case 2:
                    button.Background = Find<Brush>(pressed);
                    button.Foreground = pressedText is null ? button.Foreground : Find<Brush>(pressedText);
                    break;
            }

            var cell = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
            cell.Children.Add(button);
            if (i == 3)
            {
                cell.Children.Add(new Border
                {
                    Margin = new Thickness(-5),
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(12),
                    BorderBrush = Find<Brush>("ZoomBrush"),
                });
            }

            Place(cell, row, i + 1);
        }
    }

    private void Place(FrameworkElement element, int row, int column)
    {
        element.Margin = new Thickness(0, row == 0 ? 0 : 14, 0, 0);
        element.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        States.Children.Add(element);
    }

    private T Find<T>(string key) => (T)FindResource(key);
}
