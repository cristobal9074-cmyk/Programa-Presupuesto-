using System;
using System.IO;
using System.Linq;
using Xunit;

namespace PresupuestoElectrico.Tests.Infrastructure;

public sealed class Bc3ProjectImporterTests
{
    private static string TempPath(string name) => Path.Combine(Path.GetTempPath(), $"bc3_test_{name}_{Guid.NewGuid():N}.bc3");

    [Fact]
    public void Export_ProducesValidHeader()
    {
        var data = new ProjectFileData { Proyecto = new ProjectInfoRow { Nombre = "Test" } };
        string path = TempPath("header");
        try
        {
            Fiebdc3ProjectExchange.Export(data, path);
            string content = File.ReadAllText(path, System.Text.Encoding.Latin1);
            Assert.StartsWith("~V|", content);
            Assert.Contains("FIEBDC-3/2016", content);
            Assert.Contains("PE_RAIZ##", content);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Export_WithItemizados_WritesConcepts()
    {
        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Test" },
            Itemizado = new System.Collections.Generic.List<ItemizadoRow>
            {
                new() { Id = "I1", Item = "1.1", Descripcion = "Canalización", EsTitulo = true },
                new() { Id = "I2", Item = "1.1.1", Descripcion = "PVC 20mm", Unidad = "ML", Cantidad = 100m, EsTitulo = false }
            }
        };
        string path = TempPath("items");
        try
        {
            Fiebdc3ProjectExchange.Export(data, path);
            string content = File.ReadAllText(path, System.Text.Encoding.Latin1);
            Assert.Contains("Canalización", content);
            Assert.Contains("PVC 20mm", content);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_SimpleStructure_ReturnsItems()
    {
        string bc3 = """
            ~V|TestApp|FIEBDC-3/2016|TestProj|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1#||Capítulo 1|0|01012025|0|
            ~C|1.1|ML|Partida 1|150.5|01012025|0|
            ~D|PE_RAIZ##|1#\1\1\|
            ~D|1#|1.1\1\1\|
            ~T|1#|Capítulo uno|
            ~T|1.1|Partida uno descripción|
            """;
        string path = TempPath("simple");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.Equal(2, result.Itemizado.Count);
            Assert.Single(result.Itemizado.Where(i => i.EsTitulo));
            Assert.Single(result.Itemizado.Where(i => !i.EsTitulo));
            Assert.Equal("Capítulo uno", result.Itemizado[0].Descripcion);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_NestedThreeLevels_ReturnsAll()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|Nested|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1#||Nivel 1|0|01012025|0|
            ~C|1.1#||Nivel 2|0|01012025|0|
            ~C|1.1.1|UN|Nivel 3|200|01012025|0|
            ~D|PE_RAIZ##|1#\1\1\|
            ~D|1#|1.1#\1\1\|
            ~D|1.1#|1.1.1\1\1\|
            """;
        string path = TempPath("nested");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.Equal(3, result.Itemizado.Count);
            Assert.Equal(2, result.Itemizado.Count(i => i.EsTitulo));
            Assert.Single(result.Itemizado.Where(i => !i.EsTitulo));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_WithMeasurementLines_ParsesMediciones()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|Meas|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1.1|ML|Canalización|100|01012025|0|
            ~D|PE_RAIZ##|1.1\1\1\|
            ~M|1.1|3|4.5|0.3|0|Sala tableros piso 3|E-03|
            ~M|1.1|1|2|0.15|0|Oficina 5|E-04|
            """;
        string path = TempPath("meas");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.Equal(2, result.Mediciones.Count);
            Assert.All(result.Mediciones, m => Assert.NotEmpty(m.ItemId));
            Assert.Equal(3m, result.Mediciones[0].Unidades);
            Assert.Equal(4.5m, result.Mediciones[0].Longitud);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_WithResources_CreatesCubicacion()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|Res|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1|M2|Partida|50|01012025|0|
            ~C|PVC20|UN|Tubería PVC 20mm|0.35|01012025|1|
            ~D|PE_RAIZ##|1\1\1\|
            ~D|1|PVC20\1\2\|
            """;
        string path = TempPath("resources");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.Single(result.Cubicacion);
            Assert.Equal("PVC20", result.Cubicacion[0].Codigo);
            Assert.Single(result.Materiales);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_EmptyFile_ReturnsEmpty()
    {
        string path = TempPath("empty");
        try
        {
            File.WriteAllText(path, "", System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.Empty(result.Itemizado);
            Assert.NotEmpty(result.Warnings);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_MissingFile_Throws()
    {
        Assert.Throws<ProjectOperationException>(() => Fiebdc3ProjectExchange.Import("no_existe.bc3"));
    }

    [Fact]
    public void Bc3ProjectImporter_ImplementsInterface()
    {
        var importer = new Bc3ProjectImporter();
        Assert.IsAssignableFrom<IProjectImporter>(importer);
    }

    [Fact]
    public void Bc3ProjectImporter_Import_ReturnsProjectFileData()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|Proj|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1|UN|Item|100|01012025|0|
            ~D|PE_RAIZ##|1\1\1\|
            """;
        string path = TempPath("importer");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var importer = new Bc3ProjectImporter();
            var data = importer.Import(path);
            Assert.NotNull(data);
            Assert.Equal("Raíz", data.Proyecto.Nombre);
            Assert.Single(data.Itemizado);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Export_ThenImport_RoundTrip()
    {
        var original = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "RoundTrip" },
            Itemizado = new System.Collections.Generic.List<ItemizadoRow>
            {
                new() { Id = "I1", Item = "1", Descripcion = "Canalización", EsTitulo = true },
                new() { Id = "I2", Item = "1.1", Descripcion = "PVC 20mm", Unidad = "ML", Cantidad = 100m, EsTitulo = false }
            },
            Cubicacion = new System.Collections.Generic.List<CubicacionRow>
            {
                new() { ItemId = "I2", Codigo = "PVC20", Descripcion = "Tubería PVC 20mm", Unidad = "UN", Cantidad = 200m, MatUf = 0.35m }
            },
            Materiales = new System.Collections.Generic.List<MaterialRow>
            {
                new() { Codigo = "PVC20", Descripcion = "Tubería PVC 20mm", Unidad = "UN", MatUf = 0.35m }
            }
        };
        string path = TempPath("roundtrip");
        try
        {
            Fiebdc3ProjectExchange.Export(original, path);
            var importer = new Bc3ProjectImporter();
            var imported = importer.Import(path);
            Assert.Equal("RoundTrip", imported.Proyecto.Nombre);
            Assert.NotEmpty(imported.Itemizado);
            Assert.NotEmpty(imported.Materiales);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_WithType2Labor_SetsMoUf()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|Labor|01012025||ANSI|
            ~C|PE_RAIZ##||Raíz|0|01012025|0|
            ~C|1|UN|Partida|200|01012025|0|
            ~C|MO01|HR|Mano de obra|15|01012025|2|
            ~D|PE_RAIZ##|1\1\1\|
            ~D|1|MO01\1\10\|
            """;
        string path = TempPath("labor");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            var cub = Assert.Single(result.Cubicacion);
            Assert.Equal("MO", cub.Tipo);
            Assert.Equal(0m, cub.MatUf);
            Assert.Equal(15m, cub.MoUf);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Import_NonRootProject_StillWorks()
    {
        string bc3 = """
            ~V|App|FIEBDC-3/2016|NoRoot|01012025||ANSI|
            ~C|1#||Cap|0|01012025|0|
            ~C|1.1|UN|Item|50|01012025|0|
            ~D|1#|1.1\1\1\|
            """;
        string path = TempPath("noroot");
        try
        {
            File.WriteAllText(path, bc3, System.Text.Encoding.Latin1);
            var result = Fiebdc3ProjectExchange.Import(path);
            Assert.NotEmpty(result.Itemizado);
        }
        finally { File.Delete(path); }
    }
}
