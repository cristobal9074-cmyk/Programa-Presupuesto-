namespace PresupuestoElectrico;

public sealed record CubicacionSCPageDeps(
    BudgetProjectSession Session,
    CubicacionSCPageServices Services,
    ICubicacionSCPageHost Host);
