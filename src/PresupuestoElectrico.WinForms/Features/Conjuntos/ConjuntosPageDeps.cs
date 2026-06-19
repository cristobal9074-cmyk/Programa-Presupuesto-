namespace PresupuestoElectrico;

public sealed record ConjuntosPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    IConjuntosPageHost Host);
