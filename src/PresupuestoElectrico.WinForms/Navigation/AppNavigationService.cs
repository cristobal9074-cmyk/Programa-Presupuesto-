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
        // Current starts null so que la primera llamada Navigate(Inicio) dispare Navigated
        // y WorkspaceNavigationCoordinator renderice la página inicial.
        // CurrentPage/CurrentKey/CurrentRoute son null-safe y devuelven Inicio por defecto.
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

    public void GoHome()
    {
        var previous = Current;
        if (previous is not null
            && previous.Route == AppRoute.Inicio
            && previous.Context is null
            && _history.Count == 0)
        {
            return;
        }

        _history.Clear();
        Current = ResolveEntry(AppRoute.Inicio);
        Navigated?.Invoke(this, new NavigationChangedEventArgs(Current, previous));
    }

    public bool CanNavigate(AppRoute route) => _entries.ContainsKey(route);

    public void Navigate(NavigationPage page) => NavigateTo(AppRouteMapper.FromNavigationPage(page));

    public NavigationPage CurrentPage => Current is null
        ? NavigationPage.Inicio
        : Current.Page;

    public string CurrentKey => Current is null
        ? NavigationPageCatalog.ToKey(NavigationPage.Inicio)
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
                NavigationPageCatalog.ToKey(page),
                NavigationPageCatalog.Title(page));
        }

        return entries;
    }
}
