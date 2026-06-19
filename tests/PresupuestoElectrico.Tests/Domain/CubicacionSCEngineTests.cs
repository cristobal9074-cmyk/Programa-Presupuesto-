using System;
using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

public sealed class CubicacionSCEngineTests
{
    private static CubicacionScConfig DefaultConfig() => CubicacionScConfig.Default();

    private static CubicacionScConfig EmptyConfig() => new()
    {
        TiposTuberia = new(),
        DiametrosTuberia = new(),
        TiposConductor = new(),
        SeccionesConductor = new(),
        TiposCaja = new(),
        Sistemas = new(),
        Flexibles = new(),
        Artefactos = new()
    };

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

    // --- Argumentos nulos ---

    [Fact]
    public void Aggregate_NullCuadros_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CubicacionSCEngine.Aggregate(null!, DefaultConfig()));
    }

    [Fact]
    public void Aggregate_NullConfig_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CubicacionSCEngine.Aggregate(Array.Empty<CuadroCargaSCRow>(), null!));
    }

    // --- Listas vacías / sin circuitos ---

    [Fact]
    public void Aggregate_ListaVacia_RetornaVacio()
    {
        var result = CubicacionSCEngine.Aggregate(Array.Empty<CuadroCargaSCRow>(), DefaultConfig());
        Assert.Empty(result);
    }

    [Fact]
    public void Aggregate_TableroSinCircuitos_RetornaVacio()
    {
        var cuadro = new CuadroCargaSCRow(); // sin Circuitos
        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());
        Assert.Empty(result);
    }

    [Fact]
    public void Aggregate_ConfigVacia_CircuitoActivo_NoLanzaExcepcion()
    {
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(ActiveCircuito("20mm"));

        // Config vacía no tiene flexibles → no debe tirar excepción
        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, EmptyConfig());

        Assert.True(result.ContainsKey("TUBERIA PVCLH 20mm"), "Sigue calculando tubería con config vacía");
        Assert.DoesNotContain(result.Keys, k => k.StartsWith("TUBERIA FLEXIBLE", StringComparison.OrdinalIgnoreCase));
    }

    // --- MermaPct afecta el largo de conductores ---

    [Fact]
    public void Circuito_ConMerma_EscalaLargoDerivacionYDistribucion()
    {
        var c = new CircuitoSCRow
        {
            Estado = "Activo",
            TipoTuberia = "PVC",
            SeccionTuberia = "20mm",
            ConductorDerivacion = "H07V-U",
            SeccionDerivacion = "4mm2",
            ConductorDistribucion = "H07V-U",
            SeccionDistribucion = "1.5mm2",
            DistanciaTablero = 10m,
            LargoCircuito = 20m,
            NumConductores = 3m,
            MermaPct = 10m  // +10% sobre los conductores
        };
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(c);

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, DefaultConfig());

        // LargoDerivacion = 10 * 3 * 1.10 = 33.00
        Assert.Equal(33.00m, result["CONDUCTOR H07V-U 4mm2"].Cantidad);
        // LargoDistribucion = 20 * 3 * 1.10 = 66.00
        Assert.Equal(66.00m, result["CONDUCTOR H07V-U 1.5mm2"].Cantidad);
    }

    [Fact]
    public void Circuito_SinMerma_LargoEsExacto()
    {
        var c = new CircuitoSCRow
        {
            Estado = "Activo",
            TipoTuberia = "PVC",
            SeccionTuberia = "20mm",
            ConductorDerivacion = "H07V-U",
            SeccionDerivacion = "4mm2",
            ConductorDistribucion = "H07V-U",
            SeccionDistribucion = "1.5mm2",
            DistanciaTablero = 5m,
            LargoCircuito = 15m,
            NumConductores = 2m,
            MermaPct = 0m
        };
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(c);

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, EmptyConfig());

        Assert.Equal(10m, result["CONDUCTOR H07V-U 4mm2"].Cantidad);   // 5 * 2 * 1 = 10
        Assert.Equal(30m, result["CONDUCTOR H07V-U 1.5mm2"].Cantidad); // 15 * 2 * 1 = 30
    }

    // --- Sensores, señalética, cinta LED ---

    [Fact]
    public void Circuito_Activo_AgregaSensoresSeñaleticaYCintaLed()
    {
        var c = new CircuitoSCRow
        {
            Estado = "Activo",
            TipoTuberia = "PVC",
            SeccionTuberia = "20mm",
            ConductorDerivacion = "H07V-U",
            SeccionDerivacion = "4mm2",
            ConductorDistribucion = "H07V-U",
            SeccionDistribucion = "1.5mm2",
            DistanciaTablero = 1m,
            LargoCircuito = 1m,
            NumConductores = 1m,
            SensoresMovimiento = 2m,
            Senaleticas = 1m,
            CintaLedMts = 5m
        };
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(c);

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, EmptyConfig());

        Assert.Equal(2m, result["SENSOR DE MOVIMIENTO"].Cantidad);
        Assert.Equal(1m, result["SEÑALETICA EMERGENCIA"].Cantidad);
        Assert.Equal(5m, result["CINTA LED"].Cantidad);
    }

    // --- Cajas acumulan correctamente ---

    [Fact]
    public void Circuito_Activo_AgregaTodasLasCajas()
    {
        var c = new CircuitoSCRow
        {
            Estado = "Activo",
            TipoTuberia = "PVC",
            SeccionTuberia = "63mm",
            ConductorDerivacion = "H07V-U",
            SeccionDerivacion = "4mm2",
            ConductorDistribucion = "H07V-U",
            SeccionDistribucion = "1.5mm2",
            DistanciaTablero = 1m,
            LargoCircuito = 1m,
            NumConductores = 1m,
            Cajas58 = 2,
            Cajas100x100 = 1,
            Cajas100x65 = 3
        };
        var cuadro = new CuadroCargaSCRow();
        cuadro.Circuitos.Add(c);

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro }, EmptyConfig());

        Assert.Equal(2m, result["CAJA 5/8"].Cantidad);
        Assert.Equal(1m, result["CAJA 100X100"].Cantidad);
        Assert.Equal(3m, result["CAJA 100X65"].Cantidad);
    }

    // --- Múltiples tableros ---

    [Fact]
    public void MultiplesTableros_AgregaTodasLasTuberias()
    {
        var cuadro1 = new CuadroCargaSCRow();
        cuadro1.Circuitos.Add(ActiveCircuito("20mm"));

        var cuadro2 = new CuadroCargaSCRow();
        cuadro2.Circuitos.Add(ActiveCircuito("20mm"));
        cuadro2.Circuitos.Add(ActiveCircuito("20mm"));

        var result = CubicacionSCEngine.Aggregate(new[] { cuadro1, cuadro2 }, DefaultConfig());

        // 3 circuitos × 20m = 60m de tubería
        Assert.Equal(60m, result["TUBERIA PVCLH 20mm"].Cantidad);
    }

    // ── ApplySistema ─────────────────────────────────────────────────────────

    [Fact]
    public void ApplySistema_SistemaExistente_CopiaConductoresYMerma()
    {
        var config = new CubicacionScConfig
        {
            Sistemas = new() { new SistemaSC { Nombre = "Trifásico", NumConductores = 4m, MermaPct = 10m } }
        };
        var c = new CircuitoSCRow();

        CubicacionSCEngine.ApplySistema(c, "Trifásico", config);

        Assert.Equal("Trifásico", c.Sistema);
        Assert.Equal(4m, c.NumConductores);
        Assert.Equal(10m, c.MermaPct);
    }

    [Fact]
    public void ApplySistema_SistemaInexistente_SoloAsignaNombre()
    {
        var config = new CubicacionScConfig { Sistemas = new() };
        var c = new CircuitoSCRow { NumConductores = 3m, MermaPct = 5m };

        CubicacionSCEngine.ApplySistema(c, "Desconocido", config);

        Assert.Equal("Desconocido", c.Sistema);
        Assert.Equal(3m, c.NumConductores);
        Assert.Equal(5m, c.MermaPct);
    }

    [Fact]
    public void ApplySistema_NombreNulo_AsignaVacio()
    {
        var config = new CubicacionScConfig { Sistemas = new() };
        var c = new CircuitoSCRow();

        CubicacionSCEngine.ApplySistema(c, null!, config);

        Assert.Equal("", c.Sistema);
    }

    [Fact]
    public void ApplySistema_EsInsensibleAMayusculas()
    {
        var config = new CubicacionScConfig
        {
            Sistemas = new() { new SistemaSC { Nombre = "monofasico", NumConductores = 2m, MermaPct = 0m } }
        };
        var c = new CircuitoSCRow();

        CubicacionSCEngine.ApplySistema(c, "MONOFASICO", config);

        Assert.Equal(2m, c.NumConductores);
    }
}
