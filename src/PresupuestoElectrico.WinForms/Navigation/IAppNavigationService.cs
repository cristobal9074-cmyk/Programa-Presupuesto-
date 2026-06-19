namespace PresupuestoElectrico;

public interface IAppNavigationService
{
    AppRoute CurrentRoute { get; }
    NavigationPage CurrentPage { get; }
    string CurrentKey { get; }
    event EventHandler<NavigationContext>? Navigated;
    bool CanNavigate(AppRoute route);
    void Navigate(AppRoute route);
    void Navigate(NavigationPage page);
    void Navigate(string pageKey);
}
