using System.Collections.Generic;

namespace PresupuestoElectrico;

internal sealed class AppNavigationService : IAppNavigationService
{
    private readonly IReadOnlyDictionary<AppRoute, NavigationEntry> _entries;
    private readonly Stack<NavigationEntry> _history = new();

    public event EventHandler<NavigationChangedEventArgs>? Navigated;

    public NavigationEntry? Current { get; private set; }

    public AppRoute CurrentRoute => Current?.Route ?? AppRoute.Inicio;

    public bool CanGoBack => _history.Count > 0;

    internal AppNavigationService()
    {
        _entries = BuildEntries();
        Current = ResolveEntry(AppRoute.Inicio);
    }

    public void NavigateTo(AppRoute route, NavigationContext? context = null, bool addToHistory = true)
    {
        var next = ResolveEntry(route);
        if (Current is not null
            && Current.Route == next.Route
            && Equals(Current.Context, context))
        {
            return;
        }

        var previous = Current;
        if (addToHistory && previous is not null)
        {
            _history.Push(previous);
        }

        Current = next with { Context = context };
        Navigated?.Invoke(this, new NavigationChangedEventArgs(Current, previous));
    }

    public void GoBack()
    {
        if (_history.Count == 0)
        {
            return;
        }

        var previous = Current;
        Current = _history.Pop();
        Navigated?.Invoke(this, new NavigationChangedEventArgs(Current!, previous));
    }

    public void GoHome() => NavigateTo(AppRoute.Inicio);

    public bool CanNavigate(AppRoute route) => _entries.ContainsKey(route);

    public void Navigate(NavigationPage page) => NavigateTo(AppRouteMapper.FromNavigationPage(page));

    public void Navigate(string pageKey)
    {
        if (NavigationService.TryFromKey(pageKey, out var page))
        {
            Navigate(page);
            return;
        }

        if (Enum.TryParse<AppRoute>(pageKey, true, out var route))
        {
            NavigateTo(route);
        }
    }

    public NavigationPage CurrentPage => Current is null
        ? NavigationPage.Inicio
        : Current.Page;

    public string CurrentKey => Current is null
        ? NavigationService.ToKey(NavigationPage.Inicio)
        : Current.Key;

    private NavigationEntry ResolveEntry(AppRoute route)
        => _entries.TryGetValue(route, out var entry) ? entry : _entries[AppRoute.Inicio];

    private static IReadOnlyDictionary<AppRoute, NavigationEntry> BuildEntries()
    {
        var entries = new Dictionary<AppRoute, NavigationEntry>();

        foreach (AppRoute route in Enum.GetValues(typeof(AppRoute)))
        {
            var page = AppRouteMapper.ToNavigationPage(route);
            entries[route] = new NavigationEntry(
                route,
                page,
                NavigationService.ToKey(page),
                NavigationService.Title(page));
        }

        return entries;
    }
}
