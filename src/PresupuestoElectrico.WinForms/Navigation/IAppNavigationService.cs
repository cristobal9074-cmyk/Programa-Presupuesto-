namespace PresupuestoElectrico;

public interface IAppNavigationService
{
    NavigationEntry? Current { get; }
    AppRoute CurrentRoute { get; }
    NavigationPage CurrentPage { get; }
    string CurrentKey { get; }
    bool CanGoBack { get; }
    bool CanNavigate(AppRoute route);
    event EventHandler<NavigationChangedEventArgs>? Navigated;
    void NavigateTo(AppRoute route, NavigationContext? context = null, bool addToHistory = true);
    void GoBack();
    void GoHome();
    void Navigate(NavigationPage page);
    void Navigate(string pageKey);
}
