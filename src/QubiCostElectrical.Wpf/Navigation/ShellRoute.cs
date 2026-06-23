namespace QubiCostElectrical.Wpf.Navigation;

public enum ShellRoute
{
    Dashboard,
    Project,
    Documents,
    Itemized,
    Takeoff,
    Apu,
    Templates,
    Prices,
    Quotes,
    Purchases,
    Review,
    Versions,
    Delivery,
    Export,
    Currency,
    Preferences,
    ChangeOrders
}

public sealed record ShellRouteInfo(
    ShellRoute Route,
    string Group,
    string Title,
    string BreadcrumbProject = "Edificio Nueva Apoquindo");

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
          [ShellRoute.Apu] = new(ShellRoute.Apu, "Presupuesto", "Análisis de precios unitarios"),
          [ShellRoute.Templates] = new(ShellRoute.Templates, "Presupuesto", "Plantillas y conjuntos"),
          [ShellRoute.Prices] = new(ShellRoute.Prices, "Precios", "Banco de precios"),
          [ShellRoute.Quotes] = new(ShellRoute.Quotes, "Precios", "Cotizaciones de proveedores"),
          [ShellRoute.Purchases] = new(ShellRoute.Purchases, "Precios", "Lista de compra"),
          [ShellRoute.Review] = new(ShellRoute.Review, "Cierre", "Revisión final"),
          [ShellRoute.Versions] = new(ShellRoute.Versions, "Cierre", "Versiones"),
          [ShellRoute.Delivery] = new(ShellRoute.Delivery, "Entrega", "Preparación de oferta"),
          [ShellRoute.Export] = new(ShellRoute.Export, "Entrega", "Entrega y exportación"),
          [ShellRoute.Currency] = new(ShellRoute.Currency, "Proyecto", "Monedas e indicadores"),
          [ShellRoute.Preferences] = new(ShellRoute.Preferences, "Configuración", "Preferencias globales"),
          [ShellRoute.ChangeOrders] = new(ShellRoute.ChangeOrders, "Cierre", "Órdenes de cambio")
      };

  public static ShellRouteInfo Get(ShellRoute route) => Routes[route];
}
