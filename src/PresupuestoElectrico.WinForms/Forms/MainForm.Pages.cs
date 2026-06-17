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
            .Register(NavigationPage.Versiones, ShowVersiones)
            .Register(NavigationPage.Comparador, ShowComparador)
            .Register(NavigationPage.AuditoriaPrecios, ShowPriceAudit)
            .Register(new MonedasPage(this, FetchDailyIndicatorsAsync))
            .Register(NavigationPage.RevisionFinal, ShowRevisionFinal)
            .Register(NavigationPage.ImportacionInteligente, ShowIntelligentExcelImportPreview)
            .Register(NavigationPage.Exportar, ShowExportar)
            .Register(NavigationPage.Preferencias, ShowPreferences)
            .Register(NavigationPage.Mediciones, () => { ShowMedicionesDialog(); ShowDashboard(); })
            .Register(NavigationPage.ReajustePrecios, ShowReajustePreciosDialog)
            .Register(NavigationPage.Calculadora, ShowCalculadora)
            .Register(NavigationPage.Varianza, ShowVariancePanelPage)
            .Register(NavigationPage.ManoObraJornada, ShowLaborByDayPage)
            .Register(NavigationPage.PreciosVencidos, ShowPriceExpiryAlertsPage)
            .Register(NavigationPage.EstadosPago, ShowEstadosPagoPage)
            .Register(NavigationPage.OrdenesCambio, ShowOrdenesCambio)
            .Register(NavigationPage.Clientes, ShowClientesCrm);
    }
}
