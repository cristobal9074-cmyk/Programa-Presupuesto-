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
            ["Exportar"] = NavigationPage.Exportar,
            ["Versiones"] = NavigationPage.Versiones,
            ["VersionesPresupuesto"] = NavigationPage.Versiones,
            ["OrdenesCambio"] = NavigationPage.OrdenesCambio,
            ["OrdenCambio"] = NavigationPage.OrdenesCambio,
            // Pending pages
            ["Cotizaciones"] = NavigationPage.Cotizaciones,
            ["ComparacionProveedores"] = NavigationPage.Cotizaciones,
            ["OfertaComercial"] = NavigationPage.OfertaComercial,
            ["PaqueteFinal"] = NavigationPage.PaqueteFinal,
            // Redirects (existing pages cover these functions)
            ["Hallazgos"] = NavigationPage.RevisionFinal,
            ["Congelamiento"] = NavigationPage.RevisionFinal,
            ["ComparacionVersiones"] = NavigationPage.Versiones,
            ["ExportarPDF"] = NavigationPage.Exportar,
            ["ExportarExcel"] = NavigationPage.Exportar,
            ["ExportarWord"] = NavigationPage.Exportar,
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
        [NavigationPage.Exportar] = "Exportar",
        [NavigationPage.Versiones] = "Versiones",
        [NavigationPage.OrdenesCambio] = "OrdenesCambio",
        [NavigationPage.Cotizaciones] = "Cotizaciones",
        [NavigationPage.OfertaComercial] = "OfertaComercial",
        [NavigationPage.PaqueteFinal] = "PaqueteFinal",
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
        [NavigationPage.Exportar] = "Exportación Excel / PDF / Word",
        [NavigationPage.Versiones] = "Versiones de presupuesto",
        [NavigationPage.OrdenesCambio] = "Órdenes de cambio",
        [NavigationPage.Cotizaciones] = "Cotizaciones de proveedores",
        [NavigationPage.OfertaComercial] = "Oferta comercial",
        [NavigationPage.PaqueteFinal] = "Paquete final del proyecto",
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
    // Grupos de sub-páginas por etapa. null en Header = separador sin título.
    internal static readonly IReadOnlyList<(string? Header, string Text, AppRoute Route)> StageSubPages =
    [
        ("Proyecto",  "Centro de proyectos",     AppRoute.Inicio),
        ("Proyecto",  "Datos del proyecto",       AppRoute.Proyecto),
        ("Proyecto",  "Resumen / Dashboard",      AppRoute.Dashboard),
        ("Cubicación", "Buscador de precios",     AppRoute.Buscador),
        ("Cubicación", "Plantillas de cubicación", AppRoute.Plantillas),
        ("Cubicación", "Conjuntos eléctricos",    AppRoute.ConjuntosElectricos),
        ("Cubicación", "Servicios comunes (C.SC)", AppRoute.CubicacionSC),
        ("Costo",     "Lista de compra",          AppRoute.ListaCompra),
        ("Costo",     "Monedas y tipo de cambio", AppRoute.Monedas),
        ("Costo",     "Auditoría de precios",     AppRoute.AuditoriaPrecios),
        ("Revisión",  "Versiones de presupuesto",  AppRoute.Versiones),
        ("Revisión",  "Exportar",                 AppRoute.Exportar),
        (null,        "Configuración y preferencias", AppRoute.Preferencias),
    ];
}
