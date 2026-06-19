using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ExportShellService exportShell = null!;

    private void InitializeExportShell()
    {
        exportShell = new ExportShellService(this);
        exportShell.Initialize();
    }

    private IDisposable BeginBusyOperationString(string message) => BeginBusyOperation(message);
    private Task RunBackgroundAsyncExport(string name, Func<object> action, bool showProgress)
        => RunBackgroundAsync(name, action, showProgress);

    private void ExportExcelWithDialog() => exportShell.ExportExcelWithDialog();
    private void ExportPdfWithDialog() => exportShell.ExportPdfWithDialog();
    private void ExportCubicacionReportExcelWithDialog() => exportShell.ExportCubicacionReportExcelWithDialog();
    private void ExportCubicacionReportPdfWithDialog() => exportShell.ExportCubicacionReportPdfWithDialog();
    private void ExportProjectToBc3WithDialog() => exportShell.ExportProjectToBc3WithDialog();
    private void ImportProjectFromBc3WithDialog() => exportShell.ImportProjectFromBc3WithDialog();
    private void ImportItemizadoFromExcel() => exportShell.ImportItemizadoFromExcel();
    private void ShowIntelligentExcelImportPreview() => exportShell.ShowIntelligentExcelImportPreview();
    private void ShowExecutiveReportPage() => exportShell.ShowExecutiveReportPage();
    private void ExportExecutiveOnePagePdf() => exportShell.ExportExecutiveOnePagePdf();
    private bool ShowOfferPdfSettingsDialog(bool exportAfterSave) => exportShell.ShowOfferPdfSettingsDialog(exportAfterSave);
    private void ShowPresentationLetterDialog() => exportShell.ShowPresentationLetterDialog();
    private List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)> BuildOfferItemizadoClienteRows()
        => exportShell.BuildOfferItemizadoClienteRows();
    private bool EnsureUfValueConfigured() => exportShell.EnsureUfValueConfigured();
    private void ExportProjectToXlsx(string path) => exportShell.ExportProjectToXlsx(path);
    private void ExportProjectToPdf(string path) => exportShell.ExportProjectToPdf(path);
    private void ExportOfferPdf(string path) => exportShell.ExportOfferPdf(path);
    private decimal OfferNetAmountUf() => exportShell.OfferNetAmountUf();
    private void ExportClosedXmlCartaPresentacion(ClosedXML.Excel.XLWorkbook wb) => exportShell.ExportClosedXmlCartaPresentacion(wb);
    private void ExportPresentationLetterDocxWithDialog() => exportShell.ExportPresentationLetterDocxWithDialog();
    private BudgetSettings CurrentBudgetSettings() => exportShell.CurrentBudgetSettings();
    private CostBreakdown GetFullCostBreakdown() => exportShell.GetFullCostBreakdown();
    private (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) GetCostBreakdown()
        => exportShell.GetCostBreakdown();
    private List<(string Area, decimal Total)> GetAreaTotals() => exportShell.GetAreaTotals();
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotals() => exportShell.GetMaterialTotals();
    private string ShortLabel(string text, int max) => exportShell.ShortLabel(text, max);
    private ExportProjectContext BuildExportContext() => exportShell.BuildExportContext();
    private decimal PromptDecimal(string title, string message, string defaultValue) => exportShell.PromptDecimal(title, message, defaultValue);

    private static double D(decimal value) => ClosedXmlExportStyler.ToDouble(value);
    private void AddSheetTitle(IXLWorksheet ws, string title, int columnCount) => ClosedXmlExportStyler.AddSheetTitle(ws, title, columnCount);
    private void SetHeaderRow(IXLWorksheet ws, int row, IEnumerable<string> headers, int startColumn = 1) => ClosedXmlExportStyler.SetHeaderRow(ws, row, headers, startColumn);
    private void StyleClosedXmlTable(IXLWorksheet ws, int headerRow, int firstColumn, int lastRow, int lastColumn, string tableName) => ClosedXmlExportStyler.StyleClosedXmlTable(ws, headerRow, firstColumn, lastRow, lastColumn, tableName);
    private void PrepareClosedXmlSheet(IXLWorksheet ws) => ClosedXmlExportStyler.PrepareClosedXmlSheet(ws);
    private void FinalizeClosedXmlWorksheet(IXLWorksheet ws) => ClosedXmlExportStyler.FinalizeClosedXmlWorksheet(ws);
    private void WriteInfoPair(IXLWorksheet ws, int row, string label, object? value, string? numberFormat = null) => ClosedXmlExportStyler.WriteInfoPair(ws, row, label, value, numberFormat);
    private string UfExcelFormat() => ClosedXmlExportStyler.UfExcelFormat();
    private string ClpExcelFormat() => ClosedXmlExportStyler.ClpExcelFormat();
    private string UsdExcelFormat() => ClosedXmlExportStyler.UsdExcelFormat();
    private string ProjectCurrencyExcelFormat() => ClosedXmlExportStyler.ProjectCurrencyExcelFormat(ProjectCurrencyLabel());

    private string HeaderKey(string value) => ItemizadoImportParser.HeaderKey(value);
    private int FindColumn(List<string> headers, params string[] names) => ItemizadoImportParser.FindColumn(headers, names);
    private string GetCell(List<string> row, int column) => ItemizadoImportParser.GetCell(row, column);
}
