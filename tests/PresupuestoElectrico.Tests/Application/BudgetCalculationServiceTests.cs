using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class BudgetCalculationServiceTests
{
    [Fact]
    public void CalculateBudget_ReusesIncrementalPathAfterDirtyItem()
    {
        var service = new BudgetCalculationService();
        var settings = BudgetSettings.FromValues(0m, 0m, 0m);
        var rows = new List<CubicacionRow>
        {
            new() { ItemId = "P1", Codigo = "MAT1", Descripcion = "Material 1", Unidad = "UN", Cantidad = 2m, MatUf = 5m }
        };

        var first = service.CalculateBudget(rows, settings);
        rows[0].Cantidad = 4m;
        service.MarkDirtyItem("P1");
        var second = service.CalculateBudget(rows, settings);

        Assert.Equal(10m, first.CostoDirectoUf);
        Assert.Equal(20m, second.CostoDirectoUf);
    }
}
