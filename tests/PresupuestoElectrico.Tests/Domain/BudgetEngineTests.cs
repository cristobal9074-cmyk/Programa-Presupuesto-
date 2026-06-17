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

    [Fact]
    public void Calculate_CantidadCeroNoAfectaTotalVenta()
    {
        var engine = new BudgetEngine();
        var rows = new[]
        {
            new CubicacionRow { ItemId = "1", Codigo = "PVC20", Descripcion = "PVC 20", Unidad = "ML", Cantidad = 0m, MatUf = 1m, MoUf = 0.5m }
        };
        var apus = new[]
        {
            new ApuRow { ItemId = "1", Descripcion = "APU P1", Recursos = new List<ApuRecursoRow>
            {
                new() { CodigoMaterial = "PVC20", Descripcion = "PVC 20", PrecioUf = 1m, Rendimiento = 1m, Tipo = ApuTipoRecurso.MAT }
            }}
        };
        var items = new[]
        {
            new ItemizadoRow { Id = "1", Item = "1.1", Descripcion = "Canalización", Cantidad = 0m }
        };
        var settings = BudgetSettings.FromValues(10m, 20m, 0m);
        settings.Markup.RiesgoPct = 0m;
        settings.Markup.DescuentoPct = 0m;
        settings.Markup.IncluirIvaEnTotal = false;
        settings.ApuMode = BudgetApuMode.ApuManda;

        var result = engine.Calculate(rows, settings, apus, items, null);

        Assert.Equal(0m, result.CostoDirectoUf);
        Assert.Equal(0m, result.TotalVentaUf);
        Assert.Equal(2, result.Inconsistencias.Count);
        Assert.Contains("CantidadCero", result.Inconsistencias[0].Tipo);
    }

    [Fact]
    public void Calculate_MarkupPolicyClampsInvalidPercentages()
    {
        var policy = new MarkupPolicy
        {
            GastosGeneralesPct = -80m,
            UtilidadPct = 200m,
            RiesgoPct = -5m,
            DescuentoPct = 150m
        };

        Assert.Equal(0m, policy.SafeGastosGeneralesPct);
        Assert.Equal(100m, policy.SafeUtilidadPct);
        Assert.Equal(0m, policy.SafeRiesgoPct);
        Assert.Equal(100m, policy.SafeDescuentoPct);
        Assert.NotEmpty(policy.Validate());
    }

    [Fact]
    public void Calculate_CeroCubicacionNoActivaApu()
    {
        var engine = new BudgetEngine();
        var rows = new[]
        {
            new CubicacionRow { ItemId = "P1", Codigo = "PVC20", Descripcion = "PVC 20", Unidad = "ML", Cantidad = 0m, MatUf = 1m, MoUf = 0.5m }
        };
        var apus = new[]
        {
            new ApuRow { ItemId = "P1", Descripcion = "APU P1", Recursos = new List<ApuRecursoRow>
            {
                new() { CodigoMaterial = "PVC20", Descripcion = "PVC 20", PrecioUf = 1m, Rendimiento = 1m, Tipo = ApuTipoRecurso.MAT }
            }}
        };
        var items = new[]
        {
            new ItemizadoRow { Id = "P1", Item = "1.1", Descripcion = "Canalización", Cantidad = 0m }
        };
        var settings = BudgetSettings.FromValues(10m, 20m, 0m);
        settings.Markup.RiesgoPct = 0m;
        settings.Markup.DescuentoPct = 0m;
        settings.Markup.IncluirIvaEnTotal = false;
        settings.ApuMode = BudgetApuMode.CubicacionMasApuComplementarios;

        var result = engine.Calculate(rows, settings, apus, items, null);

        Assert.Equal(0m, result.CostoDirectoUf);
        Assert.Equal(0m, result.TotalVentaUf);
    }

    [Fact]
    public void ApuRow_TotalPartidaUf_ZeroWhenCantidadCero()
    {
        var apu = new ApuRow
        {
            CantidadPartida = 0m,
            Recursos = new List<ApuRecursoRow>
            {
                new() { CodigoMaterial = "MAT1", Descripcion = "Material", PrecioUf = 10m, Rendimiento = 1m, Tipo = ApuTipoRecurso.MAT }
            }
        };
        Assert.Equal(0m, apu.TotalPartidaUf);
    }
}
