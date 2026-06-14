using System;
using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

public sealed class BudgetEngineTests
{
    [Fact]
    public void Calculate_AppliesMarkupAndUfM2Deterministically()
    {
        var engine = new BudgetEngine();
        var rows = new[]
        {
            new CubicacionRow { ItemId = "1", Codigo = "PVC20", Descripcion = "PVC 20", Unidad = "ML", Cantidad = 10m, MatUf = 1m, MoUf = 0.5m }
        };
        var settings = BudgetSettings.FromValues(gastosGeneralesPct: 10m, utilidadPct: 20m, metrosCuadrados: 30m);
        settings.Markup.RiesgoPct = 0m;
        settings.Markup.DescuentoPct = 0m;
        settings.Markup.IncluirIvaEnTotal = false;

        var result = engine.Calculate(rows, settings);

        Assert.Equal(15m, result.CostoDirectoUf);
        Assert.Equal(1.5m, result.GastosGeneralesUf);
        Assert.Equal(16.5m, result.SubtotalUf);
        Assert.Equal(3.3m, result.UtilidadUf);
        Assert.Equal(19.8m, result.TotalVentaUf);
        Assert.Equal(0.66m, result.UfM2);
    }

    [Fact]
    public void CalculateIncremental_ReplacesOnlyDirtyItem_WhenNoCrossDependenciesExist()
    {
        var engine = new BudgetEngine();
        var settings = BudgetSettings.FromValues(0m, 0m, 0m);
        var initialRows = new List<CubicacionRow>
        {
            new() { ItemId = "A", Codigo = "A", Descripcion = "A", Unidad = "UN", Cantidad = 1m, MatUf = 10m },
            new() { ItemId = "B", Codigo = "B", Descripcion = "B", Unidad = "UN", Cantidad = 1m, MatUf = 20m }
        };
        var initial = engine.Calculate(initialRows, settings);

        initialRows[0].Cantidad = 3m;
        engine.MarkDirtyItem("A");
        var incremental = engine.CalculateIncremental(initialRows, settings, null, null, null, initial);
        var full = engine.Calculate(initialRows, settings);

        Assert.Equal(full.CostoDirectoUf, incremental.CostoDirectoUf);
        Assert.Equal(full.TotalVentaUf, incremental.TotalVentaUf);
        Assert.Empty(engine.DirtyItems);
    }
}
