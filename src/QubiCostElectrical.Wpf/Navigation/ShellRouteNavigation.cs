namespace QubiCostElectrical.Wpf.Navigation;

public static class ShellRouteNavigation
{
    public static bool IsProjectRoute(ShellRoute route) =>
        route is ShellRoute.Project or ShellRoute.Documents or ShellRoute.Currency;

    public static bool IsBudgetRoute(ShellRoute route) =>
        route is ShellRoute.Itemized or ShellRoute.Takeoff or ShellRoute.CubicacionSc
            or ShellRoute.Apu or ShellRoute.Templates or ShellRoute.FloorSummary or ShellRoute.Solicitudes;

    public static bool IsPricesRoute(ShellRoute route) =>
        route is ShellRoute.Prices or ShellRoute.Quotes or ShellRoute.Purchases;

    public static bool IsCloseRoute(ShellRoute route) =>
        route is ShellRoute.Review or ShellRoute.Versions or ShellRoute.ChangeOrders
            or ShellRoute.OfferDocuments;
}
