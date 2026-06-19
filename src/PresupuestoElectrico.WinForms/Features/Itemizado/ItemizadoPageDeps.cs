namespace PresupuestoElectrico;

public sealed record ItemizadoPageDeps(
    BudgetProjectSession Session,
    ItemizadoPageServices Services,
    IItemizadoPageHost Host);
