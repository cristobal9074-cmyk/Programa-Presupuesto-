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
    Buscador,
    ListaCompra,
    Plantillas,
    ConjuntosElectricos,
    HojaCosto,
    AuditoriaPrecios,
    Monedas,
    Preferencias,
    RevisionFinal,
    Exportar
}

/// <summary>
/// Estado de navegacion centralizado. Solo expone rutas del flujo comercial.
/// </summary>
public sealed class NavigationService
{
    private static readonly IReadOnlyDictionary<string, NavigationPage> KeyToPage =
        new Dictionary<string, NavigationPage>(StringComparer.OrdinalIgnoreCase)
        {
            ["Inicio"] = NavigationPage.Inicio,
            ["Proyecto"] = NavigationPage.Proyecto,
            ["Dashboard"] = NavigationPage.Dashboard,
            ["Resumen"] = NavigationPage.Dashboard,
            ["Itemizado"] = NavigationPage.Itemizado,
            ["Cubicacion"] = NavigationPage.Cubicacion,
            ["Cubicación"] = NavigationPage.Cubicacion,
            ["Mediciones"] = NavigationPage.Cubicacion,
            ["LineasMedicion"] = NavigationPage.Cubicacion,
            ["CubicacionSC"] = NavigationPage.CubicacionSC,
            ["C.SC"] = NavigationPage.CubicacionSC,
            ["Buscador"] = NavigationPage.Buscador,
            ["Materiales"] = NavigationPage.Buscador,
            ["Precios"] = NavigationPage.Buscador,
            ["ListaCompra"] = NavigationPage.ListaCompra,
            ["Plantillas"] = NavigationPage.Plantillas,
            ["Conjuntos"] = NavigationPage.ConjuntosElectricos,
            ["ConjuntosElectricos"] = NavigationPage.ConjuntosElectricos,
            ["HojaCosto"] = NavigationPage.HojaCosto,
            ["APU"] = NavigationPage.HojaCosto,
            ["AuditoriaPrecios"] = NavigationPage.Buscador,
            ["Monedas"] = NavigationPage.Monedas,
            ["Preferencias"] = NavigationPage.Preferencias,
            ["RevisionFinal"] = NavigationPage.RevisionFinal,
            ["RevisiónFinal"] = NavigationPage.RevisionFinal,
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
        if (!TryFromKey(pageKey, out NavigationPage page))
        {
            System.Diagnostics.Debug.WriteLine($"[Navigation] Ruta desconocida ignorada: '{pageKey}'");
            return false;
        }
        return NavigateTo(page);
    }

    public static bool TryFromKey(string? pageKey, out NavigationPage page)
    {
        page = NavigationPage.Inicio;
        if (string.IsNullOrWhiteSpace(pageKey)) return false;
        return KeyToPage.TryGetValue(pageKey.Trim(), out page);
    }

    public static string ToKey(NavigationPage page) => page switch
    {
        NavigationPage.Inicio => "Inicio",
        NavigationPage.Proyecto => "Proyecto",
        NavigationPage.Dashboard => "Dashboard",
        NavigationPage.Itemizado => "Itemizado",
        NavigationPage.Cubicacion => "Cubicacion",
        NavigationPage.CubicacionSC => "CubicacionSC",
        NavigationPage.Buscador => "Buscador",
        NavigationPage.ListaCompra => "ListaCompra",
        NavigationPage.Plantillas => "Plantillas",
        NavigationPage.ConjuntosElectricos => "ConjuntosElectricos",
        NavigationPage.HojaCosto => "HojaCosto",
        NavigationPage.AuditoriaPrecios => "AuditoriaPrecios",
        NavigationPage.Monedas => "Monedas",
        NavigationPage.Preferencias => "Preferencias",
        NavigationPage.RevisionFinal => "RevisionFinal",
        NavigationPage.Exportar => "Exportar",
        _ => "Inicio"
    };

    public static string Title(NavigationPage page) => page switch
    {
        NavigationPage.Inicio => "Centro de proyectos",
        NavigationPage.Proyecto => "Datos del proyecto",
        NavigationPage.Dashboard => "Resumen del presupuesto",
        NavigationPage.Itemizado => "Itemizado del proyecto",
        NavigationPage.Cubicacion => "Cubicación de partidas",
        NavigationPage.CubicacionSC => "Cubicación servicios comunes",
        NavigationPage.Buscador => "Precios",
        NavigationPage.ListaCompra => "Precios - lista de compra",
        NavigationPage.Plantillas => "Plantillas",
        NavigationPage.ConjuntosElectricos => "Conjuntos eléctricos",
        NavigationPage.HojaCosto => "APU",
        NavigationPage.AuditoriaPrecios => "Auditoría de precios",
        NavigationPage.Monedas => "Datos del proyecto",
        NavigationPage.Preferencias => "Preferencias",
        NavigationPage.RevisionFinal => "Revisión",
        NavigationPage.Exportar => "Exportación Excel / PDF / Word",
        _ => ToKey(page)
    };
}
