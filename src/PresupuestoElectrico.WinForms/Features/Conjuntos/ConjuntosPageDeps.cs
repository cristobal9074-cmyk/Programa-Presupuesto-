namespace PresupuestoElectrico;

public sealed record ConjuntosPageDeps(
    BudgetProjectSession Session,
    IConjuntosPageHost Host);
