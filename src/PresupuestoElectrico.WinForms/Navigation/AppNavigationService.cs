using System.Collections.Generic;

namespace PresupuestoElectrico;

internal sealed class AppNavigationService : IAppNavigationService
{
    private readonly Action<NavigationPage> _navigate;
    private readonly IReadOnlyDictionary<AppRoute, NavigationEntry> _entries;

    public event EventHandler<NavigationContext>? Navigated;

    public AppRoute CurrentRoute { get; private set; } = AppRoute.Inicio;

    public NavigationPage CurrentPage => ResolveEntry(CurrentRoute).Page;

    public string CurrentKey => ResolveEntry(CurrentRoute).Key;

    internal AppNavigationService(Action<NavigationPage> navigate)
    {
        _navigate = navigate ?? throw new ArgumentNullException(nameof(navigate));
        _entries = BuildEntries();
    }

    public bool CanNavigate(AppRoute route) => _entries.ContainsKey(route);

    public void Navigate(AppRoute route)
    {
        var entry = ResolveEntry(route);
        if (CurrentRoute == entry.Route)
            return;

        var previous = CurrentRoute;
        CurrentRoute = entry.Route;
        _navigate(entry.Page);
        Navigated?.Invoke(this, new NavigationContext(previous, CurrentRoute, entry, DateTimeOffset.UtcNow));
    }

    public void Navigate(NavigationPage page)
    {
        Navigate(ToRoute(page));
    }

    public void Navigate(string pageKey)
    {
        if (NavigationService.TryFromKey(pageKey, out var page))
        {
            Navigate(page);
            return;
        }

        if (Enum.TryParse<AppRoute>(pageKey, true, out var route))
        {
            Navigate(route);
        }
    }

    private NavigationEntry ResolveEntry(AppRoute route)
        => _entries.TryGetValue(route, out var entry) ? entry : _entries[AppRoute.Inicio];

    private static AppRoute ToRoute(NavigationPage page)
        => Enum.TryParse<AppRoute>(page.ToString(), out var route) ? route : AppRoute.Inicio;

    private static IReadOnlyDictionary<AppRoute, NavigationEntry> BuildEntries()
    {
        var entries = new Dictionary<AppRoute, NavigationEntry>();

        foreach (AppRoute route in Enum.GetValues(typeof(AppRoute)))
        {
            if (!Enum.TryParse(route.ToString(), out NavigationPage page))
                page = NavigationPage.Inicio;

            entries[route] = new NavigationEntry(route, page, NavigationService.ToKey(page), NavigationService.Title(page));
        }

        return entries;
    }
}
