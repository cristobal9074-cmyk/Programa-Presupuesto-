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
            .Register(NavigationPage.Monedas, ShowMonedas)
            .Register(NavigationPage.RevisionFinal, ShowRevisionFinal)
            .Register(NavigationPage.ImportacionInteligente, ShowIntelligentExcelImportPreview)
            .Register(NavigationPage.Exportar, ShowExportar)
            .Register(NavigationPage.Preferencias, () => { ShowPreferencesDialog(); ShowDashboard(); })
            .Register(NavigationPage.Mediciones, () => { ShowMedicionesDialog(); ShowDashboard(); })
            .Register(NavigationPage.ReajustePrecios, ShowReajustePreciosDialog);
    }
}
