namespace PresupuestoElectrico;

public static class DashboardPresenterServiceFactory
{
    public static DashboardPresenterServices From(AppServices services) => new(
        services.BudgetCalculation,
        services.BudgetKpi,
        services.PartidaCompletion,
        services.FinalReview,
        new DashboardExecutiveService());
}
