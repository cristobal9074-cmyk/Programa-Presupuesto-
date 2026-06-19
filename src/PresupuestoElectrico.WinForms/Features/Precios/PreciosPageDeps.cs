namespace PresupuestoElectrico;

public sealed record PreciosPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    IPreciosPageHost Host);
