using System.Windows;
using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public sealed class ProjectPlaceholderView : UserControl
{
    public ProjectPlaceholderView()
    {
        var form = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        for (int i = 0; i < 3; i++)
            form.ColumnDefinitions.Add(new ColumnDefinition());

        AddField(form, 0, 0, "Nombre del proyecto", "Edificio Nueva Apoquindo");
        AddField(form, 0, 1, "Código interno", "PE-2026-014");
        AddField(form, 0, 2, "Estado", "En revisión");

        var card = new Border { Style = (Style)Application.Current.FindResource("Card.Surface"), Child = form };

        Content = new StackPanel
        {
            Children =
            {
                CreateHeader("Datos del proyecto", "Información centralizada de obra, cliente, parámetros económicos y reglas comerciales."),
                card
            }
        };
    }

    private static void AddField(Panel parent, int row, int col, string label, string value)
    {
        var stack = new StackPanel { Margin = new Thickness(col == 0 ? 0 : 12, row == 0 ? 0 : 12, 0, 0) };
        stack.Children.Add(new TextBlock { Text = label, Style = (Style)Application.Current.FindResource("Form.Label") });
        stack.Children.Add(new TextBox { Text = value, Style = (Style)Application.Current.FindResource("Form.TextBox"), IsReadOnly = true });
        if (parent is Grid grid)
        {
            Grid.SetRow(stack, row);
            Grid.SetColumn(stack, col);
            grid.Children.Add(stack);
        }
    }

    internal static StackPanel CreateHeader(string title, string description) => new()
    {
        Children =
        {
            new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("Text.ViewTitle"), Margin = new Thickness(0,0,0,4) },
            new TextBlock { Text = description, Style = (Style)Application.Current.FindResource("Text.Body"), TextWrapping = TextWrapping.Wrap, MaxWidth = 620, Margin = new Thickness(0,0,0,16) }
        }
    };
}
