using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class NavigationPresenterTests
{
    [Fact]
    public void NavigateTo_UnknownKey_ReturnsFalseAndKeepsCurrentPage()
    {
        var svc = new NavigationService(NavigationPage.Itemizado);
        var presenter = new NavigationPresenter(svc);

        bool moved = presenter.NavigateTo("Calculadora");

        Assert.False(moved);
        Assert.Equal(NavigationPage.Itemizado, presenter.CurrentPage);
    }

    [Fact]
    public void NavigateTo_UnknownKey_DoesNotNavigateToHome()
    {
        var svc = new NavigationService(NavigationPage.Buscador);
        var presenter = new NavigationPresenter(svc);

        presenter.NavigateTo("Varianza");

        Assert.Equal(NavigationPage.Buscador, presenter.CurrentPage);
    }

    [Fact]
    public void NavigateTo_KnownKey_NavigatesToTarget()
    {
        var presenter = new NavigationPresenter(new NavigationService(NavigationPage.Inicio));

        bool moved = presenter.NavigateTo("Itemizado");

        Assert.True(moved);
        Assert.Equal(NavigationPage.Itemizado, presenter.CurrentPage);
    }

    [Fact]
    public void NavigateTo_PageEnum_NavigatesDirectly()
    {
        var presenter = new NavigationPresenter(new NavigationService(NavigationPage.Inicio));

        bool moved = presenter.NavigateTo(NavigationPage.Exportar);

        Assert.True(moved);
        Assert.Equal(NavigationPage.Exportar, presenter.CurrentPage);
    }
}
