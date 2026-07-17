using System;
using System.Collections.Generic;
using System.Linq;

namespace QubiCostElectrical;

/// <summary>
/// Hist.: separa la etapa de totales/markup del recorrido de cubicación.
/// BudgetEngine queda como orquestador de orígenes y esta clase calcula venta, IVA, margen y UF/m².
/// </summary>
internal static class BudgetTotalsCalculator
{
    public static CostBreakdown Build(DirectCostResult direct, BudgetSettings settings)
    {
        var policy = settings.Markup ?? new MarkupPolicy();
        var markupErrors = policy.Validate();
        decimal riesgo = direct.TotalUf * policy.SafeRiesgoPct / 100m;
        decimal baseCosto = direct.TotalUf + riesgo;
        decimal gg = baseCosto * policy.SafeGastosGeneralesPct / 100m;
        decimal subtotal = baseCosto + gg;
        decimal bruto;
        decimal utilidad;
        if (direct.HasRowLevelMarkups)
        {
            bruto = direct.SumVentaClp;
            utilidad = bruto - subtotal;
        }
        else
        {
            if (policy.MarkupMethod == MarkupMethod.SobreVenta && policy.SafeUtilidadPct < 100m)
            {
                bruto = subtotal / (1m - policy.SafeUtilidadPct / 100m);
                utilidad = bruto - subtotal;
            }
            else
            {
                utilidad = subtotal * policy.SafeUtilidadPct / 100m;
                bruto = subtotal + utilidad;
            }
        }
        decimal descuento = bruto * policy.SafeDescuentoPct / 100m;
        decimal neto = Math.Max(0m, bruto - descuento);
        decimal iva = neto * policy.SafeIvaPct / 100m;
        decimal conIva = neto + iva;
        decimal venta = policy.IncluirIvaEnTotal ? conIva : neto;
        decimal ufM2 = settings.MetrosCuadrados > 0m ? venta / settings.MetrosCuadrados : 0m;
        decimal margenReal = venta > 0m ? (venta - direct.TotalUf) / venta * 100m : 0m;

        return new CostBreakdown
        {
            MaterialesUf = direct.MaterialesUf,
            ManoObraUf = direct.ManoObraUf,
            EquiposUf = direct.EquiposUf,
            SubcontratosUf = direct.SubcontratosUf,
            HerramientasUf = direct.HerramientasUf,
            TransporteUf = direct.TransporteUf,
            MermasUf = direct.MermasUf,
            OrdenesCambioUf = direct.OrdenesCambioUf,
            CostoDirectoUf = direct.TotalUf,
            RiesgoUf = riesgo,
            BaseCostoUf = baseCosto,
            GastosGeneralesUf = gg,
            SubtotalUf = subtotal,
            UtilidadUf = utilidad,
            DescuentoUf = descuento,
            TotalVentaNetoUf = neto,
            IvaUf = iva,
            TotalVentaConIvaUf = conIva,
            TotalVentaUf = venta,
            UfM2 = ufM2,
            MargenRealPct = margenReal,
            ApuMode = settings.ApuMode,
            Origenes = direct.Origenes,
            OrigenesResumen = SummarizeOrigins(direct.Origenes),
            MaterialesCriticos = SummarizeMaterialTotals(direct.Materiales),
            Inconsistencias = BuildInconsistencias(direct.Inconsistencias, markupErrors)
        };
    }

    private static List<CostOriginSummary> SummarizeOrigins(IEnumerable<CostOriginBreakdown> origins)
    {
        return origins
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Origen) ? BudgetCostOrigin.Cubicacion : x.Origen.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new CostOriginSummary
            {
                Origen = g.Key,
                MaterialesUf = g.Sum(x => x.MaterialesUf),
                ManoObraUf = g.Sum(x => x.ManoObraUf),
                EquiposUf = g.Sum(x => x.EquiposUf),
                SubcontratosUf = g.Sum(x => x.SubcontratosUf),
                HerramientasUf = g.Sum(x => x.HerramientasUf),
                TransporteUf = g.Sum(x => x.TransporteUf),
                MermasUf = g.Sum(x => x.MermasUf),
                OrdenesCambioUf = g.Sum(x => x.OrdenesCambioUf),
                TotalUf = g.Sum(x => x.TotalUf)
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private static List<MaterialCostTotal> SummarizeMaterialTotals(IEnumerable<MaterialCostTotal> materials)
    {
        return materials
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => new
            {
                Codigo = x.Codigo.Trim().ToUpperInvariant(),
                Descripcion = x.Descripcion ?? string.Empty,
                Unidad = x.Unidad ?? string.Empty
            })
            .Select(g => new MaterialCostTotal
            {
                Codigo = g.Key.Codigo,
                Descripcion = g.Key.Descripcion,
                Unidad = g.Key.Unidad,
                Cantidad = g.Sum(x => x.Cantidad),
                TotalUf = g.Sum(x => x.TotalUf)
            })
            .OrderByDescending(x => x.TotalUf)
            .Take(20)
            .ToList();
    }

    private static List<BudgetInconsistencia> BuildInconsistencias(
        IEnumerable<BudgetInconsistencia> engineErrors,
        IReadOnlyList<string> markupErrors)
    {
        var list = new List<BudgetInconsistencia>(engineErrors);
        foreach (var msg in markupErrors)
            list.Add(new BudgetInconsistencia { Tipo = "PorcentajeInvalido", Detalle = msg });
        return list;
    }
}
