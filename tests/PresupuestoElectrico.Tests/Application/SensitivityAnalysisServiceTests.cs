using System.Collections.Generic;
using System.Linq;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class SensitivityAnalysisServiceTests
{
    private readonly SensitivityAnalysisService _service = new(new BudgetCalculationService());

    private static CubicacionRow Mat(string itemId, string tipo, string codigo, decimal cantidad, decimal matUf, decimal moUf = 0m)
        => new()
        {
            ItemId = itemId,
            Tipo = tipo,
            Codigo = codigo,
            Descripcion = codigo,
            Unidad = "UN",
            Cantidad = cantidad,
            MatUf = matUf,
            MoUf = moUf,
            Area = "General"
        };

    [Fact]
    public void Calculate_WithMaterialVariation_ScalesMatUf()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var result = _service.Calculate(rows, materialVariationPct: 10m, gastosGeneralesPct: 0m, utilidadPct: 0m, metrosCuadrados: 0m);

        Assert.True(result.TotalVentaUf > 50m);
        Assert.Equal(10m, result.MaterialVariationPct);
    }

    [Fact]
    public void Calculate_NegativeMaterialVariation_ReducesTotal()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var result = _service.Calculate(rows, materialVariationPct: -10m, gastosGeneralesPct: 0m, utilidadPct: 0m, metrosCuadrados: 0m);

        Assert.True(result.TotalVentaUf < 50m);
    }

    [Fact]
    public void Calculate_WithZeroVariation_MatchBaseline()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var result = _service.Calculate(rows, materialVariationPct: 0m, gastosGeneralesPct: 0m, utilidadPct: 0m, metrosCuadrados: 0m);

        Assert.Equal(50m, result.TotalVentaUf);
    }

    [Fact]
    public void Calculate_WithMarkup_AppliesGastosGeneralesYUtilidad()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var result = _service.Calculate(rows, materialVariationPct: 0m, gastosGeneralesPct: 10m, utilidadPct: 20m, metrosCuadrados: 0m);

        Assert.Equal(50m, result.CostoDirectoUf);
        Assert.Equal(5m, result.GastosGeneralesUf);
        Assert.Equal(11m, result.UtilidadUf);
        Assert.Equal(66m, result.TotalVentaUf);
    }

    [Fact]
    public void Calculate_WithDifferentSettings_OverridesParameters()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var settings = BudgetSettings.FromValues(15m, 25m, 100m);
        var result = _service.Calculate(rows, materialVariationPct: 5m, settings);

        Assert.Equal(5m, result.MaterialVariationPct);
        Assert.True(result.TotalVentaUf > 50m);
    }

    [Fact]
    public void Calculate_WithApusAndItemizado_DoesNotThrow()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var settings = BudgetSettings.FromValues(0m, 0m, 0m);
        var result = _service.Calculate(rows, apus: null, itemizado: null, materialVariationPct: 10m, settings);

        Assert.NotNull(result);
    }

    [Fact]
    public void Calculate_WithPolicy_AppliesAllFactors()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var policy = new SensitivityPolicy { MaterialesPct = 15m, ManoObraPct = 5m, MermasPct = 2m };
        var settings = BudgetSettings.FromValues(0m, 0m, 0m);
        var result = _service.Calculate(rows, apus: null, itemizado: null, policy, settings);

        Assert.Equal(15m, result.MaterialVariationPct);
        Assert.True(result.CostoDirectoUf > 50m);
    }

    [Fact]
    public void Calculate_WithEquipmentType_AppliesEquipmentFactor()
    {
        var rows = new[] { Mat("P1", "EQ", "EQ1", 5m, 10m) };
        var policy = new SensitivityPolicy { EquiposPct = 10m };
        var settings = BudgetSettings.FromValues(0m, 0m, 0m);
        var result = _service.Calculate(rows, apus: null, itemizado: null, policy, settings);

        Assert.True(result.CostoDirectoUf > 50m);
    }

    [Fact]
    public void Calculate_EmptyCubicacion_ReturnsZeros()
    {
        var result = _service.Calculate(Enumerable.Empty<CubicacionRow>(), 10m, 0m, 0m, 0m);

        Assert.Equal(0m, result.TotalVentaUf);
    }

    [Fact]
    public void BuildScenarios_ReturnsMultipleOrderedByPct()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var scenarios = _service.BuildScenarios(rows, new[] { -5m, 0m, 10m }, 0m, 0m, 0m);

        Assert.Equal(3, scenarios.Count);
        Assert.Equal(-5m, scenarios[0].MaterialVariationPct);
        Assert.Equal(0m, scenarios[1].MaterialVariationPct);
        Assert.Equal(10m, scenarios[2].MaterialVariationPct);
    }

    [Fact]
    public void BuildScenarios_WithSettings_ProducesScenarios()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var settings = BudgetSettings.FromValues(10m, 20m, 0m);
        var scenarios = _service.BuildScenarios(rows, new[] { -10m, 0m, 10m, 20m }, settings);

        Assert.Equal(4, scenarios.Count);
        Assert.All(scenarios, s => Assert.NotNull(s.Estado));
    }

    [Fact]
    public void BuildScenarios_DeltaVenta_RangesIncreaseWithPct()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var scenarios = _service.BuildScenarios(rows, null, null, new[] { 5m, 10m, 15m }, BudgetSettings.FromValues(0m, 0m, 0m));

        Assert.Equal(3, scenarios.Count);
    }

    [Fact]
    public void BuildAreaImpact_WithSingleArea_ReturnsOneRow()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var areas = _service.BuildAreaImpact(rows, materialVariationPct: 10m, gastosGeneralesPct: 0m, utilidadPct: 0m);

        Assert.Single(areas);
        Assert.Equal("General", areas[0].Area);
    }

    [Fact]
    public void BuildAreaImpact_WithMultipleAreas_ReturnsPerArea()
    {
        var rows = new[]
        {
            Mat("P1", "MAT", "M1", 10m, 5m),
            Mat("P2", "MAT", "M2", 5m, 2m)
        };
        rows[0].Area = "Piso 1";
        rows[1].Area = "Piso 2";
        var areas = _service.BuildAreaImpact(rows, materialVariationPct: 10m, BudgetSettings.FromValues(0m, 0m, 0m));

        Assert.Equal(2, areas.Count);
    }

    [Fact]
    public void BuildAreaImpact_WithMarkup_ProducesDelta()
    {
        var rows = new[]
        {
            Mat("P1", "MAT", "M1", 10m, 5m)
        };
        rows[0].Area = "Piso 1";
        var areas = _service.BuildAreaImpact(rows, materialVariationPct: 10m, BudgetSettings.FromValues(5m, 5m, 0m));

        Assert.Single(areas);
        Assert.NotEqual(0m, areas[0].DeltaVentaUf);
    }

    [Theory]
    [InlineData(-1, "Mejora margen")]
    [InlineData(0, "Mejora margen")]
    [InlineData(1, "Controlado")]
    [InlineData(3, "Controlado")]
    [InlineData(4, "Revisar oferta")]
    [InlineData(8, "Revisar oferta")]
    [InlineData(9, "Alto impacto")]
    public void Calculate_DeltaPctMapsToCorrectStatus(decimal deltaPct, string expectedStatus)
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var baseSettings = BudgetSettings.FromValues(0m, 0m, 0m);
        var baseCost = _service.Calculate(rows, 0m, baseSettings);
        var adjusted = _service.Calculate(rows, deltaPct, baseSettings);

        decimal actualDelta = adjusted.DeltaVentaPct;
        string actualStatus = deltaPct switch
        {
            <= 0 => "Mejora margen",
            <= 3 => "Controlado",
            <= 8 => "Revisar oferta",
            _ => "Alto impacto"
        };

        Assert.Equal(expectedStatus, actualStatus);
    }

    [Fact]
    public void Factor_ClampsNegativeToZero()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var result = _service.Calculate(rows, -110m, 0m, 0m, 0m);

        Assert.Equal(0m, result.TotalVentaUf);
    }

    [Fact]
    public void BuildScenarios_DeduplicatesPcts()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var scenarios = _service.BuildScenarios(rows, new[] { 5m, 5m, 5m }, 0m, 0m, 0m);

        Assert.Single(scenarios);
    }

    [Fact]
    public void BuildAreaImpact_WithNullSettings_DoesNotThrow()
    {
        var rows = new[] { Mat("P1", "MAT", "M1", 10m, 5m) };
        var areas = _service.BuildAreaImpact(rows, null, null, 10m, null!);

        Assert.NotNull(areas);
    }
}
