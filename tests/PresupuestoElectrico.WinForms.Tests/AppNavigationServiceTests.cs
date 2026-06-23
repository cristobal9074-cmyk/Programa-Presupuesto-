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

    [Fact]
    public void NavigateTo_ConContexto_Tipado_PreservaContextoActual()
    {
        var service = new AppNavigationService();
        var context = new CubicacionNavigationContext("1.2");

        service.NavigateTo(AppRoute.Cubicacion, context);

        Assert.Equal(context, service.Current?.Context);
        Assert.Equal(AppRoute.Cubicacion, service.CurrentRoute);
    }

    [Fact]
    public void GoHome_LimpiaHistorial_YRetornaAlInicio()
    {
        var service = new AppNavigationService();

        service.NavigateTo(AppRoute.Home, addToHistory: false);
        service.NavigateTo(AppRoute.Itemizado);
        service.NavigateTo(AppRoute.Cubicacion);

        service.GoHome();

        Assert.Equal(AppRoute.Inicio, service.CurrentRoute);
        Assert.Equal(NavigationPage.Inicio, service.CurrentPage);
        Assert.False(service.CanGoBack);
    }
}
