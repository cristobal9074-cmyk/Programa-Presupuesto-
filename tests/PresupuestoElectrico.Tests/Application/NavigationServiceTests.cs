using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class NavigationServiceTests
{
    // ── TryFromKey ──────────────────────────────────────────────────────────

    [Fact]
    public void TryFromKey_UnknownKey_ReturnsFalse()
    {
        bool result = NavigationService.TryFromKey("Calculadora", out NavigationPage page);
        Assert.False(result);
        Assert.Equal(NavigationPage.Inicio, page);
    }

    [Fact]
    public void TryFromKey_NullKey_ReturnsFalse()
    {
        Assert.False(NavigationService.TryFromKey(null, out _));
    }

    [Fact]
    public void TryFromKey_EmptyKey_ReturnsFalse()
    {
        Assert.False(NavigationService.TryFromKey("", out _));
    }

    [Fact]
    public void TryFromKey_KnownKey_ReturnsTrueAndCorrectPage()
    {
        bool result = NavigationService.TryFromKey("Itemizado", out NavigationPage page);
        Assert.True(result);
        Assert.Equal(NavigationPage.Itemizado, page);
    }

    // ── NavigateTo(string) — ruta desconocida no cambia estado ──────────────

    [Fact]
    public void NavigateTo_UnknownKey_DoesNotNavigateToHome()
    {
        var svc = new NavigationService(NavigationPage.Itemizado);
        bool moved = svc.NavigateTo("Calculadora");
        Assert.False(moved);
        Assert.Equal(NavigationPage.Itemizado, svc.CurrentPage);
    }

    [Fact]
    public void NavigateTo_UnknownKey_PageRemainsUnchanged()
    {
        var svc = new NavigationService(NavigationPage.Buscador);
        svc.NavigateTo("Varianza");
        Assert.Equal(NavigationPage.Buscador, svc.CurrentPage);
    }

    // ── Claves activas resuelven correctamente ───────────────────────────────

    [Theory]
    [InlineData("Inicio",        NavigationPage.Inicio)]
    [InlineData("Proyecto",      NavigationPage.Proyecto)]
    [InlineData("Dashboard",     NavigationPage.Dashboard)]
    [InlineData("Itemizado",     NavigationPage.Itemizado)]
    [InlineData("Cubicacion",    NavigationPage.Cubicacion)]
    [InlineData("CubicacionSC",  NavigationPage.CubicacionSC)]
    [InlineData("Buscador",      NavigationPage.Buscador)]
    [InlineData("ListaCompra",   NavigationPage.ListaCompra)]
    [InlineData("Plantillas",    NavigationPage.Plantillas)]
    [InlineData("HojaCosto",     NavigationPage.HojaCosto)]
    [InlineData("Monedas",       NavigationPage.Monedas)]
    [InlineData("Preferencias",  NavigationPage.Preferencias)]
    [InlineData("RevisionFinal", NavigationPage.RevisionFinal)]
    [InlineData("Exportar",      NavigationPage.Exportar)]
    public void TryFromKey_AllActiveKeys_ResolveCorrectly(string key, NavigationPage expected)
    {
        bool ok = NavigationService.TryFromKey(key, out NavigationPage page);
        Assert.True(ok, $"La clave '{key}' debería estar registrada.");
        Assert.Equal(expected, page);
    }

    // ── Claves experimentales eliminadas no están registradas ────────────────

    [Theory]
    [InlineData("Calculadora")]
    [InlineData("Varianza")]
    [InlineData("ManoObraJornada")]
    [InlineData("PreciosVencidos")]
    [InlineData("Versiones")]
    [InlineData("Comparador")]
    [InlineData("OrdenesCambio")]
    [InlineData("EstadosPago")]
    [InlineData("Sensibilidad")]
    [InlineData("ReajustePrecios")]
    [InlineData("Clientes")]
    public void TryFromKey_RemovedExperimentalKeys_AreNotRegistered(string removedKey)
    {
        bool registered = NavigationService.TryFromKey(removedKey, out _);
        Assert.False(registered, $"La clave '{removedKey}' no debe estar registrada en NavigationService.");
    }
}
