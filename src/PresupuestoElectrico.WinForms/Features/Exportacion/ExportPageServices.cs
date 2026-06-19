namespace PresupuestoElectrico;

public sealed record ExportPageServices(
    IExcelProjectExporter ExcelExporter,
    IPdfProjectExporter PdfExporter,
    ICubicacionReportExcelExporter CubicacionReportExcelExporter,
    ICubicacionReportPdfExporter CubicacionReportPdfExporter,
    IItemizadoSpreadsheetReader ItemizadoSpreadsheet)
{
    public static ExportPageServices From(AppServices services) => new(
        services.ExcelExporter,
        services.PdfExporter,
        services.CubicacionReportExcelExporter,
        services.CubicacionReportPdfExporter,
        services.ItemizadoSpreadsheet);
}
