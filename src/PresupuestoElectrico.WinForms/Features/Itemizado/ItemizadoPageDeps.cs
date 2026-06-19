namespace PresupuestoElectrico;

public sealed record ItemizadoPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    IItemizadoPageHost Host);
