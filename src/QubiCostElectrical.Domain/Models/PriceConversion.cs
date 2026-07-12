namespace QubiCostElectrical;

/// <summary>
/// Conversión CLP → UF para el modelo de costos: los precios SIEMPRE se ingresan en pesos
/// chilenos (MatClp/MoClp); la UF (MatUf/MoUf) es un valor derivado que el resto del motor
/// (APU, presupuesto, resumen, itemizado) sigue consumiendo sin cambios. Se recalcula cada vez
/// que cambia el valor de la UF del proyecto (pestaña Moneda).
/// </summary>
public static class PriceConversion
{
    /// <summary>Umbral de vigencia del precio: 6 meses (180 días) desde FechaPrecio.</summary>
    public const int VigenteDiasUmbral = 180;

    public static decimal ClpToUf(decimal clp, decimal valorUfClp) =>
        valorUfClp > 0m ? Math.Round(clp / valorUfClp, 4, MidpointRounding.AwayFromZero) : clp;
}
