namespace PresupuestoElectrico;

public enum AppRoute
{
    Home = 0,
    Inicio = Home,
    Proyecto,
    Dashboard,
    Itemizado,
    Cubicacion,
    CubicacionSC,
    CubicacionServiciosComunes = CubicacionSC,
    Buscador,
    Precios = Buscador,
    ListaCompra,
    Plantillas,
    ConjuntosElectricos,
    Conjuntos = ConjuntosElectricos,
    HojaCosto,
    Apu = HojaCosto,
    AuditoriaPrecios,
    Monedas,
    Preferencias,
    RevisionFinal,
    Revision = RevisionFinal,
    Exportar,
    Versiones,
    OrdenesCambio,
    Cotizaciones,
    OfertaComercial,
    PaqueteFinal
}

public static class AppRouteMapper
{
    public static AppRoute FromNavigationPage(NavigationPage page) => page switch
    {
        NavigationPage.Inicio => AppRoute.Inicio,
        NavigationPage.Proyecto => AppRoute.Proyecto,
        NavigationPage.Dashboard => AppRoute.Dashboard,
        NavigationPage.Itemizado => AppRoute.Itemizado,
        NavigationPage.Cubicacion => AppRoute.Cubicacion,
        NavigationPage.CubicacionSC => AppRoute.CubicacionSC,
        NavigationPage.Buscador => AppRoute.Buscador,
        NavigationPage.ListaCompra => AppRoute.ListaCompra,
        NavigationPage.Plantillas => AppRoute.Plantillas,
        NavigationPage.ConjuntosElectricos => AppRoute.ConjuntosElectricos,
        NavigationPage.HojaCosto => AppRoute.HojaCosto,
        NavigationPage.AuditoriaPrecios => AppRoute.AuditoriaPrecios,
        NavigationPage.Monedas => AppRoute.Monedas,
        NavigationPage.Preferencias => AppRoute.Preferencias,
        NavigationPage.RevisionFinal => AppRoute.RevisionFinal,
        NavigationPage.Exportar => AppRoute.Exportar,
        NavigationPage.Versiones => AppRoute.Versiones,
        NavigationPage.OrdenesCambio => AppRoute.OrdenesCambio,
        NavigationPage.Cotizaciones => AppRoute.Cotizaciones,
        NavigationPage.OfertaComercial => AppRoute.OfertaComercial,
        NavigationPage.PaqueteFinal => AppRoute.PaqueteFinal,
        _ => AppRoute.Inicio
    };

    public static NavigationPage ToNavigationPage(AppRoute route) => route switch
    {
        AppRoute.Inicio => NavigationPage.Inicio,
        AppRoute.Proyecto => NavigationPage.Proyecto,
        AppRoute.Dashboard => NavigationPage.Dashboard,
        AppRoute.Itemizado => NavigationPage.Itemizado,
        AppRoute.Cubicacion => NavigationPage.Cubicacion,
        AppRoute.CubicacionSC => NavigationPage.CubicacionSC,
        AppRoute.Buscador => NavigationPage.Buscador,
        AppRoute.ListaCompra => NavigationPage.ListaCompra,
        AppRoute.Plantillas => NavigationPage.Plantillas,
        AppRoute.ConjuntosElectricos => NavigationPage.ConjuntosElectricos,
        AppRoute.HojaCosto => NavigationPage.HojaCosto,
        AppRoute.AuditoriaPrecios => NavigationPage.AuditoriaPrecios,
        AppRoute.Monedas => NavigationPage.Monedas,
        AppRoute.Preferencias => NavigationPage.Preferencias,
        AppRoute.RevisionFinal => NavigationPage.RevisionFinal,
        AppRoute.Exportar => NavigationPage.Exportar,
        AppRoute.Versiones => NavigationPage.Versiones,
        AppRoute.OrdenesCambio => NavigationPage.OrdenesCambio,
        AppRoute.Cotizaciones => NavigationPage.Cotizaciones,
        AppRoute.OfertaComercial => NavigationPage.OfertaComercial,
        AppRoute.PaqueteFinal => NavigationPage.PaqueteFinal,
        _ => NavigationPage.Inicio
    };
}
