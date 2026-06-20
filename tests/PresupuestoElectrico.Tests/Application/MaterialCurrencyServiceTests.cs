using System;
using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class MaterialCurrencyServiceTests
{
    // ── ConvertUfToProjectCurrency ────────────────────────────────────────────

    [Fact]
    public void ConvertUfToProjectCurrency_MondedaUF_ReturnsSameValue()
    {
        decimal result = MaterialCurrencyService.ConvertUfToProjectCurrency(10m, "UF", 36000m);
        Assert.Equal(10m, result);
    }

    [Fact]
    public void ConvertUfToProjectCurrency_MonedaCLP_MultipliesByValorUf()
    {
        decimal result = MaterialCurrencyService.ConvertUfToProjectCurrency(2m, "CLP", 36000m);
        Assert.Equal(72000m, result);
    }

    [Fact]
    public void ConvertUfToProjectCurrency_ValorUfCero_ReturnsSameValue()
    {
        decimal result = MaterialCurrencyService.ConvertUfToProjectCurrency(5m, "CLP", 0m);
        Assert.Equal(5m, result);
    }

    // ── ConvertProjectCurrencyToUf ────────────────────────────────────────────

    [Fact]
    public void ConvertProjectCurrencyToUf_MonedaUF_ReturnsSameValue()
    {
        decimal result = MaterialCurrencyService.ConvertProjectCurrencyToUf(10m, "UF", 36000m);
        Assert.Equal(10m, result);
    }

    [Fact]
    public void ConvertProjectCurrencyToUf_MonedaCLP_DividesByValorUf()
    {
        decimal result = MaterialCurrencyService.ConvertProjectCurrencyToUf(72000m, "CLP", 36000m);
        Assert.Equal(2m, result);
    }

    [Fact]
    public void ConvertProjectCurrencyToUf_ValueZero_ReturnsZero()
    {
        decimal result = MaterialCurrencyService.ConvertProjectCurrencyToUf(0m, "CLP", 36000m);
        Assert.Equal(0m, result);
    }

    [Fact]
    public void ConvertProjectCurrencyToUf_ValorUfCero_ReturnsSameValue()
    {
        decimal result = MaterialCurrencyService.ConvertProjectCurrencyToUf(72000m, "CLP", 0m);
        Assert.Equal(72000m, result);
    }

    // ── ConvertAllMaterialsClpToUf ────────────────────────────────────────────

    [Fact]
    public void ConvertAllMaterialsClpToUf_ConvierteYRetornaCuenta()
    {
        var mats = new List<MaterialRow>
        {
            new() { MatUf = 36000m, MoUf = 18000m },
            new() { MatUf = 0m,     MoUf = 0m }
        };

        int count = MaterialCurrencyService.ConvertAllMaterialsClpToUf(mats, 36000m);

        Assert.Equal(1, count);
        Assert.Equal(1m, mats[0].MatUf);
        Assert.Equal(0.5m, mats[0].MoUf);
    }

    [Fact]
    public void ConvertAllMaterialsClpToUf_ValorUfCero_NoConvierte()
    {
        var mats = new List<MaterialRow>
        {
            new() { MatUf = 36000m, MoUf = 0m }
        };

        int count = MaterialCurrencyService.ConvertAllMaterialsClpToUf(mats, 0m);

        Assert.Equal(0, count);
        Assert.Equal(36000m, mats[0].MatUf);
    }

    [Fact]
    public void ConvertAllMaterialsClpToUf_ListaVacia_RetornaCero()
    {
        int count = MaterialCurrencyService.ConvertAllMaterialsClpToUf(new List<MaterialRow>(), 36000m);
        Assert.Equal(0, count);
    }
}
