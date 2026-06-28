using Xunit;

namespace QubiCostElectrical.Tests.Domain;

public class BudgetTotalsCalculatorTests
{
    private static DirectCostResult Direct(
        decimal mat = 0m, decimal mo = 0m, decimal eq = 0m, decimal sc = 0m,
        decimal herr = 0m, decimal transp = 0m, decimal mermas = 0m, decimal oc = 0m)
        => new DirectCostResult
        {
            MaterialesUf = mat,
            ManoObraUf = mo,
            EquiposUf = eq,
            SubcontratosUf = sc,
            HerramientasUf = herr,
            TransporteUf = transp,
            MermasUf = mermas,
            OrdenesCambioUf = oc,
        };

    private static BudgetSettings DefaultSettings(decimal m2 = 0m) => new BudgetSettings
    {
        Markup = new MarkupPolicy(),
        MetrosCuadrados = m2,
    };

    // Test 1: costo directo cero → todos los totales cero
    [Fact]
    public void Build_ZeroCost_AllTotalsZero()
    {
        var result = BudgetTotalsCalculator.Build(Direct(), DefaultSettings());

        Assert.Equal(0m, result.CostoDirectoUf);
        Assert.Equal(0m, result.TotalVentaNetoUf);
        Assert.Equal(0m, result.TotalVentaUf);
        Assert.Equal(0m, result.MargenRealPct);
        Assert.Equal(0m, result.UfM2);
    }

    // Test 2: markup por defecto (GG=14%, Utilidad=18% sobre-venta, sin riesgo, sin descuento)
    [Fact]
    public void Build_DefaultMarkup_CascadeCorrect()
    {
        var direct = Direct(mat: 100m);
        var result = BudgetTotalsCalculator.Build(direct, DefaultSettings());

        // subtotal = 114; sobre-venta: bruto = 114 / (1 - 0.18) = 114 / 0.82
        decimal expectedBruto = 114m / 0.82m;
        Assert.Equal(100m, result.CostoDirectoUf);
        Assert.Equal(0m, result.RiesgoUf);
        Assert.Equal(100m, result.BaseCostoUf);
        Assert.Equal(14m, result.GastosGeneralesUf);
        Assert.Equal(114m, result.SubtotalUf);
        Assert.Equal(expectedBruto - 114m, result.UtilidadUf);
        Assert.Equal(0m, result.DescuentoUf);
        Assert.Equal(expectedBruto, result.TotalVentaNetoUf);
    }

    // Test 3: riesgo se aplica antes de GG (baseCosto = directo + riesgo)
    [Fact]
    public void Build_WithRiesgo_BaseCostoIncludesRiesgo()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { RiesgoPct = 10m },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(10m, result.RiesgoUf);
        Assert.Equal(110m, result.BaseCostoUf);
    }

    // Test 4: descuento reduce el neto (se aplica sobre bruto = subtotal + utilidad)
    [Fact]
    public void Build_WithDescuento_NetoReduced()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = 0m, UtilidadPct = 0m, DescuentoPct = 10m },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(10m, result.DescuentoUf);
        Assert.Equal(90m, result.TotalVentaNetoUf);
    }

    // Test 5: IncluirIvaEnTotal = false → TotalVentaUf = neto (sin IVA)
    [Fact]
    public void Build_IvaNotIncluded_TotalVentaEqualsNeto()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = 0m, UtilidadPct = 0m, IvaPct = 19m, IncluirIvaEnTotal = false },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(19m, result.IvaUf);
        Assert.Equal(119m, result.TotalVentaConIvaUf);
        Assert.Equal(100m, result.TotalVentaUf);
    }

    // Test 6: IncluirIvaEnTotal = true → TotalVentaUf = neto + IVA
    [Fact]
    public void Build_IvaIncluded_TotalVentaEqualsConIva()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = 0m, UtilidadPct = 0m, IvaPct = 19m, IncluirIvaEnTotal = true },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(119m, result.TotalVentaUf);
    }

    // Test 7: UF/m² se calcula cuando MetrosCuadrados > 0
    [Fact]
    public void Build_WithM2_UfM2Calculated()
    {
        var direct = Direct(mat: 200m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = 0m, UtilidadPct = 0m, IvaPct = 0m, IncluirIvaEnTotal = false },
            MetrosCuadrados = 100m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(2m, result.UfM2);
    }

    // Test 8: MetrosCuadrados = 0 → UfM2 = 0 (sin división por cero)
    [Fact]
    public void Build_ZeroM2_UfM2IsZero()
    {
        var direct = Direct(mat: 100m);
        var result = BudgetTotalsCalculator.Build(direct, DefaultSettings(m2: 0m));

        Assert.Equal(0m, result.UfM2);
    }

    // Test 9: ClampPct clampea negativos a 0 → porcentajes negativos se ignoran
    [Fact]
    public void Build_NegativeMarkupPct_ClampsToZero()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = -5m, UtilidadPct = -10m },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        Assert.Equal(0m, result.GastosGeneralesUf);
        Assert.Equal(0m, result.UtilidadUf);
        Assert.Equal(100m, result.TotalVentaNetoUf);
    }

    // Test 10: con sobre-venta, MargenRealPct coincide exactamente con UtilidadPct
    [Fact]
    public void Build_MargenRealPct_SobreVentaMatchesUtilidadPct()
    {
        var direct = Direct(mat: 100m);
        var settings = new BudgetSettings
        {
            Markup = new MarkupPolicy { GastosGeneralesPct = 0m, UtilidadPct = 25m, MarkupMethod = MarkupMethod.SobreVenta, IvaPct = 0m, IncluirIvaEnTotal = false },
            MetrosCuadrados = 0m,
        };

        var result = BudgetTotalsCalculator.Build(direct, settings);

        // sobre-venta: venta = 100/0.75; margen = (venta-100)/venta*100 = 25%
        Assert.Equal(25m, result.MargenRealPct, precision: 4);
    }
}
