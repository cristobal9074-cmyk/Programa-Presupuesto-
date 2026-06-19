namespace PresupuestoElectrico;

public sealed record PreciosPageDeps(
    BudgetProjectSession Session,
    PreciosPageServices Services,
    IPreciosPageHost Host);
