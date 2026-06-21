using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public sealed class DashboardPlaceholderView : UserControl
{
    public DashboardPlaceholderView()
    {
        var root = new StackPanel();

        root.Children.Add(new TextBlock
        {
            Text = "Resumen del presupuesto",
            Style = (Style)Application.Current.FindResource("Text.ViewTitle"),
            Margin = new Thickness(0, 0, 0, 4)
        });
        root.Children.Add(new TextBlock
        {
            Text = "Vista ejecutiva orientada a decisiones: avance, costos, margen, alertas y próximo paso.",
            Style = (Style)Application.Current.FindResource("Text.Body"),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 620,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
        grid.Children.Add(CreateKpi("Oferta total", "12.486,2 UF", "↑ 2,8% desde V04", Brushes.Green));
        grid.Children.Add(CreateKpi("Costo directo", "9.174,8 UF", "73,5% de la oferta", null));
        grid.Children.Add(CreateKpi("Margen proyectado", "18,4%", "Objetivo: 18,0%", Brushes.Green));
        grid.Children.Add(CreateKpi("Avance", "82%", "Progreso general", null));
        root.Children.Add(grid);

        Content = root;
    }

    private static Border CreateKpi(string label, string value, string meta, Brush? metaBrush)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = label.ToUpperInvariant(),
            Style = (Style)Application.Current.FindResource("Text.Caption"),
            Margin = new Thickness(0, 0, 0, 8)
        });
        panel.Children.Add(new TextBlock
        {
            Text = value,
            Style = (Style)Application.Current.FindResource("Text.KpiValue")
        });
        panel.Children.Add(new TextBlock
        {
            Text = meta,
            Style = (Style)Application.Current.FindResource("Text.Caption"),
            Foreground = metaBrush ?? (Brush)Application.Current.FindResource("Brush.Muted"),
            Margin = new Thickness(0, 6, 0, 0)
        });

        return new Border
        {
            Style = (Style)Application.Current.FindResource("Card.Kpi"),
            Child = panel
        };
    }
}
