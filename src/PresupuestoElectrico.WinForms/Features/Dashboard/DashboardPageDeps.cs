namespace PresupuestoElectrico;

public sealed record DashboardPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    IDashboardServices DashboardServices,
    IDashboardPageHost Host);
