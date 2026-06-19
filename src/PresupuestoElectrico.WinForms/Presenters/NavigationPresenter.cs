using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed class NavigationChangedEventArgs : EventArgs
{
    public NavigationChangedEventArgs(NavigationPage previousPage, NavigationPage currentPage, string title)
    {
        PreviousPage = previousPage;
        CurrentPage = currentPage;
        Title = title;
        Timestamp = DateTime.Now;
    }

    public NavigationPage PreviousPage { get; }
    public NavigationPage CurrentPage { get; }
    public string Title { get; }
    public DateTime Timestamp { get; }
}

/// <summary>
/// MVP Hist.: Presenter de navegación real. Centraliza normalización,
/// historial, títulos y evento Navigated. MainForm ya no debería manipular
/// currentPage con strings salvo por compatibilidad.
/// </summary>
public sealed class NavigationPresenter
{
    private readonly NavigationService navigationService;
    private readonly Stack<NavigationPage> backStack = new();
    private readonly Stack<NavigationPage> forwardStack = new();

    public event EventHandler<NavigationChangedEventArgs>? Navigated;

    public NavigationPresenter() : this(new NavigationService(NavigationPage.Dashboard))
    {
    }

    public NavigationPresenter(NavigationService navigationService)
    {
        this.navigationService = navigationService;
    }

    public NavigationPage CurrentPage => navigationService.CurrentPage;
    public string CurrentKey => navigationService.CurrentKey;
    public bool CanGoBack => backStack.Count > 0;
    public bool CanGoForward => forwardStack.Count > 0;

    public string GetTitle(string? page)
    {
        if (!NavigationService.TryFromKey(page, out NavigationPage target))
            return page ?? string.Empty;
        return NavigationService.Title(target);
    }

    public string GetTitle(NavigationPage page) => NavigationService.Title(page);

    public bool NavigateTo(string? pageKey)
    {
        if (!NavigationService.TryFromKey(pageKey, out NavigationPage page))
            return false;
        return NavigateTo(page);
    }

    public bool NavigateTo(NavigationPage page)
    {
        var previous = navigationService.CurrentPage;
        if (!navigationService.NavigateTo(page))
            return false;

        backStack.Push(previous);
        forwardStack.Clear();
        Navigated?.Invoke(this, new NavigationChangedEventArgs(previous, navigationService.CurrentPage, GetTitle(navigationService.CurrentPage)));
        return true;
    }

    public NavigationPage GoBack()
    {
        if (!CanGoBack) return navigationService.CurrentPage;
        var previous = navigationService.CurrentPage;
        var target = backStack.Pop();
        forwardStack.Push(previous);
        navigationService.NavigateTo(target);
        Navigated?.Invoke(this, new NavigationChangedEventArgs(previous, target, GetTitle(target)));
        return target;
    }

    public NavigationPage GoForward()
    {
        if (!CanGoForward) return navigationService.CurrentPage;
        var previous = navigationService.CurrentPage;
        var target = forwardStack.Pop();
        backStack.Push(previous);
        navigationService.NavigateTo(target);
        Navigated?.Invoke(this, new NavigationChangedEventArgs(previous, target, GetTitle(target)));
        return target;
    }
}
