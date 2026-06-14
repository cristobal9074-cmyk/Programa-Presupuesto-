namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void InitializePresenters()
    {
        budgetPresenter = new BudgetPresenter(services, projectSession);
        dashboardPresenter = new DashboardPresenter(services, projectSession);
        cubicacionPresenter = new CubicacionPresenter(services, projectSession);
        apuPresenter = new ApuPresenter(services, projectSession);
        exportPresenter = new ExportPresenter(services, projectSession);
        navigationPresenter = new NavigationPresenter(navigationService);
    }
}
