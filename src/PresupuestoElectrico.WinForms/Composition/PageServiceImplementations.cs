using PresupuestoElectrico.WinForms.Pages;

namespace PresupuestoElectrico.WinForms.Composition
{
    public sealed class ItemizadoPageService : IItemizadoPageService
    {
        private readonly IBudgetCalculationService budgetCalculation;
        private readonly ICurrencyConversionService currencyConversion;
        private readonly IValidationService validation;
        private readonly BudgetProjectSession session;

        public ItemizadoPageService(
            IBudgetCalculationService budgetCalculation,
            ICurrencyConversionService currencyConversion,
            IValidationService validation,
            BudgetProjectSession session)
        {
            this.budgetCalculation = budgetCalculation;
            this.currencyConversion = currencyConversion;
            this.validation = validation;
            this.session = session;
        }

        public ItemizadoViewModel CreateItemizadoViewModel()
        {
            var project = session.ProjectInfo;
            var cost = budgetCalculation.CalculateBudget(session.Cubicacion, BudgetSettings.FromProject(project), session.Apus, session.Itemizado);
            return new ItemizadoViewModel
            {
                Project = project,
                Cost = cost,
                Itemizado = session.Itemizado,
                Cubicacion = session.Cubicacion,
                CurrencyConversion = currencyConversion,
                Validation = validation
            };
        }
    }

    public sealed class ExportPageService : IExportService
    {
        private readonly IExcelProjectExporter excelExporter;
        private readonly IPdfProjectExporter pdfExporter;
        private readonly IPresentationLetterDocxExporter wordLetterExporter;
        private readonly BudgetProjectSession session;

        public ExportPageService(
            IExcelProjectExporter excelExporter,
            IPdfProjectExporter pdfExporter,
            IPresentationLetterDocxExporter wordLetterExporter,
            BudgetProjectSession session)
        {
            this.excelExporter = excelExporter;
            this.pdfExporter = pdfExporter;
            this.wordLetterExporter = wordLetterExporter;
            this.session = session;
        }

        public ExportViewModel CreateExportViewModel()
        {
            return new ExportViewModel
            {
                Project = session.ProjectInfo,
                ExcelExporter = excelExporter,
                PdfExporter = pdfExporter,
                WordLetterExporter = wordLetterExporter
            };
        }
    }

    public sealed class DashboardPageService : IDashboardPageService
    {
        private readonly IBudgetCalculationService budgetCalculation;
        private readonly IBudgetKpiService budgetKpiService;
        private readonly ICurrencyConversionService currencyConversion;
        private readonly BudgetProjectSession session;

        public DashboardPageService(
            IBudgetCalculationService budgetCalculation,
            IBudgetKpiService budgetKpiService,
            ICurrencyConversionService currencyConversion,
            BudgetProjectSession session)
        {
            this.budgetCalculation = budgetCalculation;
            this.budgetKpiService = budgetKpiService;
            this.currencyConversion = currencyConversion;
            this.session = session;
        }

        public DashboardPageViewModel CreateDashboardViewModel()
        {
            var project = session.ProjectInfo;
            var cost = budgetCalculation.CalculateBudget(session.Cubicacion, BudgetSettings.FromProject(project), session.Apus, session.Itemizado);
            bool hasM2 = project.MetrosCuadrados > 0m;
            var kpis = budgetKpiService.BuildDashboardKpis(cost.TotalVentaUf, cost.MaterialesUf, cost.ManoObraUf, cost.UfM2, hasM2);
            return new DashboardPageViewModel
            {
                Project = project,
                Cost = cost,
                Kpi = kpis.ToList(),
                CurrencyConversion = currencyConversion
            };
        }
    }
}
