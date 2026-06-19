namespace PresupuestoElectrico;

public sealed record CubicacionPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    ICubicacionPageHost Host);
