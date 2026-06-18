namespace PresupuestoElectrico.WinForms.Composition
{
    public interface IExportService
    {
        ExportViewModel CreateExportViewModel();
    }

    public interface IDashboardPageService
    {
        DashboardPageViewModel CreateDashboardViewModel();
    }
}
