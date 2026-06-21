using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public static class ItemizadoImportDialog
{
    public static bool ShowPreview(ItemizadoImportPlan plan, out bool confirmed)
    {
        confirmed = false;
        string summary = $"{plan.Partidas:N0} partidas · {plan.Titulos:N0} títulos · {plan.Rows.Count:N0} filas detectadas";
        if (plan.Rows.Count > 200)
            summary += " (vista previa parcial)";

        return ShowWindow(
            "Vista previa de importación",
            summary,
            "Confirme la importación. Si ya existe itemizado, se reemplazará y se borrará la cubicación asociada.",
            null,
            plan.Rows.Take(200).ToList(),
            out confirmed);
    }

    internal static bool ShowWindow(
        string title,
        string summary,
        string note,
        string? warning,
        IReadOnlyList<ItemizadoRow> rows,
        out bool confirmed)
    {
        confirmed = false;
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel { Margin = new Thickness(16, 16, 16, 8) };
        header.Children.Add(new TextBlock { Text = summary, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock { Text = note, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        if (!string.IsNullOrWhiteSpace(warning))
            header.Children.Add(new TextBlock { Text = warning, Foreground = System.Windows.Media.Brushes.DarkOrange, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        Grid.SetRow(header, 0);
        root.Children.Add(header);
        Grid.SetRow(BuildGrid(rows), 2);
        root.Children.Add(BuildGrid(rows));

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16)
        };
        var ok = new Button { Content = "Confirmar", MinWidth = 100, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = "Cancelar", MinWidth = 100, IsCancel = true };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 3);
        root.Children.Add(buttons);

        var window = new Window
        {
            Title = title,
            Width = 860,
            Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = root
        };

        bool localConfirmed = false;
        ok.Click += (_, _) => { localConfirmed = true; window.DialogResult = true; };
        cancel.Click += (_, _) => { localConfirmed = false; window.DialogResult = false; };
        var accepted = window.ShowDialog() == true;
        confirmed = accepted && localConfirmed;
        return accepted;
    }

    private static DataGrid BuildGrid(IReadOnlyList<ItemizadoRow> rows)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            Margin = new Thickness(16, 0, 16, 0),
            ItemsSource = rows.Select(r => new
            {
                Tipo = r.EsTitulo ? "Título" : "Partida",
                r.Item,
                r.Descripcion,
                r.Unidad,
                r.Cantidad
            }).ToList()
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "Tipo", Binding = new System.Windows.Data.Binding("Tipo"), Width = 70 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Ítem", Binding = new System.Windows.Data.Binding("Item"), Width = 90 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Descripción", Binding = new System.Windows.Data.Binding("Descripcion"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "Ud.", Binding = new System.Windows.Data.Binding("Unidad"), Width = 60 });
        grid.Columns.Add(new DataGridTextColumn { Header = "Cant.", Binding = new System.Windows.Data.Binding("Cantidad"), Width = 80 });
        return grid;
    }
}
