using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

internal static class NavigationPageCatalog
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

    private static readonly IReadOnlyDictionary<NavigationPage, string> PageToKey = new Dictionary<NavigationPage, string>
    {
        [NavigationPage.Inicio] = "Inicio",
        [NavigationPage.Proyecto] = "Proyecto",
        [NavigationPage.Dashboard] = "Dashboard",
        [NavigationPage.Itemizado] = "Itemizado",
        [NavigationPage.Cubicacion] = "Cubicacion",
        [NavigationPage.CubicacionSC] = "CubicacionSC",
        [NavigationPage.Buscador] = "Buscador",
        [NavigationPage.ListaCompra] = "ListaCompra",
        [NavigationPage.Plantillas] = "Plantillas",
        [NavigationPage.ConjuntosElectricos] = "ConjuntosElectricos",
        [NavigationPage.HojaCosto] = "HojaCosto",
        [NavigationPage.AuditoriaPrecios] = "AuditoriaPrecios",
        [NavigationPage.Monedas] = "Monedas",
        [NavigationPage.Preferencias] = "Preferencias",
        [NavigationPage.RevisionFinal] = "RevisionFinal",
        [NavigationPage.Exportar] = "Exportar"
    };

    private static readonly IReadOnlyDictionary<NavigationPage, string> PageToTitle = new Dictionary<NavigationPage, string>
    {
        [NavigationPage.Inicio] = "Centro de proyectos",
        [NavigationPage.Proyecto] = "Datos del proyecto",
        [NavigationPage.Dashboard] = "Resumen del presupuesto",
        [NavigationPage.Itemizado] = "Itemizado del proyecto",
        [NavigationPage.Cubicacion] = "Cubicación de partidas",
        [NavigationPage.CubicacionSC] = "Cubicación servicios comunes",
        [NavigationPage.Buscador] = "Precios",
        [NavigationPage.ListaCompra] = "Precios - lista de compra",
        [NavigationPage.Plantillas] = "Plantillas",
        [NavigationPage.ConjuntosElectricos] = "Conjuntos eléctricos",
        [NavigationPage.HojaCosto] = "APU",
        [NavigationPage.AuditoriaPrecios] = "Auditoría de precios",
        [NavigationPage.Monedas] = "Datos del proyecto",
        [NavigationPage.Preferencias] = "Preferencias",
        [NavigationPage.RevisionFinal] = "Revisión",
        [NavigationPage.Exportar] = "Exportación Excel / PDF / Word"
    };

    internal static bool TryFromKey(string? pageKey, out NavigationPage page)
    {
        page = NavigationPage.Inicio;
        if (string.IsNullOrWhiteSpace(pageKey))
        {
            return false;
        }

        return KeyToPage.TryGetValue(pageKey.Trim(), out page);
    }

    internal static string ToKey(NavigationPage page)
        => PageToKey.TryGetValue(page, out var key) ? key : "Inicio";

    internal static string Title(NavigationPage page)
        => PageToTitle.TryGetValue(page, out var title) ? title : ToKey(page);
}

internal static class ShellNavigationCatalog
{
    internal static readonly IReadOnlyList<(string Text, AppRoute Route)> SecondaryTools =
    [
        ("Centro de proyectos", AppRoute.Inicio),
        ("Cubicación S.C.", AppRoute.CubicacionSC),
        ("Plantillas de cubicación", AppRoute.Plantillas),
        ("Conjuntos eléctricos", AppRoute.ConjuntosElectricos),
        ("Configuración", AppRoute.Preferencias)
    ];

    internal static readonly IReadOnlyList<(string Text, AppRoute Route)> ExperimentalTools =
    [
        ("Resumen / Dashboard", AppRoute.Dashboard),
        ("Lista de compra", AppRoute.ListaCompra),
        ("Auditoría de precios", AppRoute.AuditoriaPrecios),
        ("Monedas (pantalla separada)", AppRoute.Monedas)
    ];
}
