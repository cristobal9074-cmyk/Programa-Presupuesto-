namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private PageRenderRegistry pageRenderers = PageRenderRegistry.Create();

    private void InitializePageRenderers()
    {
        pageRenderers = PageRenderRegistry.Create()
            .Register(NavigationPage.Inicio, ShowProjectCenter)
            .Register(new DashboardPage(this, new MainFormDashboardServices(
                this,
                dashboardPresenter,
                BuildPersistentAlertPanel,
                BuildRealtimeVarianceDashboardCard,
                ShowDashboardMetricHistoryPanel,
                CorrectFinalReviewIssue)))
            .Register(new ProyectoPage(this, () => BuildCurrentFinalReviewSummary()))
            .Register(new ItemizadoPage(this))
            .Register(cubicacionPage = new CubicacionPage(
                this,
                onShowToast: (t, m, k, ms) => ShowToast(t, m, (ToastKind)k, ms),
                onMarkProjectDirty: MarkProjectDirty,
                onReportError: ReportHandledException,
                onCubicacionGridCreated: g => gridFixed = g))
            .Register(new CubicacionSCPage(this))
            .Register(new ApuPage(this))
            .Register(new PreciosPage(this))
            .Register(new PlantillasPage(this, v => currentTemplate = v))
            .Register(new MonedasPage(this, FetchDailyIndicatorsAsync))
            .Register(new RevisionPage(
                this,
                getSummary: () => BuildCurrentFinalReviewSummary(),
                navigateToCubicacionIssue: (itemId, codigo) => NavigateToCubicacionIssue(itemId, codigo),
                navigateToMaterialPriceIssue: issue => NavigateToMaterialPriceIssue(issue),
                editProjectSettings: EditProjectSettings,
                markDirty: scope => MarkProjectDirty(scope),
                invalidateCache: () => InvalidateFinalReviewCache(),
                doExport: kind => BeginExportFromFinalReview(kind),
                getPendingExport: () => pendingFinalReviewExport))
            .Register(new ExportarPage(
                this,
                onRequestExport: RequestExportThroughFinalReview,
                onExportBc3: ExportProjectToBc3WithDialog,
                onImportBc3: ImportProjectFromBc3WithDialog,
                onShowOfferPdfSettings: () => ShowOfferPdfSettingsDialog(false),
                onShowPresentationLetter: () => ShowPresentationLetterDialog(),
                onExportPresentationLetterDocx: ExportPresentationLetterDocxWithDialog,
                onExportCubicacionReportExcel: ExportCubicacionReportExcelWithDialog,
                onExportCubicacionReportPdf: ExportCubicacionReportPdfWithDialog,
                onShowLetterhead: ShowLetterheadDialog,
                onSaveProject: () => SaveProjectWithDialog(false),
                onLoadProject: LoadProjectWithDialog,
                onExportToJson: ExportToJsonAsync))
            .Register(NavigationPage.Preferencias, ShowPreferences);
    }
}
