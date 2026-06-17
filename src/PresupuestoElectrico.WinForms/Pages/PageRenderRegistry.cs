using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed class PageRenderRegistry
{
    private readonly Dictionary<NavigationPage, IAppPageRenderer> renderers = new();

    public static PageRenderRegistry Create() => new();

    public PageRenderRegistry Register(NavigationPage page, Action render)
    {
        renderers[page] = new DelegatePageRenderer(page, render);
        return this;
    }

    public PageRenderRegistry Register(IAppPageRenderer renderer)
    {
        renderers[renderer.Page] = renderer;
        return this;
    }

    public bool TryRender(NavigationPage page)
    {
        if (!renderers.TryGetValue(page, out var renderer))
            return false;

        renderer.Render();
        return true;
    }

    public void RenderOrDefault(NavigationPage page, NavigationPage fallbackPage = NavigationPage.Dashboard)
    {
        if (TryRender(page))
            return;

        if (!TryRender(fallbackPage))
            throw new InvalidOperationException($"No existe renderer registrado para {page} ni para fallback {fallbackPage}.");
    }
}
