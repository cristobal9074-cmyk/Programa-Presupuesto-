namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private PageRenderRegistry pageRenderers = PageRenderRegistry.Create();

    private void InitializePageRenderers()
    {
        pageRenderers = PageRenderRegistry.Create()
            .Register(NavigationPage.Inicio, ShowProjectCenter)
            .Register(NavigationPage.Dashboard, ShowDashboard)
            .Register(new ProyectoPage(this, () => BuildCurrentFinalReviewSummary()))
            .Register(NavigationPage.Itemizado, ShowItemizado)
            .Register(cubicacionPage = new CubicacionPage(
                this,
                onShowToast: (t, m, k, ms) => ShowToast(t, m, (ToastKind)k, ms),
                onMarkProjectDirty: MarkProjectDirty,
                onReportError: ReportHandledException,
                onCubicacionGridCreated: g => gridFixed = g))
            .Register(new CubicacionSCPage(this))
            .Register(NavigationPage.HojaCosto, ShowHojaCosto)
            .Register(NavigationPage.Buscador, ShowBuscador)
            .Register(NavigationPage.ListaCompra, ShowListaCompra)
            .Register(NavigationPage.Plantillas, ShowPlantillas)
            .Register(NavigationPage.AuditoriaPrecios, ShowPriceAudit)
            .Register(new MonedasPage(this, FetchDailyIndicatorsAsync))
            .Register(NavigationPage.RevisionFinal, ShowRevisionFinal)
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
