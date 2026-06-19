namespace PresupuestoElectrico;

public sealed record PreciosPageDeps(
    BudgetProjectSession Session,
    PreciosPageServices Services,
    IAppNavigationService Navigation,
    IPreciosPageHost Host);
