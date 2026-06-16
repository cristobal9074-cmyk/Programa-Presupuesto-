using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

public sealed class CubicacionSCEngineTests
{
    private static CubicacionScConfig DefaultConfig() => CubicacionScConfig.Default();

    private static CircuitoSCRow ActiveCircuito(string seccion = "20mm") => new()
    {
        Estado = "Activo",
        TipoTuberia = "PVCLH",
        SeccionTuberia = seccion,
        ConductorDerivacion = "H07V-U",
        SeccionDerivacion = "4mm2",
        ConductorDistribucion = "H07V-U",
        SeccionDistribucion = "1.5mm2",
        DistanciaTablero = 10m,
        LargoCircuito = 20m,
        NumConductores = 3m,
        MermaPct = 0m,
        Cajas100x65 = 1
    };

    [Fact]
    public void Circuito_Disponible_NoAgregaMateriales()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(new CircuitoSCRow { Estado = "Disponible" });

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.Empty(result);
    }

    [Fact]
    public void Circuito_Activo_AgregaTuberiaConductores()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("20mm"));

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.True(result.ContainsKey("TUBERIA PVCLH 20mm"));
        Assert.True(result.ContainsKey("CONDUCTOR H07V-U 4mm2"));
        Assert.True(result.ContainsKey("CONDUCTOR H07V-U 1.5mm2"));
    }

    [Fact]
    public void Circuito_Activo_AgregaTuberiaFlexibleCuandoEstaConfigurada()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("20mm")); // Cajas100x65 = 1 por defecto

        // DefaultConfig tiene 20mm→FLEX 3/4 con 0.5 ML/caja
        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.True(result.ContainsKey("TUBERIA FLEXIBLE 20mm"), "Debe agregar tubería flexible cuando hay mapeo y cajas");
        Assert.Equal(0.5m, result["TUBERIA FLEXIBLE 20mm"].Cantidad);
    }

    [Fact]
    public void Circuito_Activo_SinFlexConfig_NoAgregaFlexible()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("63mm")); // sección sin mapeo en DefaultConfig

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.DoesNotContain(result.Keys, k => k.StartsWith("FLEX"));
    }

    [Fact]
    public void ReservaEquipada_SinArtefactos_AgregaInterruptorDefecto()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(new CircuitoSCRow { Estado = "Reserva equipada" });

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.True(result.ContainsKey("INT 9/12"));
        Assert.Equal(1m, result["INT 9/12"].Cantidad);
    }

    [Fact]
    public void ReservaEquipada_ConArtefactos_NoAgregaInterruptorDefecto()
    {
        var cuadro = new CuadroCargaSCRow();
        var c = new CircuitoSCRow { Estado = "Reserva equipada" };
        c.Artefactos.Add(new ArtefactoSCRow { Nombre = "INT 9/24", Cantidad = 1m });
        cuadro.Circuitos.Add(c);

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        Assert.True(result.ContainsKey("INT 9/24"));
        Assert.False(result.ContainsKey("INT 9/12"));
    }

    [Fact]
    public void Materiales_Iguales_SeAcumulan()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("20mm"));
        cuadro.Circuitos.Add(ActiveCircuito("20mm"));

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        // Cada circuito aporta LargoTuberia = LargoCircuito = 20m → total 40m
        Assert.Equal(40m, result["TUBERIA PVCLH 20mm"].Cantidad);
    }

    [Fact]
    public void HasFlexiblesWithoutConfig_ReturnTrue_CuandoHayCajasYSinMapeo()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("63mm")); // 63mm no está en DefaultConfig.Flexibles

        Assert.True(CubicacionSCEngine.HasFlexiblesWithoutConfig(new[] { cuadro }, DefaultConfig()));
    }

    [Fact]
    public void HasFlexiblesWithoutConfig_ReturnFalse_CuandoTodosMapean()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("20mm")); // 20mm sí tiene mapeo

        Assert.False(CubicacionSCEngine.HasFlexiblesWithoutConfig(new[] { cuadro }, DefaultConfig()));
    }
}
