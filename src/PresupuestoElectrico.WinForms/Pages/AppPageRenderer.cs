using System;

namespace PresupuestoElectrico;

public interface IAppPageRenderer
{
    NavigationPage Page { get; }
    void Render();
}

public sealed class DelegatePageRenderer : IAppPageRenderer
{
    private readonly Action render;

    public DelegatePageRenderer(NavigationPage page, Action render)
    {
        Page = page;
        this.render = render ?? throw new ArgumentNullException(nameof(render));
    }

    public NavigationPage Page { get; }

    public void Render() => render();
}
