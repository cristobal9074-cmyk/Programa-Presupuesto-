using System.Collections.Generic;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class AppNavigationServiceTests
{
    [Fact]
    public void Navigate_ByTypedRoute_InvokesUnderlyingPageNavigation()
    {
        var pages = new List<NavigationPage>();
        var service = new AppNavigationService(pages.Add);

        service.Navigate(AppRoute.Itemizado);

        Assert.Equal(new[] { NavigationPage.Itemizado }, pages);
        Assert.Equal(AppRoute.Itemizado, service.CurrentRoute);
        Assert.Equal(NavigationPage.Itemizado, service.CurrentPage);
        Assert.Equal("Itemizado", service.CurrentKey);
    }

    [Fact]
    public void Navigate_ByNavigationPage_MapsToTypedRoute()
    {
        var pages = new List<NavigationPage>();
        var service = new AppNavigationService(pages.Add);

        service.Navigate(NavigationPage.Cubicacion);

        Assert.Single(pages, NavigationPage.Cubicacion);
        Assert.Equal(AppRoute.Cubicacion, service.CurrentRoute);
        Assert.Equal(NavigationPage.Cubicacion, service.CurrentPage);
    }

    [Fact]
    public void Navigate_ByKey_ResolvesKnownKeys()
    {
        var pages = new List<NavigationPage>();
        var service = new AppNavigationService(pages.Add);

        service.Navigate("Preferencias");

        Assert.Single(pages, NavigationPage.Preferencias);
        Assert.Equal(AppRoute.Preferencias, service.CurrentRoute);
        Assert.Equal("Preferencias", service.CurrentKey);
    }
}
