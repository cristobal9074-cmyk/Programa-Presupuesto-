using System;
using System.Diagnostics;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private CostBreakdown? budgetCostBreakdownCache;
    private int budgetCalculationCacheVersion = -1;
    private DateTime budgetCalculationCacheBuiltAt = DateTime.MinValue;
    private int budgetCalculationBuildCount = 0;
    private int budgetCalculationHitCount = 0;
    private long budgetCalculationLastBuildMs = 0;
    private string budgetCalculationInvalidationReason = "Inicial";

    /// <summary>
    /// Invalida el cálculo completo del presupuesto cuando cambia cubicación,
    /// APU, itemizado, moneda, márgenes, IVA, órdenes de cambio o variables.
    /// </summary>
    private void InvalidateBudgetCalculationCache(string reason = "")
    {
        budgetCostBreakdownCache = null;
        budgetCalculationCacheVersion = -1;
        budgetCalculationInvalidationReason = string.IsNullOrWhiteSpace(reason)
            ? "Cambio de presupuesto"
            : reason.Trim();

        // Hist.: dirty-tracking por partida. Cuando la edición viene desde Cubicación,
        // se marca solo el ItemId activo para que BudgetEngine pueda tomar la ruta incremental.
        // Cambios de proyecto, itemizado, APUs, materiales u órdenes fuerzan cache completa segura.
        if (reason.Equals("cubicacion", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(currentItemId))
            (services.BudgetCalculation as BudgetCalculationService)?.MarkDirtyItem(currentItemId);
        else
            (services.BudgetCalculation as BudgetCalculationService)?.ResetIncrementalCache();
    }

    /// <summary>
    /// Caché central del costo completo. Evita recalcular GetFullCostBreakdown()
    /// varias veces durante el mismo render de StatusBar, Dashboard, PDF u oferta.
    /// </summary>
    private CostBreakdown GetCachedBudgetCostBreakdown()
    {
        if (budgetCostBreakdownCache != null && budgetCalculationCacheVersion == finalReviewStateVersion)
        {
            budgetCalculationHitCount++;
            return budgetCostBreakdownCache;
        }

        var sw = Stopwatch.StartNew();
        var cost = budgetPresenter.Calculate(projectSession.Data);
        sw.Stop();

        budgetCostBreakdownCache = cost;
        budgetCalculationCacheVersion = finalReviewStateVersion;
        budgetCalculationCacheBuiltAt = DateTime.Now;
        budgetCalculationBuildCount++;
        budgetCalculationLastBuildMs = sw.ElapsedMilliseconds;
        return cost;
    }

    private string BudgetCalculationCacheDiagnosticText()
    {
        string state = budgetCostBreakdownCache == null ? "sin caché" : "cacheado";
        string built = budgetCalculationCacheBuiltAt == DateTime.MinValue ? "nunca" : budgetCalculationCacheBuiltAt.ToString("HH:mm:ss");
        return $"Cálculo presupuesto {state} · builds {budgetCalculationBuildCount:N0} · hits {budgetCalculationHitCount:N0} · último {budgetCalculationLastBuildMs:N0} ms · generado {built} · {budgetCalculationInvalidationReason}";
    }
}
