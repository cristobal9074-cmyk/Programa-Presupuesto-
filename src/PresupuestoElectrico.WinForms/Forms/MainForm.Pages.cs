namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private PageRenderRegistry pageRenderers = PageRenderRegistry.Create();

    private void InitializePageRenderers()
    {
        pageRenderers = PageRenderRegistry.Create()
            .Register(NavigationPage.Inicio, ShowProjectCenter)
            .Register(NavigationPage.Dashboard, ShowDashboard)
            .Register(NavigationPage.Proyecto, ShowProyecto)
            .Register(NavigationPage.Itemizado, ShowItemizado)
            .Register(NavigationPage.Cubicacion, ShowCubicacion)
            .Register(NavigationPage.CubicacionSC, ShowCubicacionSC)
            .Register(NavigationPage.HojaCosto, ShowHojaCosto)
            .Register(NavigationPage.Buscador, ShowBuscador)
            .Register(NavigationPage.ListaCompra, ShowListaCompra)
            .Register(NavigationPage.Plantillas, ShowPlantillas)
            .Register(NavigationPage.Calculadora, ShowCalculadora)
            .Register(NavigationPage.Versiones, ShowVersiones)
            .Register(NavigationPage.Comparador, ShowComparador)
            .Register(NavigationPage.OrdenesCambio, ShowOrdenesCambio)
            .Register(NavigationPage.AnalisisPro, ShowAnalisisPro)
            .Register(NavigationPage.AnalisisLive, ShowAnalisisLiveCharts)
            .Register(NavigationPage.Sensibilidad, ShowSensibilidad)
            .Register(NavigationPage.AuditoriaPrecios, ShowPriceAudit)
            .Register(NavigationPage.Clientes, ShowClientesCrm)
            .Register(NavigationPage.Monedas, ShowMonedas)
            .Register(NavigationPage.RevisionFinal, ShowRevisionFinal)
            .Register(NavigationPage.Varianza, ShowVariancePanelPage)
            .Register(NavigationPage.KanbanWorkflow, ShowWorkflowKanban)
            .Register(NavigationPage.TimelinePartidas, ShowPartidaTimeline)
            .Register(NavigationPage.AlertasProactivas, ShowProactiveAlertsConfig)
            .Register(NavigationPage.ImportacionInteligente, ShowIntelligentExcelImportPreview)
            .Register(NavigationPage.ReporteEjecutivo, ShowExecutiveReportPage)
            .Register(NavigationPage.ComparadorVisual, ShowVisualVersionDiff)
            .Register(NavigationPage.ManoObraJornada, ShowLaborByDayPage)
            .Register(NavigationPage.PreciosVencidos, ShowPriceExpiryAlertsPage)
            .Register(NavigationPage.Exportar, ShowExportar)
            .Register(NavigationPage.Preferencias, () => { ShowPreferencesDialog(); ShowDashboard(); })
            .Register(NavigationPage.EstadosPago, ShowEstadosPagoPage)
            .Register(NavigationPage.Mediciones, () => { ShowMedicionesDialog(); ShowDashboard(); })
            .Register(NavigationPage.ReajustePrecios, ShowReajustePreciosDialog);
    }
}
