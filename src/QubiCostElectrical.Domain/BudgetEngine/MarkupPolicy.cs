using System.Collections.Generic;

namespace QubiCostElectrical;

/// <summary>
/// Política de recargos centralizada. Todas las pantallas deben calcular GG, utilidad,
/// riesgo, descuento e IVA desde esta misma política para evitar diferencias de totales.
/// </summary>
public sealed class MarkupPolicy
{
    public MarkupMethod MarkupMethod { get; set; } = MarkupMethod.SobreVenta;
    public decimal GastosGeneralesPct { get; set; } = 14m;
    public decimal UtilidadPct { get; set; } = 18m;
    public decimal RiesgoPct { get; set; } = 0m;
    public decimal DescuentoPct { get; set; } = 0m;
    public decimal IvaPct { get; set; } = 19m;
    public bool IncluirIvaEnTotal { get; set; } = true;

    public decimal SafeGastosGeneralesPct => ClampPct(GastosGeneralesPct);
    public decimal SafeUtilidadPct => ClampPct(UtilidadPct);
    public decimal SafeRiesgoPct => ClampPct(RiesgoPct);
    public decimal SafeDescuentoPct => ClampPct(DescuentoPct);
    public decimal SafeIvaPct => ClampPct(IvaPct);

    /// <summary>
    /// Clampea entre 0 y 100 exclusivamente para porcentajes aditivos internos
    /// (herramientas, mermas). No usar para markup de venta: ahí se valida con Validate().
    /// </summary>
    public static decimal ClampPct(decimal value)
    {
        if (value < 0m) return 0m;
        if (value > 100m) return 100m;
        return value;
    }

    /// <summary>
    /// Devuelve los errores de configuración sin modificar los valores ni interrumpir el cálculo.
    /// La UI usa esta lista para advertir o bloquear antes de exportar.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (GastosGeneralesPct < 0m || GastosGeneralesPct > 100m)
            errors.Add($"Gastos generales {GastosGeneralesPct:0.##}% fuera de rango [0-100].");
        if (UtilidadPct < 0m || UtilidadPct > 100m)
            errors.Add($"Utilidad {UtilidadPct:0.##}% fuera de rango [0-100].");
        if (RiesgoPct < 0m || RiesgoPct > 100m)
            errors.Add($"Riesgo {RiesgoPct:0.##}% fuera de rango [0-100].");
        if (DescuentoPct < 0m || DescuentoPct > 100m)
            errors.Add($"Descuento {DescuentoPct:0.##}% fuera de rango [0-100].");
        if (IvaPct < 0m || IvaPct > 100m)
            errors.Add($"IVA {IvaPct:0.##}% fuera de rango [0-100].");
        return errors;
    }
}
