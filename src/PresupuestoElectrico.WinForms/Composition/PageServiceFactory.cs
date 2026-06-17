namespace PresupuestoElectrico.WinForms.Composition
{
    public static class PageServiceFactory
    {
        public static IItemizadoPageService CreateItemizadoService(AppServices appServices, BudgetProjectSession session)
        {
            return new ItemizadoPageService(
                appServices.BudgetCalculation,
                appServices.CurrencyConversion,
                appServices.Validation,
                session);
        }

        public static IExportService CreateExportService(AppServices appServices, BudgetProjectSession session)
        {
            return new ExportPageService(
                appServices.ExcelExporter,
                appServices.PdfExporter,
                appServices.WordLetterExporter,
                session);
        }

        public static IDashboardPageService CreateDashboardService(AppServices appServices, BudgetProjectSession session)
        {
            return new DashboardPageService(
                appServices.BudgetCalculation,
                appServices.BudgetKpi,
                appServices.CurrencyConversion,
                session);
        }
    }
}
