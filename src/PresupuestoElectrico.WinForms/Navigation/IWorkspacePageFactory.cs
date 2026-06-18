namespace PresupuestoElectrico;

public interface IWorkspacePageFactory
{
    IWorkspacePage Create(NavigationPage page);

    void Register(NavigationPage page, Func<IWorkspacePage> factory);

    void RegisterLegacy(NavigationPage page, Action showMethod);
}
