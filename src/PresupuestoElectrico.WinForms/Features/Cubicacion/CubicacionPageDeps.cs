namespace PresupuestoElectrico;

public sealed record CubicacionPageDeps(
    BudgetProjectSession Session,
    CubicacionPageServices Services,
    IAppNavigationService Navigation,
    ICubicacionPageHost Host);
