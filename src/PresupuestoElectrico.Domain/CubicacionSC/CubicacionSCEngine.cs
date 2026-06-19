using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

/// <summary>
/// Motor de cubicación C.SC: agrega los materiales de todos los circuitos activos y reservas
/// equipadas, aplicando la configuración de tubería flexible por diámetro.
/// Equivale a la hoja RESUMEN del Excel de origen.
/// </summary>
public static class CubicacionSCEngine
{
    public readonly record struct MaterialSC(string Nombre, decimal Cantidad, string Unidad);

    /// <summary>
    /// Calcula el resumen de materiales para todos los cuadros de carga del proyecto.
    /// </summary>
    public static IReadOnlyDictionary<string, MaterialSC> Aggregate(
        IEnumerable<CuadroCargaSCRow> cuadros,
        CubicacionScConfig config)
    {
        ArgumentNullException.ThrowIfNull(cuadros);
        ArgumentNullException.ThrowIfNull(config);

        var totals = new Dictionary<string, MaterialSC>(StringComparer.OrdinalIgnoreCase);

        void Add(string material, decimal qty, string unidad)
        {
            if (qty <= 0m || string.IsNullOrWhiteSpace(material)) return;
            material = material.Trim();
            totals[material] = totals.TryGetValue(material, out var cur)
                ? cur with { Cantidad = cur.Cantidad + qty }
                : new MaterialSC(material, qty, unidad);
        }

        foreach (var cuadro in cuadros)
        foreach (var c in cuadro.Circuitos)
        {
            if (c.EsActivo)
            {
                Add($"TUBERIA {c.TipoTuberia} {c.SeccionTuberia}", c.LargoTuberia, "ML");
                Add($"CONDUCTOR {c.ConductorDerivacion} {c.SeccionDerivacion}", c.LargoDerivacion, "ML");
                Add($"CONDUCTOR {c.ConductorDistribucion} {c.SeccionDistribucion}", c.LargoDistribucion, "ML");

                var flex = config.Flexibles.FirstOrDefault(f =>
                    string.Equals(f.Diametro, c.SeccionTuberia, StringComparison.OrdinalIgnoreCase));
                if (flex != null && c.TotalCajas > 0 && flex.MetrosPorCaja > 0m)
                    Add(flex.TipoFlexible, c.TotalCajas * flex.MetrosPorCaja, "ML");

                foreach (var a in c.Artefactos)
                    Add(a.Nombre, a.Cantidad, "UN");

                Add("SENSOR DE MOVIMIENTO", c.SensoresMovimiento, "UN");
                Add("SEÑALETICA EMERGENCIA", c.Senaleticas, "UN");
                Add("CINTA LED", c.CintaLedMts, "ML");
                Add("MONTAJE LUMINARIA", c.MontajesAlumbrado, "UN");
                Add("CAJA 5/8", c.Cajas58, "UN");
                Add("CAJA 100X100", c.Cajas100x100, "UN");
                Add("CAJA 100X65", c.Cajas100x65, "UN");
            }
            else if (c.EsReservaEquipada)
            {
                if (c.Artefactos.Count == 0)
                    Add("INT 9/12", 1m, "UN");
                else
                    foreach (var a in c.Artefactos)
                        Add(a.Nombre, a.Cantidad, "UN");
            }
        }

        return totals;
    }

    /// <summary>
    /// Indica si hay circuitos activos con cajas cuya sección de tubería no tiene
    /// mapeo de tubería flexible en la configuración.
    /// </summary>
    public static bool HasFlexiblesWithoutConfig(
        IEnumerable<CuadroCargaSCRow> cuadros,
        CubicacionScConfig config)
    {
        ArgumentNullException.ThrowIfNull(cuadros);
        ArgumentNullException.ThrowIfNull(config);

        return cuadros
            .SelectMany(t => t.Circuitos)
            .Any(c => c.EsActivo && c.TotalCajas > 0 &&
                      config.Flexibles.All(f =>
                          !string.Equals(f.Diametro, c.SeccionTuberia, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Aplica la configuración del sistema al circuito: número de conductores y merma.
    /// Operación idempotente: si el sistema no existe en la config, solo asigna el nombre.
    /// </summary>
    public static void ApplySistema(CircuitoSCRow circuito, string nombreSistema, CubicacionScConfig config)
    {
        ArgumentNullException.ThrowIfNull(circuito);
        ArgumentNullException.ThrowIfNull(config);
        circuito.Sistema = nombreSistema ?? "";
        var sistema = config.Sistemas.FirstOrDefault(s =>
            string.Equals(s.Nombre, nombreSistema, StringComparison.OrdinalIgnoreCase));
        if (sistema == null) return;
        circuito.NumConductores = sistema.NumConductores;
        circuito.MermaPct       = sistema.MermaPct;
    }
}
