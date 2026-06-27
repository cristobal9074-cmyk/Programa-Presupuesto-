using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public sealed record ItemizadoImportResult(
    bool Confirmed,
    IReadOnlyList<ItemizadoRow> Rows);

public static class ItemizadoImportDialog
{
    public static ItemizadoImportResult ShowPreview(ItemizadoImportPlan plan)
    {
        var rows = plan.Rows.Take(200).Select(r => new ItemizadoImportRowVm(r)).ToList();
        string summary = $"{plan.Partidas:N0} partidas · {plan.Titulos:N0} títulos · {rows.Count:N0} filas detectadas";
        if (plan.Rows.Count > 200)
            summary += " (vista previa parcial)";

        return ShowWindow(
            "Vista previa de importación",
            summary,
            "Edite las filas si es necesario antes de confirmar.",
            null,
            rows);
    }

    internal static ItemizadoImportResult ShowWindow(
        string title,
        string summary,
        string note,
        string? warning,
        List<ItemizadoImportRowVm> rows)
    {
        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        header.Children.Add(new TextBlock { Text = summary, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock { Text = note, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        if (!string.IsNullOrWhiteSpace(warning))
            header.Children.Add(new TextBlock { Text = warning, Foreground = Brushes.DarkOrange, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var grid = BuildGrid(rows);
        Grid.SetRow(grid, 1);
        root.Children.Add(grid);

        var rejectedBanner = new TextBlock
        {
            Text = "",
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromRgb(194, 65, 65)),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 8, 0, 0),
            Visibility = Visibility.Collapsed
        };
        Grid.SetRow(rejectedBanner, 2);
        root.Children.Add(rejectedBanner);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var fixBtn = new Button
        {
            Content = "Auto-corregir",
            MinWidth = 120,
            Margin = new Thickness(0, 0, 8, 0),
            Visibility = Visibility.Collapsed
        };
        var ok = new Button { Content = "Importar", MinWidth = 120, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = "Cancelar", MinWidth = 100, IsCancel = true };
        buttons.Children.Add(fixBtn);
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 4);
        root.Children.Add(buttons);

        var window = new Window
        {
            Title = title,
            Width = 900,
            Height = 580,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = root
        };

        void UpdateState()
        {
            int rejected = rows.Count(r => r.IsRejected);
            int warnings = rows.Count(r => !r.IsRejected && r.RejectionReason != "");
            int valid = rows.Count(r => !r.IsRejected && r.RejectionReason == "" && !r.EsTitulo);

            ok.Content = rejected > 0
                ? $"Importar {valid} fila(s) (omitir {rejected} rechazada(s))"
                : $"Importar {valid} fila(s)";
            ok.IsEnabled = valid > 0;

            rejectedBanner.Text = rejected > 0
                ? $"✗ {rejected} fila(s) rechazada(s) — descripción requerida. Edítelas o use Auto-corregir."
                : warnings > 0
                    ? $"⚠ {warnings} fila(s) con advertencia(s)"
                    : "";
            rejectedBanner.Visibility = rejected > 0 || warnings > 0 ? Visibility.Visible : Visibility.Collapsed;
            rejectedBanner.Background = rejected > 0
                ? new SolidColorBrush(Color.FromRgb(194, 65, 65))
                : new SolidColorBrush(Color.FromRgb(180, 83, 9));

            bool hasFixable = rows.Any(r => r.IsRejected && string.IsNullOrWhiteSpace(r.Descripcion));
            fixBtn.Visibility = hasFixable ? Visibility.Visible : Visibility.Collapsed;
        }

        fixBtn.Click += (_, _) =>
        {
            foreach (var r in rows.Where(r => r.IsRejected && string.IsNullOrWhiteSpace(r.Descripcion)))
                r.Descripcion = "(pendiente)";
            UpdateState();
            grid.Items.Refresh();
        };

        ok.Click += (_, _) => { window.DialogResult = true; };
        cancel.Click += (_, _) => { window.DialogResult = false; };
        UpdateState();

        var accepted = window.ShowDialog() == true;
        return new ItemizadoImportResult(accepted, rows.Where(r => !r.IsRejected).Select(r => r.ToRow()).ToList());
    }

    private static DataGrid BuildGrid(List<ItemizadoImportRowVm> rows)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = false,
            ItemsSource = rows,
            Margin = new Thickness(0, 8, 0, 0),
            RowHeight = 28,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            BorderThickness = new Thickness(1)
        };

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = " ",
            Binding = new Binding("StatusIcon"),
            Width = 28,
            IsReadOnly = true,
            ElementStyle = new Style(typeof(TextBlock))
        });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Código",
            Binding = new Binding("Item") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = 100
        });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Descripción",
            Binding = new Binding("Descripcion") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Ud.",
            Binding = new Binding("Unidad") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = 60
        });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Cant.",
            Binding = new Binding("Cantidad") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged },
            Width = 80
        });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Validación",
            Binding = new Binding("RejectionReason"),
            Width = 180,
            IsReadOnly = true
        });

        return grid;
    }
}
