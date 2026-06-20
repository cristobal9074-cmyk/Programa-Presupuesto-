using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public static class MaterialCurrencyService
{
    public static decimal ConvertUfToProjectCurrency(decimal uf, string moneda, decimal valorUfClp)
    {
        return moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) || valorUfClp <= 0
            ? uf
            : uf * valorUfClp;
    }

    public static decimal ConvertProjectCurrencyToUf(decimal value, string moneda, decimal valorUfClp)
    {
        if (moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) || valorUfClp <= 0 || value == 0)
            return value;
        return value / valorUfClp;
    }

    public static int ConvertAllMaterialsClpToUf(List<MaterialRow> materiales, decimal valorUfClp)
    {
        ArgumentNullException.ThrowIfNull(materiales);
        if (valorUfClp <= 0) return 0;

        int converted = 0;
        foreach (var mat in materiales)
        {
            if (mat.MatUf != 0 || mat.MoUf != 0)
            {
                mat.MatUf = mat.MatUf / valorUfClp;
                mat.MoUf = mat.MoUf / valorUfClp;
                mat.UltimaActualizacionPrecio = DateTime.Now;
                converted++;
            }
        }
        return converted;
    }
}
