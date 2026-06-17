using System.Collections.Generic;
using System.Linq;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class TechnicalRuleValidationServiceTests
{
    private readonly TechnicalRuleValidationService _service = new();

    private static ItemizadoRow Item(string id, string wbs, string desc, string unidad = "GL")
        => new() { Id = id, Item = wbs, Descripcion = desc, Unidad = unidad, WBSCode = wbs };

    private static CubicacionRow Cub(string itemId, string codigo, string desc)
        => new() { ItemId = itemId, Codigo = codigo, Descripcion = desc, Cantidad = 10m, MatUf = 1m };

    [Fact]
    public void Validate_NullProject_ReturnsEmpty()
    {
        var result = _service.Validate(null!);
        Assert.Empty(result);
    }

    [Fact]
    public void EnsureDefaultRules_AddsTwoDefaults()
    {
        var project = new ProjectInfoRow();
        _service.EnsureDefaultRules(project);
        Assert.Equal(2, project.TechnicalValidationRules.Count);
    }

    [Fact]
    public void EnsureDefaultRules_DoesNotDuplicate()
    {
        var project = new ProjectInfoRow();
        project.TechnicalValidationRules = new List<TechnicalValidationRuleRow> { new() { Nombre = "Custom" } };
        _service.EnsureDefaultRules(project);
        Assert.Single(project.TechnicalValidationRules);
    }

    [Fact]
    public void Validate_CanalizacionInML_NoViolationWhenML()
    {
        var project = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow(),
            Itemizado = new List<ItemizadoRow> { Item("P1", "1.1", "Canalización PVC 20mm", "ML") },
            Cubicacion = new List<CubicacionRow> { Cub("P1", "PVC20", "PVC 20mm") }
        };
        var result = _service.Validate(project);
        Assert.DoesNotContain(result, v => v.RuleName.Contains("Canalización"));
    }

    [Fact]
    public void Validate_CanalizacionInGL_Violation()
    {
        var project = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow(),
            Itemizado = new List<ItemizadoRow> { Item("P1", "1.1", "Canalización PVC 20mm", "GL") },
            Cubicacion = new List<CubicacionRow> { Cub("P1", "PVC20", "PVC 20mm") }
        };
        var result = _service.Validate(project);
        Assert.Contains(result, v => v.RuleName.Contains("Canalización"));
    }

    [Fact]
    public void Validate_DisabledRule_Skipped()
    {
        var project = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow(),
            Itemizado = new List<ItemizadoRow> { Item("P1", "1.1", "Canalización", "GL") },
            Cubicacion = new List<CubicacionRow> { Cub("P1", "PVC20", "PVC 20mm") }
        };
        project.Proyecto.TechnicalValidationRules = new List<TechnicalValidationRuleRow>
        {
            new() { Nombre = "Test", Contiene = "Canalización", UnidadEsperada = "ML", Activa = false }
        };
        var result = _service.Validate(project);
        Assert.Empty(result);
    }

    [Fact]
    public void Validate_MissingMaterial_Violation()
    {
        var project = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow(),
            Itemizado = new List<ItemizadoRow> { Item("P1", "1.1", "Canalización", "ML") },
            Cubicacion = new List<CubicacionRow> { Cub("P1", "OTRO", "Otro material") }
        };
        project.Proyecto.TechnicalValidationRules = new List<TechnicalValidationRuleRow>
        {
            new() { Nombre = "Req PVC", Contiene = "Canalización", CodigoMaterialContiene = "PVC", Activa = true }
        };
        var result = _service.Validate(project);
        Assert.Contains(result, v => v.RuleName == "Req PVC");
    }

    [Fact]
    public void ValidateWbs_Duplicate_FindsViolation()
    {
        var items = new[] { Item("P1", "1.1", "Uno"), Item("P2", "1.1", "Dos") };
        var result = _service.ValidateWbs(items);
        Assert.Single(result);
        Assert.Equal("Error", result[0].Severity);
    }

    [Fact]
    public void ValidateWbs_NoDuplicates_NoViolations()
    {
        var items = new[] { Item("P1", "1.1", "Uno"), Item("P2", "1.2", "Dos") };
        var result = _service.ValidateWbs(items);
        Assert.Empty(result);
    }

    [Fact]
    public void ValidateWbs_SetsHierarchicalLevel()
    {
        var items = new[] { Item("P1", "1.1", "Test") };
        _service.ValidateWbs(items);
        Assert.Equal(2, items[0].NivelJerarquico);
    }
}
