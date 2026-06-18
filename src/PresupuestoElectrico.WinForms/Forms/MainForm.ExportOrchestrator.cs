using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ExportOrchestrator _exportOrchestrator = null!;

    private void InitializeExportOrchestrator()
    {
        var deps = new ExportOrchestratorDeps(
            Host: this,
            OwnerForm: this,
            BuildExportContext: BuildExportContext,
            GetOfferNetAmount: OfferNetAmountUf,
            GetCostBreakdown: () => GetCachedBudgetCostBreakdown(),
            GetUfValue: () => valorUfClp,
            SetUfValue: v => valorUfClp = v,
            GetProjectTitle: ProjectTitle,
            SafeFileName: SafeFileName,
            GetUserDisplayName: UserDisplayName,
            GetProjectCurrencyLabel: ProjectCurrencyLabel,
            GetClientName: () => currentClientName,
            GetBudgetStatus: () => currentBudgetStatus,
            IsExportAllowed: () => exportAllowedFromFinalReview,
            RequestExportThroughFinalReview: format => RequestExportThroughFinalReview(format),
            SetExportAllowed: v => exportAllowedFromFinalReview = v,
            SaveUiState: SaveCurrentUiStateSafe,
            GetAreaTotals: GetAreaTotalsCached,
            GetMaterialTotals: GetMaterialTotalsCached,
            PartidaWorkflow: projectSession.PartidaWorkflow,
            AnalyzeVariance: AnalyzeVariance,
            EvaluateAlerts: EvaluateProactiveAlerts,
            VarianceColor: VarianceColor,
            FormatMoneyFromUf: FormatMoneyFromUf,
            FormatUfDelta: FormatUfDelta,
            WorkflowDraftConst: WorkflowDraft,
            WorkflowReviewConst: WorkflowReview,
            WorkflowApprovedConst: WorkflowApproved,
            WorkflowEquals: WorkflowEquals,
            GetOfferPdfSettings: () => offerPdfSettings,
            SetOfferPdfSettings: v => offerPdfSettings = v,
            CloneOfferPdfSettings: CloneOfferPdfSettings,
            EnsureDefaultOfferPdfData: EnsureDefaultOfferPdfData,
            ApplyUserLetterheadTo: ApplyUserLetterheadTo,
            GetDefaultPresentationLetterText: DefaultPresentationLetterText,
            ParseDecimal: ParseDecimal,
            InvalidateMaterialSearchIndex: InvalidateMaterialSearchIndex,
            CreateActionButton: ActionButton,
            CreateGrid: MakeGrid,
            CreateCleanCard: CleanCard,
            BeginBusyOperation: BeginBusyOperationString,
            RunBackgroundAsync: RunBackgroundAsyncExport
        );
        _exportOrchestrator = new ExportOrchestrator(deps);
    }

    // Wrappers needed because of Func delegate type mismatches
    private System.IDisposable BeginBusyOperationString(string message) => BeginBusyOperation(message);
    private System.Threading.Tasks.Task RunBackgroundAsyncExport(string name, System.Func<object> action, bool showProgress)
        => RunBackgroundAsync(name, action, showProgress);

    // Proxy methods — all callers keep working unchanged
    private void ExportExcelWithDialog() => _exportOrchestrator.ExportExcelWithDialog();
    private void ExportPdfWithDialog() => _exportOrchestrator.ExportPdfWithDialog();
    private void ExportCubicacionReportExcelWithDialog() => _exportOrchestrator.ExportCubicacionReportExcelWithDialog();
    private void ExportCubicacionReportPdfWithDialog() => _exportOrchestrator.ExportCubicacionReportPdfWithDialog();
    private void ExportProjectToBc3WithDialog() => _exportOrchestrator.ExportProjectToBc3WithDialog();
    private void ImportProjectFromBc3WithDialog() => _exportOrchestrator.ImportProjectFromBc3WithDialog();
    private void ImportItemizadoFromExcel() => _exportOrchestrator.ImportItemizadoFromExcel();
    private void ShowIntelligentExcelImportPreview() => _exportOrchestrator.ShowIntelligentExcelImportPreview();
    private void ShowExecutiveReportPage() => _exportOrchestrator.ShowExecutiveReportPage();
    private void ExportExecutiveOnePagePdf() => _exportOrchestrator.ExportExecutiveOnePagePdf();
    private bool ShowOfferPdfSettingsDialog(bool exportAfterSave) => _exportOrchestrator.ShowOfferPdfSettingsDialog(exportAfterSave);
    private void ShowPresentationLetterDialog() => _exportOrchestrator.ShowPresentationLetterDialog();
    private List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)> BuildOfferItemizadoClienteRows()
        => _exportOrchestrator.BuildOfferItemizadoClienteRows();
    private bool EnsureUfValueConfigured() => _exportOrchestrator.EnsureUfValueConfigured();
    private void ExportProjectToXlsx(string path) => _exportOrchestrator.ExportProjectToXlsx(path);
    private void ExportProjectToPdf(string path) => _exportOrchestrator.ExportProjectToPdf(path);
    private void ExportOfferPdf(string path) => _exportOrchestrator.ExportOfferPdf(path);
    private decimal OfferNetAmountUf() => _exportOrchestrator.OfferNetAmount();
    private void ExportClosedXmlCartaPresentacion(ClosedXML.Excel.XLWorkbook wb) => _exportOrchestrator.ExportClosedXmlCartaPresentacion(wb);

    // ── Proxies that were in old Export.cs ──────────────────────────────────

    private async void ExportPresentationLetterDocxWithDialog()
    {
        EnsureDefaultOfferPdfData();
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar carta de presentación editable",
            Filter = "Documento Word (*.docx)|*.docx",
            FileName = SafeFileName(ProjectTitle()) + "_CartaPresentacion.docx",
            OverwritePrompt = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var exportContext = BuildExportContext();
        using (BeginBusyOperation("Exportando carta DOCX..."))
        {
            await RunBackgroundAsync("Exportar carta DOCX", () => services.WordLetterExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
        }
        status.Text = $"Carta DOCX exportada: {System.IO.Path.GetFileName(dialog.FileName)}";
        AppToast.ShowSuccess("Carta DOCX exportada correctamente.");
    }

    // ── Methods from old Export.cs needed by other partials ────────────────

    private BudgetSettings CurrentBudgetSettings()
    {
        return new BudgetSettings
        {
            MetrosCuadrados = metrosCuadrados,
            HerramientasPct = herramientasPct,
            MermasPct = mermasPct,
            ApuMode = apuCostingMode,
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = gastosGeneralesPct,
                UtilidadPct = utilidadPct,
                RiesgoPct = riesgoPct,
                DescuentoPct = descuentoPct,
                IvaPct = ivaPct <= 0m ? 19m : ivaPct,
                IncluirIvaEnTotal = incluirIvaEnTotal
            },
            Currency = new CurrencyPolicy
            {
                MonedaPresupuesto = ProjectCurrencyLabel(),
                ValorUfClp = valorUfClp,
                TipoCambioUsdClp = tipoCambioUsdClp
            }
        };
    }

    private CostBreakdown GetFullCostBreakdown() => GetCachedBudgetCostBreakdown();

    private (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) GetCostBreakdown()
    {
        var cost = GetFullCostBreakdown();
        return (cost.CostoDirectoUf, cost.GastosGeneralesUf, cost.SubtotalUf, cost.UtilidadUf, cost.TotalVentaUf, cost.UfM2);
    }

    private List<(string Area, decimal Total)> GetAreaTotals() => GetAreaTotalsCached();
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotals() => GetMaterialTotalsCached();

    private string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    private ExportProjectContext BuildExportContext()
    {
        EnsureDefaultOfferPdfData();
        var snapshot = CreateProjectSnapshot();
        var offer = CloneOfferPdfSettings(offerPdfSettings);
        ApplyUserLetterheadTo(offer);
        snapshot.Proyecto.OfertaPdf = offer;
        return new ExportProjectContext
        {
            Data = snapshot,
            CurrentProjectPath = currentProjectPath,
            ExportedBy = UserDisplayName(),
            ExportedAt = DateTime.Now,
            SensitivityMaterialPct = sensitivityMaterialPct,
            OfferNetAmountUf = OfferNetAmountUf(),
            ReviewSummary = BuildCurrentFinalReviewSummary()
        };
    }

    private decimal PromptDecimal(string title, string message, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(460, 180),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };

        var label = new Label { Dock = DockStyle.Top, Height = 54, Text = message, Padding = AppTheme.Pad(14, 12, 14, 0), ForeColor = AppTheme.TextDark };
        var txt = new MaterialTextBox { Dock = DockStyle.Top, Height = 28, Text = defaultValue, Margin = AppTheme.Pad(AppTheme.SpaceMD), BorderStyle = BorderStyle.None };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        var ok = ActionButton("Aceptar", AppTheme.Navy, Color.White, 100);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 100);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        form.Controls.Add(buttons);
        form.Controls.Add(txt);
        form.Controls.Add(label);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(this) == DialogResult.OK ? ParseDecimal(txt.Text) : 0;
    }

    // ── ClosedXML helper wrappers (used by legacy partials) ───────────────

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

    // ── Excel import helpers (delegated to ItemizadoImportParser) ──────────

    private string HeaderKey(string value) => ItemizadoImportParser.HeaderKey(value);
    private int FindColumn(List<string> headers, params string[] names) => ItemizadoImportParser.FindColumn(headers, names);
    private string GetCell(List<string> row, int column) => ItemizadoImportParser.GetCell(row, column);

    // Support methods for OfferPdf delegates
    private OfferPdfSettings CloneOfferPdfSettings(OfferPdfSettings source)
    {
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(source ?? new OfferPdfSettings(), ProjectJsonOptions());
            return System.Text.Json.JsonSerializer.Deserialize<OfferPdfSettings>(json, ProjectJsonOptions()) ?? new OfferPdfSettings();
        }
        catch
        {
            return new OfferPdfSettings();
        }
    }

    private void EnsureDefaultOfferPdfData()
    {
        offerPdfSettings ??= new OfferPdfSettings();
        if (string.IsNullOrWhiteSpace(offerPdfSettings.OfferNumber))
        {
            string candidate = System.IO.Path.GetFileNameWithoutExtension(currentProjectPath);
            offerPdfSettings.OfferNumber = string.IsNullOrWhiteSpace(candidate) ? DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture) : candidate;
        }
        if (offerPdfSettings.OfferDate == default)
            offerPdfSettings.OfferDate = DateTime.Today;
        if (offerPdfSettings.ValidityDays <= 0)
            offerPdfSettings.ValidityDays = 30;
        if (offerPdfSettings.Productos == null)
            offerPdfSettings.Productos = new List<OfferProductSpecificationRow>();
        if (offerPdfSettings.Productos.Count == 0)
        {
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Tableros eléctricos", Marca = "BETEL, EMBU", Especificacion = "Equivalente técnico previa aprobación" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Equipamiento tableros", Marca = "Schneider Electric, Legrand", Especificacion = "Equivalente técnico previa aprobación" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Artefactos", Marca = "Living Light", Especificacion = "O equivalente técnico" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Generadores eléctricos", Marca = "ELECTROPOWER", Especificacion = "O equivalente técnico" });
        }
        if (offerPdfSettings.Planos == null)
            offerPdfSettings.Planos = new List<OfferPlanReferenceRow>();
        if (string.IsNullOrWhiteSpace(offerPdfSettings.PresentationLetterTitle))
            offerPdfSettings.PresentationLetterTitle = "CARTA DE PRESENTACIÓN";
        if (string.IsNullOrWhiteSpace(offerPdfSettings.PresentationLetterText))
            offerPdfSettings.PresentationLetterText = DefaultPresentationLetterText();
    }

    private string DefaultPresentationLetterText()
    {
        string company = string.IsNullOrWhiteSpace(_prefs.LetterheadCompanyName) ? "_____" : _prefs.LetterheadCompanyName.Trim();
        return $"Mediante la presente, {company} viene en presentar la siguiente oferta económica por el proyecto \"{ProjectTitle()}\", según los alcances, especificaciones técnicas y condiciones comerciales descritas en las páginas siguientes.";
    }

    private string FormatUf(decimal value) => value.ToString("N3") + " UF";
    private string FormatUfDelta(decimal value) => value.ToString("+#,##0.000;-#,##0.000;0.000") + " UF";

    // Cached area/material totals used by export orchestrator
    private List<(string Area, decimal Total)>? _areaTotalsCache;
    private int _areaTotalsCacheCubicacionVersion = -1;
    private List<(string Area, decimal Total)> GetAreaTotalsCached()
    {
        int version = projectSession.GetScopeVersion("cubicacion");
        if (_areaTotalsCache != null && _areaTotalsCacheCubicacionVersion == version)
            return _areaTotalsCache;
        _areaTotalsCache = services.BudgetCalculation.GetAreaTotals(Cubicacion);
        _areaTotalsCacheCubicacionVersion = version;
        return _areaTotalsCache;
    }

    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)>? _materialTotalsCache;
    private int _materialTotalsCacheCubicacionVersion = -1;
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotalsCached()
    {
        int version = projectSession.GetScopeVersion("cubicacion");
        if (_materialTotalsCache != null && _materialTotalsCacheCubicacionVersion == version)
            return _materialTotalsCache;
        _materialTotalsCache = services.BudgetCalculation.GetMaterialTotals(Cubicacion);
        _materialTotalsCacheCubicacionVersion = version;
        return _materialTotalsCache;
    }
}
