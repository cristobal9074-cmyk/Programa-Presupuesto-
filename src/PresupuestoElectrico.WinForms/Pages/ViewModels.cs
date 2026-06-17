namespace PresupuestoElectrico.WinForms.Pages
{
    public sealed class ItemizadoViewModel
    {
        public ProjectInfoRow Project { get; set; }
        public CostBreakdown Cost { get; set; }
        public List<ItemizadoRow> Itemizado { get; set; }
        public List<CubicacionRow> Cubicacion { get; set; }
        public ICurrencyConversionService CurrencyConversion { get; set; }
        public IValidationService Validation { get; set; }
    }

    public sealed class ExportViewModel
    {
        public ProjectInfoRow Project { get; set; }
        public IExcelProjectExporter ExcelExporter { get; set; }
        public IPdfProjectExporter PdfExporter { get; set; }
        public IPresentationLetterDocxExporter WordLetterExporter { get; set; }
    }

    public sealed class DashboardPageViewModel
    {
        public ProjectInfoRow Project { get; set; }
        public CostBreakdown Cost { get; set; }
        public List<DashboardKpiViewModel> Kpi { get; set; }
        public ICurrencyConversionService CurrencyConversion { get; set; }
    }
}
