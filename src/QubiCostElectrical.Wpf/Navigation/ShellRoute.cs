namespace QubiCostElectrical.Wpf.Navigation;

public enum ShellRoute
{
    Dashboard,
    Project,
    Documents,
    Itemized,
    Takeoff,
    CubicacionSc,
    Apu,
    Templates,
    Prices,
    Quotes,
    Purchases,
    Review,
    Versions,
    OfferDocuments,
    Currency,
    Preferences,
    ChangeOrders,
    FloorSummary,
    Solicitudes,
    Costo,
    Epp,
    ManoDeObra
}

public sealed record ShellRouteInfo(
    ShellRoute Route,
    string Group,
    string Title,
    string BreadcrumbProject = "");

public static class ShellRouteCatalog
{
  private static readonly IReadOnlyDictionary<ShellRoute, ShellRouteInfo> Routes =
      new Dictionary<ShellRoute, ShellRouteInfo>
      {
          [ShellRoute.Dashboard] = new(ShellRoute.Dashboard, "Proyecto", "Resumen ejecutivo"),
          [ShellRoute.Project] = new(ShellRoute.Project, "Proyecto", "Datos del proyecto"),
          [ShellRoute.Documents] = new(ShellRoute.Documents, "Proyecto", "Antecedentes y planos"),
          [ShellRoute.Itemized] = new(ShellRoute.Itemized, "Presupuesto", "Itemizado"),
          [ShellRoute.Takeoff] = new(ShellRoute.Takeoff, "Presupuesto", "Cubicación"),
          [ShellRoute.CubicacionSc] = new(ShellRoute.CubicacionSc, "Presupuesto", "Cubicación SC"),
          [ShellRoute.Apu] = new(ShellRoute.Apu, "Presupuesto", "Análisis de precios unitarios"),
          [ShellRoute.Templates] = new(ShellRoute.Templates, "Presupuesto", "Plantillas y conjuntos"),
          [ShellRoute.Prices] = new(ShellRoute.Prices, "Precios", "Banco de precios"),
          [ShellRoute.Quotes] = new(ShellRoute.Quotes, "Precios", "Cotizaciones de proveedores"),
          [ShellRoute.Purchases] = new(ShellRoute.Purchases, "Precios", "Lista de compra"),
          [ShellRoute.Review] = new(ShellRoute.Review, "Cierre y oferta", "Revisión final"),
          [ShellRoute.Versions] = new(ShellRoute.Versions, "Cierre y oferta", "Versiones"),
          [ShellRoute.OfferDocuments] = new(ShellRoute.OfferDocuments, "Oferta", "Oferta y exportación"),
          [ShellRoute.Currency] = new(ShellRoute.Currency, "Proyecto", "Monedas e indicadores"),
          [ShellRoute.Preferences] = new(ShellRoute.Preferences, "Configuración", "Preferencias globales"),
          [ShellRoute.ChangeOrders] = new(ShellRoute.ChangeOrders, "Cierre y oferta", "Órdenes de cambio"),
          [ShellRoute.FloorSummary] = new(ShellRoute.FloorSummary, "Presupuesto", "Resumen por piso"),
    [ShellRoute.Solicitudes] = new(ShellRoute.Solicitudes, "Presupuesto", "Solicitudes"),
    [ShellRoute.Costo] = new(ShellRoute.Costo, "Presupuesto", "Costo"),
    [ShellRoute.Epp] = new(ShellRoute.Epp, "Presupuesto", "EPP"),
    [ShellRoute.ManoDeObra] = new(ShellRoute.ManoDeObra, "Presupuesto", "Mano de Obra")
};

  public static ShellRouteInfo Get(ShellRoute route) => Routes[route];
}
