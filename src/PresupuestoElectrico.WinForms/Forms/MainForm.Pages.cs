namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private PageRenderRegistry pageRenderers = PageRenderRegistry.Create();

    private void InitializePageRenderers()
    {
        InitializeWorkspaceNavigation();
        pageRenderers = PageRenderRegistry.Create()
            .Register(NavigationPage.Inicio, ShowProjectCenter)
            .Register(NavigationPage.Preferencias, ShowPreferences);
    }
}
