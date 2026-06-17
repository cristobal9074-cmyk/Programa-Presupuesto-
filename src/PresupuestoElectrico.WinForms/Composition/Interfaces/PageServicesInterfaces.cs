using PresupuestoElectrico.WinForms.Pages;

namespace PresupuestoElectrico.WinForms.Composition
{
    public interface IItemizadoPageService
    {
        ItemizadoViewModel CreateItemizadoViewModel();
    }

    public interface IExportService
    {
        ExportViewModel CreateExportViewModel();
    }

    public interface IDashboardPageService
    {
        DashboardPageViewModel CreateDashboardViewModel();
    }
}
