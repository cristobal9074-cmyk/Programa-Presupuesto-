using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class WorkspaceNavigationCoordinator : IDisposable
{
    private readonly IAppNavigationService _navigation;
    private readonly PageNavigator _navigator;
    private bool _disposed;

    internal WorkspaceNavigationCoordinator(
        IAppNavigationService navigation,
        PageNavigator navigator)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        _navigation.Navigated += HandleNavigated;
    }

    private void HandleNavigated(object? sender, NavigationChangedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _navigator.Navigate(e.Current.Page);

        if (_navigator.ActivePage is INavigationAware aware)
        {
            aware.OnNavigatedTo(e.Current.Context);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _navigation.Navigated -= HandleNavigated;
        _disposed = true;
    }
}

public interface INavigationAware
{
    void OnNavigatedTo(NavigationContext? context);
}
