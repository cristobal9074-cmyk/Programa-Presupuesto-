using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ExportShellService
{
    private readonly IProjectLifecycleShell _shell;
    private ExportOrchestrator _exportOrchestrator = null!;

    private List<(string Area, decimal Total)>? _areaTotalsCache;
    private int _areaTotalsCacheCubicacionVersion = -1;
    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)>? _materialTotalsCache;
    private int _materialTotalsCacheCubicacionVersion = -1;

    internal ExportShellService(IProjectLifecycleShell shell) => _shell = shell;

    internal void Initialize()
    {
        var deps = new ExportOrchestratorDeps(
            Services: ExportPageServices.From(_shell.ShellState.Services),
            ProjectSession: _shell.ShellState.Session,
            GetProjectData: () => _shell.ShellState.Session.Data,
            Workspace: _shell.ShellLayout.Workspace,
            SetStatus: text => _shell.ShellLayout.Status.Text = text,
            ShowToast: (title, message, kind) => _shell.ShellPresentation.ShowToast(title, message, kind),
            ReportError: (ex, context) => _shell.ShellPresentation.ReportHandledException(ex, context, showUser: false),
            ClearWorkspace: _shell.ShellNavigation.ClearWorkspaceControls,
            Navigate: page => _shell.ShellNavigation.Navigate(page),
            PushUndoPoint: _shell.ShellOps.PushUndoPoint,
            MarkProjectDirty: _shell.ShellPersistence.MarkProjectDirty,
            OwnerForm: _shell.ShellForm,
            BuildExportContext: BuildExportContext,
            GetOfferNetAmount: OfferNetAmountUf,
            GetCostBreakdown: () => _shell.ShellOps.GetCachedBudgetCostBreakdown(),
            GetUfValue: () => _shell.ShellState.ValorUfClp,
            SetUfValue: v => _shell.ShellState.ValorUfClp = v,
            GetProjectTitle: _shell.ShellOps.ProjectTitle,
            SafeFileName: _shell.ShellOps.SafeFileName,
            GetUserDisplayName: _shell.ShellOps.UserDisplayName,
            GetProjectCurrencyLabel: _shell.ShellOps.ProjectCurrencyLabel,
            GetClientName: () => _shell.ShellState.CurrentClientName,
            GetBudgetStatus: () => _shell.ShellState.CurrentBudgetStatus,
            IsExportAllowed: () => _shell.ShellState.ExportAllowedFromFinalReview,
            RequestExportThroughFinalReview: format => _shell.ShellOps.RequestExportThroughFinalReview(format),
            SetExportAllowed: v => _shell.ShellState.ExportAllowedFromFinalReview = v,
            SaveUiState: _shell.ShellLayout.SaveCurrentUiStateSafe,
            GetAreaTotals: GetAreaTotalsCached,
            GetMaterialTotals: GetMaterialTotalsCached,
            PartidaWorkflow: _shell.ShellState.Session.PartidaWorkflow,
            AnalyzeVariance: _shell.ShellOps.AnalyzeVariance,
            EvaluateAlerts: _shell.ShellOps.EvaluateProactiveAlerts,
            VarianceColor: _shell.ShellOps.VarianceColor,
            FormatMoneyFromUf: _shell.ShellOps.FormatMoneyFromUf,
            FormatUfDelta: FormatUfDelta,
            WorkflowDraftConst: _shell.ShellOps.WorkflowDraft,
            WorkflowReviewConst: _shell.ShellOps.WorkflowReview,
            WorkflowApprovedConst: _shell.ShellOps.WorkflowApproved,
            WorkflowEquals: _shell.ShellOps.WorkflowEquals,
            GetOfferPdfSettings: () => _shell.ShellState.OfferPdfSettings,
            SetOfferPdfSettings: v => _shell.ShellState.OfferPdfSettings = v,
            CloneOfferPdfSettings: CloneOfferPdfSettings,
            EnsureDefaultOfferPdfData: EnsureDefaultOfferPdfData,
            ApplyUserLetterheadTo: _shell.ShellOps.ApplyUserLetterheadTo,
            GetDefaultPresentationLetterText: DefaultPresentationLetterText,
            ParseDecimal: _shell.ShellOps.ParseDecimal,
            InvalidateMaterialSearchIndex: _shell.ShellOps.InvalidateMaterialSearchIndex,
            CreateActionButton: _shell.ShellPresentation.ActionButton,
            CreateGrid: _shell.ShellPresentation.MakeGrid,
            CreateCleanCard: _shell.ShellPresentation.CleanCard,
            BeginBusyOperation: _shell.ShellOps.BeginBusyOperation,
            RunBackgroundAsync: _shell.ShellOps.RunBackgroundAsyncExport
        );
        _exportOrchestrator = new ExportOrchestrator(deps);
    }

    internal void ExportExcelWithDialog() => _ = _exportOrchestrator.ExportExcelWithDialog();
    internal void ExportPdfWithDialog() => _ = _exportOrchestrator.ExportPdfWithDialog();
    internal void ExportCubicacionReportExcelWithDialog() => _ = _exportOrchestrator.ExportCubicacionReportExcelWithDialog();
    internal void ExportCubicacionReportPdfWithDialog() => _ = _exportOrchestrator.ExportCubicacionReportPdfWithDialog();
    internal void ImportItemizadoFromExcel() => _exportOrchestrator.ImportItemizadoFromExcel();
    internal void ShowIntelligentExcelImportPreview() => _exportOrchestrator.ShowIntelligentExcelImportPreview();
    internal void ShowExecutiveReportPage() => _exportOrchestrator.ShowExecutiveReportPage();
    internal void ExportExecutiveOnePagePdf() => _exportOrchestrator.ExportExecutiveOnePagePdf();
    internal bool ShowOfferPdfSettingsDialog(bool exportAfterSave) => _exportOrchestrator.ShowOfferPdfSettingsDialog(exportAfterSave);
    internal void ShowPresentationLetterDialog() => _exportOrchestrator.ShowPresentationLetterDialog();
    internal List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)> BuildOfferItemizadoClienteRows()
        => _exportOrchestrator.BuildOfferItemizadoClienteRows();
    internal bool EnsureUfValueConfigured() => _exportOrchestrator.EnsureUfValueConfigured();
    internal void ExportProjectToXlsx(string path) => _exportOrchestrator.ExportProjectToXlsx(path);
    internal void ExportProjectToPdf(string path) => _exportOrchestrator.ExportProjectToPdf(path);
    internal void ExportOfferPdf(string path) => _exportOrchestrator.ExportOfferPdf(path);
    internal decimal OfferNetAmountUf() => _exportOrchestrator.OfferNetAmount();

    internal async Task ExportPresentationLetterDocxWithDialog()
    {
        try
        {
            EnsureDefaultOfferPdfData();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar carta de presentación editable",
                Filter = "Documento Word (*.docx)|*.docx",
                FileName = _shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle()) + "_CartaPresentacion.docx",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(_shell.ShellForm) != DialogResult.OK) return;
            var exportContext = BuildExportContext();
            using (_shell.ShellOps.BeginBusyOperation("Exportando carta DOCX..."))
            {
                await _shell.ShellOps.RunBackgroundAsyncAction(
                    "Exportar carta DOCX",
                    () => _shell.ShellState.Shell.Export.WordLetter.Export(exportContext, dialog.FileName),
                    showProgress: true);
            }
            _shell.ShellLayout.Status.Text = $"Carta DOCX exportada: {Path.GetFileName(dialog.FileName)}";
            AppToast.ShowSuccess("Carta DOCX exportada correctamente.");
        }
        catch (Exception ex)
        {
            AppLog.Error("ExportShellService", "No se pudo exportar carta de presentación DOCX", ex);
            _shell.ShellPresentation.ReportHandledException(ex, "Exportar carta DOCX", showUser: true);
        }
    }

    internal BudgetSettings CurrentBudgetSettings()
    {
        return new BudgetSettings
        {
            MetrosCuadrados = _shell.ShellState.MetrosCuadrados,
            HerramientasPct = _shell.ShellState.HerramientasPct,
            MermasPct = _shell.ShellState.MermasPct,
            ApuMode = _shell.ShellState.ApuCostingMode,
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = _shell.ShellState.GastosGeneralesPct,
                UtilidadPct = _shell.ShellState.UtilidadPct,
                RiesgoPct = _shell.ShellState.RiesgoPct,
                DescuentoPct = _shell.ShellState.DescuentoPct,
                IvaPct = _shell.ShellState.IvaPct <= 0m ? 19m : _shell.ShellState.IvaPct,
                IncluirIvaEnTotal = _shell.ShellState.IncluirIvaEnTotal
            },
            Currency = new CurrencyPolicy
            {
                MonedaPresupuesto = _shell.ShellOps.ProjectCurrencyLabel(),
                ValorUfClp = _shell.ShellState.ValorUfClp,
                TipoCambioUsdClp = _shell.ShellState.TipoCambioUsdClp
            }
        };
    }

    internal CostBreakdown GetFullCostBreakdown() => _shell.ShellOps.GetCachedBudgetCostBreakdown();

    internal (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) GetCostBreakdown()
    {
        var cost = GetFullCostBreakdown();
        return (cost.CostoDirectoUf, cost.GastosGeneralesUf, cost.SubtotalUf, cost.UtilidadUf, cost.TotalVentaUf, cost.UfM2);
    }

    internal List<(string Area, decimal Total)> GetAreaTotals() => GetAreaTotalsCached();
    internal List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotals() => GetMaterialTotalsCached();

    internal string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    internal ExportProjectContext BuildExportContext()
    {
        EnsureDefaultOfferPdfData();
        var snapshot = _shell.ShellOps.CreateProjectSnapshot();
        var offer = CloneOfferPdfSettings(_shell.ShellState.OfferPdfSettings);
        var reportTemplate = CloneReportTemplateSettings(_shell.Preferences.ReportTemplate);
        _shell.ShellOps.ApplyUserLetterheadTo(offer);
        snapshot.Proyecto.OfertaPdf = offer;
        return new ExportProjectContext
        {
            Data = snapshot,
            CurrentProjectPath = _shell.ShellState.CurrentProjectPath,
            ExportedBy = _shell.ShellOps.UserDisplayName(),
            ExportedAt = AppClock.Now,
            SensitivityMaterialPct = 0m,
            OfferNetAmountUf = OfferNetAmountUf(),
            ReviewSummary = _shell.ShellOps.BuildCurrentFinalReviewSummary(),
            ReportTemplate = reportTemplate
        };
    }

    internal decimal PromptDecimal(string title, string message, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(460, 180),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = AppTheme.Panel
        };

        var label = new Label { Dock = DockStyle.Top, Height = 54, Text = message, Padding = AppTheme.Pad(14, 12, 14, 0), ForeColor = AppTheme.TextDark };
        var txt = new MaterialTextBox { Dock = DockStyle.Top, Height = 28, Text = defaultValue, Margin = AppTheme.Pad(AppTheme.SpaceMD), BorderStyle = BorderStyle.None };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        var ok = _shell.ShellPresentation.ActionButton("Aceptar", AppTheme.Navy, AppTheme.OnPrimary, 100);
        var cancel = _shell.ShellPresentation.ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        form.Controls.Add(buttons);
        form.Controls.Add(txt);
        form.Controls.Add(label);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(_shell.ShellForm) == DialogResult.OK ? _shell.ShellOps.ParseDecimal(txt.Text) : 0;
    }

    internal OfferPdfSettings CloneOfferPdfSettings(OfferPdfSettings source)
    {
        try
        {
            var json = JsonSerializer.Serialize(source ?? new OfferPdfSettings(), _shell.ShellOps.ProjectJsonOptions());
            return JsonSerializer.Deserialize<OfferPdfSettings>(json, _shell.ShellOps.ProjectJsonOptions()) ?? new OfferPdfSettings();
        }
        catch
        {
            return new OfferPdfSettings();
        }
    }

    internal ExportReportTemplateSettings CloneReportTemplateSettings(ReportTemplatePreferences source)
    {
        try
        {
            var json = JsonSerializer.Serialize(source ?? new ReportTemplatePreferences(), _shell.ShellOps.ProjectJsonOptions());
            return JsonSerializer.Deserialize<ExportReportTemplateSettings>(json, _shell.ShellOps.ProjectJsonOptions()) ?? new ExportReportTemplateSettings();
        }
        catch
        {
            var fallback = new ReportTemplatePreferences();
            return new ExportReportTemplateSettings
            {
                TemplateName = fallback.TemplateName,
                CoverTitle = fallback.CoverTitle,
                CoverSubtitle = fallback.CoverSubtitle,
                ShowDraftWatermark = fallback.ShowDraftWatermark,
                ShowCover = fallback.ShowCover,
                ShowExecutiveSummary = fallback.ShowExecutiveSummary,
                ShowItemizedDetail = fallback.ShowItemizedDetail,
                ShowCubicacionDetail = fallback.ShowCubicacionDetail,
                ShowPriceValidity = fallback.ShowPriceValidity,
                ShowTermsAndConditions = fallback.ShowTermsAndConditions,
                ShowCoverTraceability = fallback.ShowCoverTraceability,
                OrderedFields = fallback.OrderedFields?.ToList() ?? new()
            };
        }
    }

    internal void EnsureDefaultOfferPdfData()
    {
        var settings = _shell.ShellState.OfferPdfSettings ?? new OfferPdfSettings();
        if (string.IsNullOrWhiteSpace(settings.OfferNumber))
        {
            string candidate = Path.GetFileNameWithoutExtension(_shell.ShellState.CurrentProjectPath);
            settings.OfferNumber = string.IsNullOrWhiteSpace(candidate)
                ? AppClock.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                : candidate;
        }
        if (settings.OfferDate == default)
            settings.OfferDate = DateTime.Today;
        if (settings.ValidityDays <= 0)
            settings.ValidityDays = 30;
        if (settings.Productos == null)
            settings.Productos = new List<OfferProductSpecificationRow>();
        if (settings.Productos.Count == 0)
        {
            settings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Tableros eléctricos", Marca = "BETEL, EMBU", Especificacion = "Equivalente técnico previa aprobación" });
            settings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Equipamiento tableros", Marca = "Schneider Electric, Legrand", Especificacion = "Equivalente técnico previa aprobación" });
            settings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Artefactos", Marca = "Living Light", Especificacion = "O equivalente técnico" });
            settings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Generadores eléctricos", Marca = "ELECTROPOWER", Especificacion = "O equivalente técnico" });
        }
        if (settings.Planos == null)
            settings.Planos = new List<OfferPlanReferenceRow>();
        if (string.IsNullOrWhiteSpace(settings.PresentationLetterTitle))
            settings.PresentationLetterTitle = "CARTA DE PRESENTACIÓN";
        if (string.IsNullOrWhiteSpace(settings.PresentationLetterText))
            settings.PresentationLetterText = DefaultPresentationLetterText();
        _shell.ShellState.OfferPdfSettings = settings;
    }

    internal string DefaultPresentationLetterText()
    {
        string company = string.IsNullOrWhiteSpace(_shell.Preferences.LetterheadCompanyName)
            ? "_____"
            : _shell.Preferences.LetterheadCompanyName.Trim();
        return $"Mediante la presente, {company} viene en presentar la siguiente oferta económica por el proyecto \"{_shell.ShellOps.ProjectTitle()}\", según los alcances, especificaciones técnicas y condiciones comerciales descritas en las páginas siguientes.";
    }

    internal string FormatUf(decimal value) => value.ToString("N3") + " UF";
    internal string FormatUfDelta(decimal value) => value.ToString("+#,##0.000;-#,##0.000;0.000") + " UF";

    internal void InvalidateAnalisisDatasetCaches()
    {
        _areaTotalsCache = null;
        _materialTotalsCache = null;
        _areaTotalsCacheCubicacionVersion = -1;
        _materialTotalsCacheCubicacionVersion = -1;
    }

    private List<(string Area, decimal Total)> GetAreaTotalsCached()
    {
        int version = _shell.ShellState.Session.GetScopeVersion("cubicacion");
        if (_areaTotalsCache != null && _areaTotalsCacheCubicacionVersion == version)
            return _areaTotalsCache;
        _areaTotalsCache = _shell.ShellState.Shell.Budget.Calculation.GetAreaTotals(_shell.ShellState.Session.Cubicacion);
        _areaTotalsCacheCubicacionVersion = version;
        return _areaTotalsCache;
    }

    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotalsCached()
    {
        int version = _shell.ShellState.Session.GetScopeVersion("cubicacion");
        if (_materialTotalsCache != null && _materialTotalsCacheCubicacionVersion == version)
            return _materialTotalsCache;
        _materialTotalsCache = _shell.ShellState.Shell.Budget.Calculation.GetMaterialTotals(_shell.ShellState.Session.Cubicacion);
        _materialTotalsCacheCubicacionVersion = version;
        return _materialTotalsCache;
    }
}
