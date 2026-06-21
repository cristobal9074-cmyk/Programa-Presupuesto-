using System.Windows;
using System.Windows.Controls;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Views.Placeholder;

public sealed class TakeoffPlaceholderView : UserControl
{
    public TakeoffPlaceholderView()
    {
        var session = WpfAppHost.Current.Session;
        var nav = session.PendingTakeoffNavigation;

        string partidaLabel = nav == null
            ? "Sin partida seleccionada"
            : $"{nav.ItemCode} · {nav.Description}";

        string detail = nav == null
            ? "Navegue desde Itemizado con una partida seleccionada para ver el contexto recibido."
            : $"Partida recibida (Id: {nav.ItemId}). Cubicación completa pendiente de implementación en Fase 4.";

        Content = new StackPanel
        {
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                ProjectPlaceholderView.CreateHeader("Cubicación", "Página provisional — editor de cubicación fuera de alcance Fase 3."),
                new Border
                {
                    Style = (Style)Application.Current.FindResource("Card.Surface"),
                    Padding = new Thickness(20),
                    Margin = new Thickness(0, 12, 0, 0),
                    Child = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock
                            {
                                Text = "Partida activa",
                                Style = (Style)Application.Current.FindResource("Text.SectionLabel")
                            },
                            new TextBlock
                            {
                                Text = partidaLabel,
                                Style = (Style)Application.Current.FindResource("Text.ViewTitle"),
                                Margin = new Thickness(0, 6, 0, 8)
                            },
                            new TextBlock
                            {
                                Text = detail,
                                Style = (Style)Application.Current.FindResource("Text.Body"),
                                TextWrapping = TextWrapping.Wrap
                            }
                        }
                    }
                }
            }
        };
    }
}
