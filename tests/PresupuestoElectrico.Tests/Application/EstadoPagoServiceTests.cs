using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class EstadoPagoServiceTests
{
    private static (ProjectInfoRow Info, List<ItemizadoRow> Items, List<CubicacionRow> Cub) BuildProject()
    {
        var info = new ProjectInfoRow { RetencionPctDefault = 5m };
        var partida = new ItemizadoRow { Id = "it1", Item = "1.1", Descripcion = "Canalización", Unidad = "GL", Cantidad = 1m };
        var titulo = new ItemizadoRow { Id = "t1", Item = "1", Descripcion = "Obra gruesa", EsTitulo = true };
        var cub = new List<CubicacionRow>
        {
            new() { ItemId = "it1", Codigo = "M1", Cantidad = 10m, MatUf = 2m, MoUf = 1m } // 30 UF
        };
        return (info, new List<ItemizadoRow> { titulo, partida }, cub);
    }

    [Fact]
    public void CreateNext_ExcluyeTitulos_YCalculaMontoContrato()
    {
        var (info, items, cub) = BuildProject();
        var service = new EstadoPagoService();

        var ep = service.CreateNext(info, items, cub);

        Assert.Equal(1, ep.Numero);
        Assert.Single(ep.Lineas);
        Assert.Equal(30m, ep.Lineas[0].MontoContratoUf);
        Assert.Equal(5m, ep.RetencionPct);
    }

    [Fact]
    public void AvanceYRetencion_SeCalculanSobreElPeriodo()
    {
        var (info, items, cub) = BuildProject();
        var service = new EstadoPagoService();

        var ep1 = service.CreateNext(info, items, cub);
        ep1.Lineas[0].AvanceActualPct = 40m;
        ep1.Estado = "Aprobado";
        Assert.Empty(service.Validate(ep1, info));
        service.Commit(ep1, info);

        Assert.Equal(12m, ep1.MontoAvancePeriodoUf);   // 30 * 40%
        Assert.Equal(0.6m, ep1.RetencionPeriodoUf);    // 5% de 12
        Assert.Equal(11.4m, ep1.MontoAPagarUf);

        var ep2 = service.CreateNext(info, items, cub);
        Assert.Equal(2, ep2.Numero);
        Assert.Equal(40m, ep2.Lineas[0].AvanceAnteriorPct); // arrastra acumulado

        ep2.Lineas[0].AvanceActualPct = 70m;
        Assert.Equal(9m, ep2.MontoAvancePeriodoUf);    // 30 * 30%
    }

    [Fact]
    public void Validate_RechazaRetrocesoYFueraDeRango()
    {
        var (info, items, cub) = BuildProject();
        var service = new EstadoPagoService();

        var ep = service.CreateNext(info, items, cub);
        ep.Lineas[0].AvanceAnteriorPct = 50m;
        ep.Lineas[0].AvanceActualPct = 30m;
        Assert.Contains(service.Validate(ep, info), e => e.Contains("retroceder"));

        ep.Lineas[0].AvanceActualPct = 130m;
        Assert.Contains(service.Validate(ep, info), e => e.Contains("rango"));
    }

    [Fact]
    public void Resumen_AcumulaSoloEstadosComprometidos()
    {
        var (info, items, cub) = BuildProject();
        var service = new EstadoPagoService();

        var ep1 = service.CreateNext(info, items, cub);
        ep1.Lineas[0].AvanceActualPct = 50m;
        ep1.Estado = "Aprobado";
        service.Commit(ep1, info);

        var borrador = service.CreateNext(info, items, cub);
        borrador.Lineas[0].AvanceActualPct = 90m;
        service.Commit(borrador, info); // queda en Borrador: no debe contar

        var (contrato, acumulado, _, retenido, avancePct) = service.GetResumen(info, items, cub);
        Assert.Equal(30m, contrato);
        Assert.Equal(15m, acumulado);
        Assert.Equal(0.75m, retenido);
        Assert.Equal(50m, avancePct);
    }
}
