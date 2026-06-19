namespace PresupuestoElectrico;

public sealed record ItemizadoPageDeps(
    BudgetProjectSession Session,
    ItemizadoPageServices Services,
    IAppNavigationService Navigation,
    IItemizadoPageHost Host);
