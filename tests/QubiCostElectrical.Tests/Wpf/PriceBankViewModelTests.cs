using System;
using System.Linq;
using System.Text.RegularExpressions;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Prices;
using QubiCostElectrical.Wpf.Infrastructure;
using Xunit;

namespace QubiCostElectrical.Tests.Wpf;

// Regresión para la Fase 3 del plan de auditoría (~/.claude/plans/glittery-stargazing-hippo.md):
// UpdateSummary() recalculaba proveedores/categorías distintos sobre TODO entries en cada
// llamada, incluso cuando solo cambiaba el filtro (SelectedCategory/Provider/Currency,
// ClearFilters, debounce de búsqueda) y entries no había cambiado. Ahora esos conteos se
// cachean (RecomputeEntryStats) y solo se recalculan en los sitios donde entries realmente
// cambia. Estos tests no dependen de conteos absolutos (el banco de precios es compartido entre
// tests de la misma colección) — verifican la propiedad relativa: filtrar no debe alterar los
// conteos de categorías/proveedores, y agregar una entrada nueva sí debe reflejarse.
[Collection(WpfHostCollectionDefinition.Name)]
public sealed class PriceBankViewModelTests
{
    public PriceBankViewModelTests() => WpfTestHost.EnsureInitialized();

    private static (int categorias, int proveedores) ParseCounts(string summaryText)
    {
        var match = Regex.Match(summaryText, @"(\d+) categorías · (\d+) proveedores");
        Assert.True(match.Success, $"No se pudo parsear SummaryText: '{summaryText}'");
        return (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
    }

    [Fact]
    public void ChangingSelectedCategory_DoesNotChangeCategoryOrProviderCounts()
    {
        var vm = new PriceBankViewModel(WpfAppHost.Current);
        var before = ParseCounts(vm.SummaryText);

        // Elegir cualquier categoría real disponible (o "Todos" de nuevo) — el conteo de
        // categorías/proveedores es sobre TODO el banco, no sobre lo filtrado, así que no debe
        // moverse solo por cambiar el filtro.
        vm.SelectedCategory = vm.CategoryOptions.FirstOrDefault(c => c != "Todos") ?? "Todos";
        var afterCategoryFilter = ParseCounts(vm.SummaryText);

        vm.SelectedCategory = "Todos";
        vm.SelectedProvider = vm.ProviderOptions.FirstOrDefault(p => p != "Todos") ?? "Todos";
        var afterProviderFilter = ParseCounts(vm.SummaryText);

        Assert.Equal(before, afterCategoryFilter);
        Assert.Equal(before, afterProviderFilter);
    }

    [Fact]
    public void CreateNewEntry_IncrementsProviderCategoryCounts_WhenValuesAreUnique()
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string codigo = $"COD-{suffix}";
        string categoria = $"CategoriaNueva-{suffix}";
        string proveedor = $"ProveedorNuevo-{suffix}";

        var vm = new PriceBankViewModel(WpfAppHost.Current);
        var before = ParseCounts(vm.SummaryText);

        vm.NewEntryCommand.Execute(null);
        Assert.NotNull(vm.SelectedEntry);
        vm.SelectedEntry!.Codigo = codigo;
        vm.SelectedEntry.Categoria = categoria;
        vm.SelectedEntry.Proveedor = proveedor;

        // Editar Categoria/Proveedor en la fila (como el usuario haría en la grilla) no
        // recalcula el resumen por sí solo — igual que antes de este cambio, SummaryText se
        // actualiza en los puntos de guardado/creación/borrado/recarga, no en cada tecla de
        // cada celda. Guardar es el punto donde RecomputeEntryStats() debe reflejar los
        // valores finales de la fila.
        vm.SaveSelectedCommand.Execute(null);
        var afterAdd = ParseCounts(vm.SummaryText);
        Assert.Equal(before.categorias + 1, afterAdd.categorias);
        Assert.Equal(before.proveedores + 1, afterAdd.proveedores);
    }
}
