using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class AppNavigationServiceTests
{
    [Fact]
    public void NavigateTo_ActualizaRutaActual()
    {
        var service = new AppNavigationService();

        service.NavigateTo(AppRoute.Itemizado);

        Assert.NotNull(service.Current);
        Assert.Equal(AppRoute.Itemizado, service.CurrentRoute);
        Assert.Equal(NavigationPage.Itemizado, service.CurrentPage);
        Assert.Equal("Itemizado", service.CurrentKey);
    }

    [Fact]
    public void GoBack_RestauraRutaAnterior()
    {
        var service = new AppNavigationService();

        service.NavigateTo(AppRoute.Home, addToHistory: false);
        service.NavigateTo(AppRoute.Itemizado);
        service.NavigateTo(AppRoute.Cubicacion);

        service.GoBack();

        Assert.Equal(AppRoute.Itemizado, service.CurrentRoute);
    }

    [Fact]
    public void NavigateTo_MismaEntrada_NoDuplicaHistorial()
    {
        var service = new AppNavigationService();

        service.NavigateTo(AppRoute.Home, addToHistory: false);
        service.NavigateTo(AppRoute.Itemizado);
        service.NavigateTo(AppRoute.Itemizado);

        service.GoBack();

        Assert.Equal(AppRoute.Home, service.CurrentRoute);
    }
}
