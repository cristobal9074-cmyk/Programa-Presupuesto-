namespace PresupuestoElectrico;

public sealed record ApuPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    IApuPageHost Host);
