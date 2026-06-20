using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class NavigationPageCatalogTests
{
    [Fact]
    public void TryFromKey_UnknownKey_ReturnsFalse()
    {
        bool result = NavigationPageCatalog.TryFromKey("Calculadora", out NavigationPage page);
        Assert.False(result);
        Assert.Equal(NavigationPage.Inicio, page);
    }

    [Fact]
    public void TryFromKey_NullKey_ReturnsFalse()
    {
        Assert.False(NavigationPageCatalog.TryFromKey(null, out _));
    }

    [Fact]
    public void TryFromKey_EmptyKey_ReturnsFalse()
    {
        Assert.False(NavigationPageCatalog.TryFromKey("", out _));
    }

    [Fact]
    public void TryFromKey_KnownKey_ReturnsTrueAndCorrectPage()
    {
        bool result = NavigationPageCatalog.TryFromKey("Itemizado", out NavigationPage page);
        Assert.True(result);
        Assert.Equal(NavigationPage.Itemizado, page);
    }

    [Theory]
    [InlineData("Inicio", NavigationPage.Inicio)]
    [InlineData("Proyecto", NavigationPage.Proyecto)]
    [InlineData("Dashboard", NavigationPage.Dashboard)]
    [InlineData("Itemizado", NavigationPage.Itemizado)]
    [InlineData("Cubicacion", NavigationPage.Cubicacion)]
    [InlineData("CubicacionSC", NavigationPage.CubicacionSC)]
    [InlineData("Buscador", NavigationPage.Buscador)]
    [InlineData("ListaCompra", NavigationPage.ListaCompra)]
    [InlineData("Plantillas", NavigationPage.Plantillas)]
    [InlineData("HojaCosto", NavigationPage.HojaCosto)]
    [InlineData("Monedas", NavigationPage.Monedas)]
    [InlineData("Preferencias", NavigationPage.Preferencias)]
    [InlineData("RevisionFinal", NavigationPage.RevisionFinal)]
    [InlineData("Exportar", NavigationPage.Exportar)]
    [InlineData("Versiones", NavigationPage.Versiones)]
    public void TryFromKey_AllActiveKeys_ResolveCorrectly(string key, NavigationPage expected)
    {
        bool ok = NavigationPageCatalog.TryFromKey(key, out NavigationPage page);
        Assert.True(ok, $"La clave '{key}' deberia estar registrada.");
        Assert.Equal(expected, page);
    }

    [Theory]
    [InlineData("Calculadora")]
    [InlineData("Varianza")]
    [InlineData("ManoObraJornada")]
    [InlineData("PreciosVencidos")]
    [InlineData("Comparador")]
    [InlineData("OrdenesCambio")]
    [InlineData("EstadosPago")]
    [InlineData("Sensibilidad")]
    [InlineData("ReajustePrecios")]
    [InlineData("Clientes")]
    public void TryFromKey_RemovedExperimentalKeys_AreNotRegistered(string removedKey)
    {
        bool registered = NavigationPageCatalog.TryFromKey(removedKey, out _);
        Assert.False(registered, $"La clave '{removedKey}' no debe estar registrada.");
    }

    [Fact]
    public void ToKey_KnownPage_ReturnsStableKey()
    {
        Assert.Equal("Cubicacion", NavigationPageCatalog.ToKey(NavigationPage.Cubicacion));
    }

    [Fact]
    public void Title_KnownPage_ReturnsProfessionalLabel()
    {
        Assert.Equal("Cubicación de partidas", NavigationPageCatalog.Title(NavigationPage.Cubicacion));
    }
}
