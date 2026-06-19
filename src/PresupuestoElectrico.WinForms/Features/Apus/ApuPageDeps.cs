namespace PresupuestoElectrico;

public sealed record ApuPageDeps(
    BudgetProjectSession Session,
    ApuPageServices Services,
    IApuPageHost Host);
