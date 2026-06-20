namespace PresupuestoElectrico;

public sealed record OrdenesCambioPageDeps(
    BudgetProjectSession Session,
    IOrdenesCambioPageHost Host);
