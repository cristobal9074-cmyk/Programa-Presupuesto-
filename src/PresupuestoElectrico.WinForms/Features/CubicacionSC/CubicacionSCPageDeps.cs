namespace PresupuestoElectrico;

public sealed record CubicacionSCPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    ICubicacionSCPageHost Host);
