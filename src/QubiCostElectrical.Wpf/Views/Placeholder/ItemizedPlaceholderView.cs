using System.Windows;
using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public sealed class ItemizedPlaceholderView : UserControl
{
    public ItemizedPlaceholderView()
    {
        var table = new DataGrid
        {
            Style = (Style)Application.Current.FindResource("DataGrid.Prototype"),
            ColumnHeaderStyle = (Style)Application.Current.FindResource("DataGridColumnHeader.Prototype"),
            CellStyle = (Style)Application.Current.FindResource("DataGridCell.Prototype"),
            RowStyle = (Style)Application.Current.FindResource("DataGridRow.Prototype"),
            Height = 220,
            ItemsSource = new[]
            {
                new { Item = "2.1.1", Desc = "Canalización EMT 20 mm", Estado = "Cubicando", Total = "636,64" },
                new { Item = "2.1.2", Desc = "Canalización EMT 25 mm", Estado = "Revisar", Total = "411,32" }
            }
        };
        table.Columns.Add(new DataGridTextColumn { Header = "Ítem", Binding = new System.Windows.Data.Binding("Item"), Width = 80 });
        table.Columns.Add(new DataGridTextColumn { Header = "Descripción", Binding = new System.Windows.Data.Binding("Desc"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "Estado", Binding = new System.Windows.Data.Binding("Estado"), Width = 100 });
        table.Columns.Add(new DataGridTextColumn { Header = "Total UF", Binding = new System.Windows.Data.Binding("Total"), Width = 90 });

        Content = new StackPanel
        {
            Children =
            {
                ProjectPlaceholderView.CreateHeader("Itemizado", "Grilla limpia orientada al trabajo diario. Implementación completa pendiente para Fase 2."),
                new Border { Style = (Style)Application.Current.FindResource("Card.Surface"), Child = table }
            }
        };
    }
}
