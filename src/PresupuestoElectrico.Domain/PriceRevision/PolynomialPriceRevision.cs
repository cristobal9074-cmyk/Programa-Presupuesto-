using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

/// <summary>
/// Un término de la fórmula polinómica de reajuste: peso × (Índice_t / Índice_0).
/// Ej.: cobre, mano de obra, energía, transporte.
/// </summary>
public sealed class PriceRevisionComponent
{
    public string Nombre { get; set; } = "";

    /// <summary>Peso del componente (0..1). La suma de pesos + parte fija debe dar 1.</summary>
    public decimal Peso { get; set; }

    /// <summary>Índice base (período de oferta/contrato), Índice_0. Debe ser &gt; 0.</summary>
    public decimal IndiceBase { get; set; }

    /// <summary>Índice actual (período de certificación), Índice_t.</summary>
    public decimal IndiceActual { get; set; }
}

public sealed record PriceRevisionResult(
    decimal Coeficiente,
    decimal MontoBase,
    decimal MontoReajustado,
    decimal Reajuste,
    bool Success,
    string Error);

/// <summary>
/// Reajuste polinómico de precios para obra pública / contratos a largo plazo,
/// equivalente a la revisión de precios de Presto / Arquímedes.
///
/// Coeficiente K = ParteFija + Σ ( peso_i × Índice_t,i / Índice_0,i )
/// Monto reajustado = MontoBase × K
/// </summary>
public static class PolynomialPriceRevision
{
    /// <summary>
    /// Calcula el coeficiente K y el monto reajustado.
    /// </summary>
    /// <param name="montoBase">Importe a certificar antes del reajuste.</param>
    /// <param name="components">Componentes ponderados de la fórmula.</param>
    /// <param name="parteFija">Parte no revisable (típicamente 0,10..0,15). Si es null se infiere como 1 - Σpesos.</param>
    public static PriceRevisionResult Compute(
        decimal montoBase,
        IEnumerable<PriceRevisionComponent> components,
        decimal? parteFija = null)
    {
        var list = components?.ToList() ?? new List<PriceRevisionComponent>();
        if (list.Count == 0)
            return new PriceRevisionResult(1m, montoBase, montoBase, 0m, false, "Sin componentes de reajuste.");

        if (list.Any(c => c.IndiceBase <= 0m))
            return new PriceRevisionResult(0m, montoBase, montoBase, 0m, false,
                "Todos los índices base deben ser mayores que cero.");

        decimal sumaPesos = list.Sum(c => c.Peso);
        decimal fija = parteFija ?? (1m - sumaPesos);

        if (fija < 0m)
            return new PriceRevisionResult(0m, montoBase, montoBase, 0m, false,
                "La suma de pesos supera 1: revise los porcentajes.");

        decimal variable = list.Sum(c => c.Peso * (c.IndiceActual / c.IndiceBase));
        decimal k = Math.Round(fija + variable, 6, MidpointRounding.AwayFromZero);

        decimal reajustado = Math.Round(montoBase * k, 2, MidpointRounding.AwayFromZero);
        decimal reajuste = reajustado - montoBase;

        return new PriceRevisionResult(k, montoBase, reajustado, reajuste, true, "");
    }

    /// <summary>
    /// Valida que la fórmula esté bien formada (pesos válidos y suma ≈ 1 con la parte fija).
    /// </summary>
    public static bool IsWellFormed(
        IEnumerable<PriceRevisionComponent> components,
        decimal parteFija,
        decimal toleranciaSuma = 0.0001m)
    {
        var list = components?.ToList() ?? new List<PriceRevisionComponent>();
        if (list.Count == 0) return false;
        if (parteFija < 0m) return false;
        if (list.Any(c => c.Peso < 0m || c.IndiceBase <= 0m)) return false;

        decimal suma = parteFija + list.Sum(c => c.Peso);
        return Math.Abs(suma - 1m) <= toleranciaSuma;
    }
}
