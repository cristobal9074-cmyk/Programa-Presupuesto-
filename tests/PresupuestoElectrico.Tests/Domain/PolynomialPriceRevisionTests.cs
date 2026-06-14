using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

/// <summary>
/// Reajuste polinómico (fórmula K) para obra pública / contratos a largo plazo.
/// </summary>
public sealed class PolynomialPriceRevisionTests
{
    private static PriceRevisionComponent C(decimal peso, decimal baseIdx, decimal actualIdx)
        => new() { Peso = peso, IndiceBase = baseIdx, IndiceActual = actualIdx };

    [Fact]
    public void Compute_InfersFixedPart_AndReadjusts()
    {
        var r = PolynomialPriceRevision.Compute(1000m, new[] { C(0.6m, 100m, 120m) });

        // fija = 1 - 0.6 = 0.4 ; variable = 0.6 * (120/100) = 0.72 ; K = 1.12
        Assert.True(r.Success);
        Assert.Equal(1.12m, r.Coeficiente);
        Assert.Equal(1120m, r.MontoReajustado);
        Assert.Equal(120m, r.Reajuste);
    }

    [Fact]
    public void Compute_ExplicitFixedPart_IsRespected()
    {
        var r = PolynomialPriceRevision.Compute(1000m, new[] { C(0.5m, 100m, 100m) }, parteFija: 0.5m);
        // variable = 0.5 * 1 = 0.5 ; K = 1.0 ; sin reajuste cuando los índices no cambian
        Assert.True(r.Success);
        Assert.Equal(1m, r.Coeficiente);
        Assert.Equal(1000m, r.MontoReajustado);
        Assert.Equal(0m, r.Reajuste);
    }

    [Fact]
    public void Compute_EmptyComponents_Fails()
    {
        var r = PolynomialPriceRevision.Compute(1000m, new List<PriceRevisionComponent>());
        Assert.False(r.Success);
        Assert.Equal(1000m, r.MontoReajustado); // no altera el monto
    }

    [Fact]
    public void Compute_NonPositiveBaseIndex_Fails()
    {
        var r = PolynomialPriceRevision.Compute(1000m, new[] { C(0.6m, 0m, 120m) });
        Assert.False(r.Success);
    }

    [Fact]
    public void Compute_WeightsAboveOne_Fails()
    {
        var r = PolynomialPriceRevision.Compute(1000m, new[] { C(1.5m, 100m, 120m) });
        Assert.False(r.Success);
    }

    [Fact]
    public void IsWellFormed_ValidatesWeightSum()
    {
        Assert.True(PolynomialPriceRevision.IsWellFormed(new[] { C(0.6m, 100m, 120m) }, parteFija: 0.4m));
        Assert.False(PolynomialPriceRevision.IsWellFormed(new[] { C(0.6m, 100m, 120m) }, parteFija: 0.1m));
        Assert.False(PolynomialPriceRevision.IsWellFormed(new List<PriceRevisionComponent>(), parteFija: 1m));
    }
}
