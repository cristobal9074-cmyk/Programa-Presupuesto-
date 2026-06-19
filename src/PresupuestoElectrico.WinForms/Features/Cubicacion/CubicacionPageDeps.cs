namespace PresupuestoElectrico;

public sealed record CubicacionPageDeps(
    BudgetProjectSession Session,
    CubicacionPageServices Services,
    ICubicacionPageHost Host);
