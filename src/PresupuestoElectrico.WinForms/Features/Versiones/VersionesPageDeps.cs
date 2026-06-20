namespace PresupuestoElectrico;

public sealed record VersionesPageDeps(
    BudgetProjectSession Session,
    IVersionesPageHost Host);
