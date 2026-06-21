using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public sealed class DocumentsPlaceholderView : UserControl
{
    public DocumentsPlaceholderView()
    {
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
        grid.Children.Add(SimpleKpi("Planos vigentes", "24"));
        grid.Children.Add(SimpleKpi("Especificaciones", "6"));
        grid.Children.Add(SimpleKpi("Addendas", "3"));
        grid.Children.Add(SimpleKpi("Consultas abiertas", "4"));

        Content = new StackPanel
        {
            Children =
            {
                ProjectPlaceholderView.CreateHeader("Antecedentes y planos", "Control documental por revisión, fecha de corte y relación directa con el presupuesto."),
                grid,
                new Border
                {
                    Style = (Style)Application.Current.FindResource("Card.Surface"),
                    Child = new TextBlock
                    {
                        Text = "Listado documental provisional — Fase 1",
                        Style = (Style)Application.Current.FindResource("Text.Body"),
                        Margin = new Thickness(16)
                    }
                }
            }
        };
    }

    private static Border SimpleKpi(string label, string value)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = label.ToUpperInvariant(), Style = (Style)Application.Current.FindResource("Text.Caption") });
        panel.Children.Add(new TextBlock { Text = value, Style = (Style)Application.Current.FindResource("Text.KpiValue"), Margin = new Thickness(0, 8, 0, 0) });
        return new Border { Style = (Style)Application.Current.FindResource("Card.Kpi"), Child = panel };
    }
}
