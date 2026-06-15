using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public enum NavigationPage
{
    Inicio,
    Proyecto,
    Dashboard,
    Itemizado,
    Cubicacion,
    CubicacionSC,
    Calculadora,
    Versiones,
    Comparador,
    OrdenesCambio,
    Buscador,
    ListaCompra,
    Plantillas,
    HojaCosto,
    AnalisisPro,
    AnalisisLive,
    Sensibilidad,
    AuditoriaPrecios,
    Clientes,
    Monedas,
    Preferencias,
    RevisionFinal,
    Varianza,
    KanbanWorkflow,
    TimelinePartidas,
    AlertasProactivas,
    ImportacionInteligente,
    ReporteEjecutivo,
    ComparadorVisual,
    ManoObraJornada,
    PreciosVencidos,
    EstadosPago,
    Mediciones,
    ReajustePrecios,
    Exportar
}

/// <summary>
/// Estado de navegación centralizado. Evita strings free-form y concentra
/// normalización, títulos y validación de rutas en un solo lugar.
/// </summary>
public sealed class NavigationService
{
    private static readonly IReadOnlyDictionary<string, NavigationPage> KeyToPage =
        new Dictionary<string, NavigationPage>(StringComparer.OrdinalIgnoreCase)
        {
            ["Inicio"] = NavigationPage.Inicio,
            ["Proyecto"] = NavigationPage.Proyecto,
            ["Dashboard"] = NavigationPage.Dashboard,
            ["Itemizado"] = NavigationPage.Itemizado,
            ["Cubicacion"] = NavigationPage.Cubicacion,
            ["Cubicación"] = NavigationPage.Cubicacion,
            ["CubicacionSC"] = NavigationPage.CubicacionSC,
            ["C.SC"] = NavigationPage.CubicacionSC,
            ["Calculadora"] = NavigationPage.Calculadora,
            ["Versiones"] = NavigationPage.Versiones,
            ["Comparador"] = NavigationPage.Comparador,
            ["OrdenesCambio"] = NavigationPage.OrdenesCambio,
            ["Buscador"] = NavigationPage.Buscador,
            ["Materiales"] = NavigationPage.Buscador,
            ["ListaCompra"] = NavigationPage.ListaCompra,
            ["Plantillas"] = NavigationPage.Plantillas,
            ["HojaCosto"] = NavigationPage.HojaCosto,
            ["APU"] = NavigationPage.HojaCosto,
            ["AnalisisPro"] = NavigationPage.AnalisisPro,
            ["AnalisisLive"] = NavigationPage.AnalisisLive,
            ["Sensibilidad"] = NavigationPage.Sensibilidad,
            ["AuditoriaPrecios"] = NavigationPage.AuditoriaPrecios,
            ["Clientes"] = NavigationPage.Clientes,
            ["Monedas"] = NavigationPage.Monedas,
            ["Preferencias"] = NavigationPage.Preferencias,
            ["RevisionFinal"] = NavigationPage.RevisionFinal,
            ["RevisiónFinal"] = NavigationPage.RevisionFinal,
            ["Varianza"] = NavigationPage.Varianza,
            ["KanbanWorkflow"] = NavigationPage.KanbanWorkflow,
            ["Kanban"] = NavigationPage.KanbanWorkflow,
            ["TimelinePartidas"] = NavigationPage.TimelinePartidas,
            ["Timeline"] = NavigationPage.TimelinePartidas,
            ["AlertasProactivas"] = NavigationPage.AlertasProactivas,
            ["ImportacionInteligente"] = NavigationPage.ImportacionInteligente,
            ["ReporteEjecutivo"] = NavigationPage.ReporteEjecutivo,
            ["ComparadorVisual"] = NavigationPage.ComparadorVisual,
            ["ManoObraJornada"] = NavigationPage.ManoObraJornada,
            ["Jornadas"] = NavigationPage.ManoObraJornada,
            ["PreciosVencidos"] = NavigationPage.PreciosVencidos,
            ["VencimientoPrecios"] = NavigationPage.PreciosVencidos,
            ["EstadosPago"] = NavigationPage.EstadosPago,
            ["EstadoPago"] = NavigationPage.EstadosPago,
            ["Certificacion"] = NavigationPage.EstadosPago,
            ["Mediciones"] = NavigationPage.Mediciones,
            ["LineasMedicion"] = NavigationPage.Mediciones,
            ["ReajustePrecios"] = NavigationPage.ReajustePrecios,
            ["Reajuste"] = NavigationPage.ReajustePrecios,
            ["Polinomico"] = NavigationPage.ReajustePrecios,
            ["Exportar"] = NavigationPage.Exportar
        };

    public NavigationService(NavigationPage initialPage = NavigationPage.Inicio)
    {
        CurrentPage = initialPage;
    }

    public NavigationPage CurrentPage { get; private set; }

    public string CurrentKey => ToKey(CurrentPage);

    public bool NavigateTo(NavigationPage page)
    {
        if (CurrentPage == page)
            return false;

        CurrentPage = page;
        return true;
    }

    public bool NavigateTo(string? pageKey)
    {
        NavigationPage page = FromKey(pageKey);
        return NavigateTo(page);
    }

    public static NavigationPage FromKey(string? pageKey)
    {
        if (string.IsNullOrWhiteSpace(pageKey))
            return NavigationPage.Inicio;

        string clean = pageKey.Trim();
        return KeyToPage.TryGetValue(clean, out NavigationPage page) ? page : NavigationPage.Inicio;
    }

    public static string ToKey(NavigationPage page) => page switch
    {
        NavigationPage.Inicio => "Inicio",
        NavigationPage.Proyecto => "Proyecto",
        NavigationPage.Dashboard => "Dashboard",
        NavigationPage.Itemizado => "Itemizado",
        NavigationPage.Cubicacion => "Cubicacion",
        NavigationPage.CubicacionSC => "CubicacionSC",
        NavigationPage.Calculadora => "Calculadora",
        NavigationPage.Versiones => "Versiones",
        NavigationPage.Comparador => "Comparador",
        NavigationPage.OrdenesCambio => "OrdenesCambio",
        NavigationPage.Buscador => "Buscador",
        NavigationPage.ListaCompra => "ListaCompra",
        NavigationPage.Plantillas => "Plantillas",
        NavigationPage.HojaCosto => "HojaCosto",
        NavigationPage.AnalisisPro => "AnalisisPro",
        NavigationPage.AnalisisLive => "AnalisisLive",
        NavigationPage.Sensibilidad => "Sensibilidad",
        NavigationPage.AuditoriaPrecios => "AuditoriaPrecios",
        NavigationPage.Clientes => "Clientes",
        NavigationPage.Monedas => "Monedas",
        NavigationPage.Preferencias => "Preferencias",
        NavigationPage.RevisionFinal => "RevisionFinal",
        NavigationPage.Varianza => "Varianza",
        NavigationPage.KanbanWorkflow => "KanbanWorkflow",
        NavigationPage.TimelinePartidas => "TimelinePartidas",
        NavigationPage.AlertasProactivas => "AlertasProactivas",
        NavigationPage.ImportacionInteligente => "ImportacionInteligente",
        NavigationPage.ReporteEjecutivo => "ReporteEjecutivo",
        NavigationPage.ComparadorVisual => "ComparadorVisual",
        NavigationPage.ManoObraJornada => "ManoObraJornada",
        NavigationPage.PreciosVencidos => "PreciosVencidos",
        NavigationPage.EstadosPago => "EstadosPago",
        NavigationPage.Mediciones => "Mediciones",
        NavigationPage.ReajustePrecios => "ReajustePrecios",
        NavigationPage.Exportar => "Exportar",
        _ => "Dashboard"
    };

    public static string Title(NavigationPage page) => page switch
    {
        NavigationPage.Inicio => "Centro de proyectos",
        NavigationPage.Itemizado => "Itemizado del proyecto",
        NavigationPage.Cubicacion => "Cubicación de partidas",
        NavigationPage.CubicacionSC => "Cubicación servicios comunes",
        NavigationPage.HojaCosto => "APU",
        NavigationPage.Buscador => "Materiales",
        NavigationPage.ListaCompra => "Materiales - lista de compra",
        NavigationPage.Calculadora => "Cálculos desde Excel",
        NavigationPage.RevisionFinal => "Revisión",
        NavigationPage.OrdenesCambio => "Órdenes de cambio",
        NavigationPage.Dashboard => "Resumen del presupuesto",
        NavigationPage.AnalisisPro => "Análisis técnico",
        NavigationPage.AnalisisLive => "Gráficos avanzados",
        NavigationPage.Sensibilidad => "Análisis de sensibilidad",
        NavigationPage.AuditoriaPrecios => "Auditoría de precios",
        NavigationPage.Proyecto => "Datos del proyecto",
        NavigationPage.Monedas => "Datos del proyecto",
        NavigationPage.Clientes => "CRM clientes",
        NavigationPage.Preferencias => "Preferencias",
        NavigationPage.Exportar => "Exportación Excel / PDF / Word",
        NavigationPage.Versiones => "Versiones",
        NavigationPage.Comparador => "Comparador",
        NavigationPage.Varianza => "Panel de varianza",
        NavigationPage.KanbanWorkflow => "Kanban del workflow",
        NavigationPage.TimelinePartidas => "Timeline por partida",
        NavigationPage.AlertasProactivas => "Alertas proactivas",
        NavigationPage.ImportacionInteligente => "Importación Excel inteligente",
        NavigationPage.ReporteEjecutivo => "Reporte ejecutivo",
        NavigationPage.ComparadorVisual => "Comparador visual",
        NavigationPage.ManoObraJornada => "Mano de obra por jornada",
        NavigationPage.PreciosVencidos => "Vencimiento de precios",
        NavigationPage.Plantillas => "Plantillas",
        NavigationPage.EstadosPago => "Estados de pago · certificación",
        NavigationPage.Mediciones => "Líneas de medición",
        NavigationPage.ReajustePrecios => "Reajuste polinómico de precios",
        _ => ToKey(page)
    };
}
