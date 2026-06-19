namespace PresupuestoElectrico;

public sealed record DashboardPageDeps(
    BudgetProjectSession Session,
    ICurrencyConversionService CurrencyConversion,
    IDashboardServices DashboardServices,
    IDashboardPageHost Host);
