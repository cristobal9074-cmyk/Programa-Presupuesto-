using System;
using System.Collections.Generic;
using System.Linq;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class CubicacionCompositionServiceTests
{
    private readonly CubicacionCompositionService _service = new();

    private static ProjectFileData ProjectWithLegacyRow()
    {
        var row = new CubicacionRow
        {
            Id = "R1",
            ItemId = "P1",
            Codigo = "CABLE2.5",
            Descripcion = "Cable 2,5 mm",
            Unidad = "ML",
            Cantidad = 15m,
            MatUf = 0.08m,
            MoUf = 0.02m,
            QtyExpressions = new[] { "10", "5" }
        };

        return new ProjectFileData
        {
            Cubicacion = new List<CubicacionRow> { row },
            Zonas = new List<ZonaProyecto>
            {
                new() { Id = "Z1", Nombre = "Piso 1", Orden = 0, Activa = true },
                new() { Id = "Z2", Nombre = "Piso 2", Orden = 1, Activa = true }
            }
        };
    }

    [Fact]
    public void EnsureProject_DecomposesLegacyCubicacionIntoLayers()
    {
        var data = ProjectWithLegacyRow();

        _service.EnsureProject(data);

        Assert.Single(data.CubicacionRecursos);
        Assert.Equal("CABLE2.5", data.CubicacionRecursos[0].Codigo);
        Assert.Single(data.CubicacionValorizaciones);
        Assert.Equal(0.08m, data.CubicacionValorizaciones[0].MatUf);
        Assert.Equal(2, data.CubicacionZonaCantidades.Count);
        Assert.Equal(15m, data.Cubicacion[0].Cantidad);
    }

    [Fact]
    public void SyncLegacyFromNormalized_RebuildsQtyExpressionsFromZonas()
    {
        var data = ProjectWithLegacyRow();
        _service.EnsureProject(data);

        data.CubicacionZonaCantidades.Clear();
        data.CubicacionZonaCantidades.Add(new CubicacionZonaCantidadRow
        {
            RecursoId = "R1",
            ItemId = "P1",
            ZonaOffset = 0,
            Cantidad = 7m,
            Expresion = "7"
        });

        _service.SyncLegacyFromNormalized(data);

        Assert.Equal(7m, data.Cubicacion[0].Cantidad);
        Assert.Equal("7", data.Cubicacion[0].QtyExpressions[0]);
    }

    [Fact]
    public void ApplyMaterial_WithFrozenPrices_StoresSnapshot()
    {
        var data = ProjectWithLegacyRow();
        _service.EnsureProject(data);
        data.Proyecto.PreciosCongelados = true;
        data.Proyecto.FechaCongelamientoPrecios = new DateTime(2026, 1, 15);
        data.Proyecto.ValorUfClpCongelado = 39000m;

        var row = data.Cubicacion[0];
        var material = new MaterialRow
        {
            Codigo = "CABLE2.5",
            Descripcion = "Cable congelado",
            Unidad = "ML",
            MatUf = 0.12m,
            MoUf = 0.03m,
            PrecioCongelado = new PrecioCongeladoRow { MatUf = 0.09m, MoUf = 0.01m, FechaPrecio = new DateTime(2026, 1, 10) }
        };

        _service.ApplyMaterial(data, row, material);

        var valorizacion = data.CubicacionValorizaciones.Single(v => v.RecursoId == "R1");
        Assert.Equal(0.09m, valorizacion.MatUf);
        Assert.Equal("Precio congelado", valorizacion.FuentePrecio);
        Assert.NotNull(valorizacion.PrecioSnapshot);
        Assert.Equal(0.09m, row.MatUf);
    }

    [Fact]
    public void ApplyMedicionesToPartida_UpdatesZonaCantidades()
    {
        var data = ProjectWithLegacyRow();
        _service.EnsureProject(data);

        var mediciones = new List<MeasurementLineRow>
        {
            new()
            {
                ItemId = "P1",
                RecursoId = "R1",
                ZonaOffset = 0,
                Longitud = 4m,
                Unidades = 2m
            },
            new()
            {
                ItemId = "P1",
                RecursoId = "R1",
                ZonaOffset = 1,
                Longitud = 3m
            }
        };

        _service.ApplyMedicionesToPartida(data, "P1", mediciones);

        Assert.Equal(8m, data.CubicacionZonaCantidades.First(z => z.ZonaOffset == 0).Cantidad);
        Assert.Equal(3m, data.CubicacionZonaCantidades.First(z => z.ZonaOffset == 1).Cantidad);
        Assert.Equal(11m, data.Cubicacion[0].Cantidad);
    }

    [Fact]
    public void EnsurePartidaApuLinks_CreatesPrincipalLink()
    {
        var data = new ProjectFileData
        {
            Itemizado = new List<ItemizadoRow> { new() { Id = "P1", Item = "1", Descripcion = "Partida" } },
            Apus = new List<ApuRow> { new() { Id = "A1", ItemId = "P1", Descripcion = "APU P1" } }
        };

        _service.EnsurePartidaApuLinks(data);

        var link = Assert.Single(data.PartidaApuVinculos);
        Assert.Equal("P1", link.ItemId);
        Assert.Equal("A1", link.ApuId);
        Assert.Equal("Principal", link.Modo);
    }
}
