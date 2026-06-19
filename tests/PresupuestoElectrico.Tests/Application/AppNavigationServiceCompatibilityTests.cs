using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class AppNavigationServiceCompatibilityTests
{
    [Fact]
    public void Navigate_StringRouteDesconocida_ConservaPaginaActual()
    {
        var service = new AppNavigationService();
        service.NavigateTo(AppRoute.Home, addToHistory: false);

        service.Navigate("Calculadora");

        Assert.Equal(AppRoute.Home, service.CurrentRoute);
        Assert.Equal(NavigationPage.Inicio, service.CurrentPage);
    }

    [Fact]
    public void Navigate_StringRouteDesconocida_NoVaADashboard()
    {
        var service = new AppNavigationService();
        service.NavigateTo(AppRoute.Buscador, addToHistory: false);

        service.Navigate("Varianza");

        Assert.Equal(AppRoute.Buscador, service.CurrentRoute);
        Assert.Equal(NavigationPage.Buscador, service.CurrentPage);
    }

    [Fact]
    public void Navigate_StringRouteConocida_NavegaATarget()
    {
        var service = new AppNavigationService();

        service.Navigate("Itemizado");

        Assert.Equal(AppRoute.Itemizado, service.CurrentRoute);
        Assert.Equal(NavigationPage.Itemizado, service.CurrentPage);
    }

    [Fact]
    public void Navigate_EnumNavegaDirecto()
    {
        var service = new AppNavigationService();

        service.Navigate(NavigationPage.Exportar);

        Assert.Equal(AppRoute.Exportar, service.CurrentRoute);
        Assert.Equal(NavigationPage.Exportar, service.CurrentPage);
    }
}
