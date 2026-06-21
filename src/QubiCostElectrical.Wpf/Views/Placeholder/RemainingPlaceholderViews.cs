using System.Windows;
using System.Windows.Controls;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

internal static class PlaceholderContentFactory
{
    public static StackPanel Build(string title, string description) => new()
    {
        Children =
        {
            ProjectPlaceholderView.CreateHeader(title, description),
            new Border
            {
                Style = (Style)Application.Current.FindResource("Card.Surface"),
                Child = new TextBlock
                {
                    Text = "Contenido provisional navegable. Sin lógica de dominio en Fase 1.",
                    Style = (Style)Application.Current.FindResource("Text.Body"),
                    Margin = new Thickness(16)
                }
            }
        }
    };
}

public sealed class ApuPlaceholderView : UserControl
{
    public ApuPlaceholderView() => Content = PlaceholderContentFactory.Build("APU", "Análisis de precios unitarios — placeholder Fase 1.");
}

public sealed class TemplatesPlaceholderView : UserControl
{
    public TemplatesPlaceholderView() => Content = PlaceholderContentFactory.Build("Plantillas y conjuntos", "Biblioteca reutilizable — placeholder Fase 1.");
}

public sealed class PricesPlaceholderView : UserControl
{
    public PricesPlaceholderView() => Content = PlaceholderContentFactory.Build("Banco de precios", "Catálogo central — placeholder Fase 1.");
}

public sealed class QuotesPlaceholderView : UserControl
{
    public QuotesPlaceholderView() => Content = PlaceholderContentFactory.Build("Cotizaciones de proveedores", "Comparación de cotizaciones — placeholder Fase 1.");
}

public sealed class PurchasesPlaceholderView : UserControl
{
    public PurchasesPlaceholderView() => Content = PlaceholderContentFactory.Build("Lista de compra", "Consolidación de recursos — placeholder Fase 1.");
}

public sealed class ReviewPlaceholderView : UserControl
{
    public ReviewPlaceholderView() => Content = PlaceholderContentFactory.Build("Revisión final", "Cierre guiado antes de emitir oferta — placeholder Fase 1.");
}

public sealed class VersionsPlaceholderView : UserControl
{
    public VersionsPlaceholderView() => Content = PlaceholderContentFactory.Build("Versiones y comparación", "Versiones congeladas — placeholder Fase 1.");
}

public sealed class ExportPlaceholderView : UserControl
{
    public ExportPlaceholderView() => Content = PlaceholderContentFactory.Build("Oferta y exportación", "Paquete de entrega — placeholder Fase 1.");
}
