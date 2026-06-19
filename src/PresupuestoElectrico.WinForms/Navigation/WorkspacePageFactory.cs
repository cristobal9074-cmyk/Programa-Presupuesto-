using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed class WorkspacePageFactory : IWorkspacePageFactory
{
    private readonly Dictionary<NavigationPage, Func<IWorkspacePage>> _factories = new();

    public void Register(NavigationPage page, Func<IWorkspacePage> factory)
    {
        _factories[page] = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public void RegisterLegacy(NavigationPage page, Action showMethod)
    {
        _factories[page] = () => new LegacyDelegatePage(page, showMethod);
    }

    public bool IsRegistered(NavigationPage page) => _factories.ContainsKey(page);

    public IWorkspacePage Create(NavigationPage page)
    {
        if (_factories.TryGetValue(page, out var factory))
            return factory();

        return _factories.TryGetValue(NavigationPage.Inicio, out var fallback)
            ? fallback()
            : throw new InvalidOperationException($"No hay fábrica registrada para la página {page}");
    }
}
