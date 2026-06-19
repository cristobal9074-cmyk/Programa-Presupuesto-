using System;
using System.Diagnostics;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private FinalReviewSummary? finalReviewSummaryCache;
    private int finalReviewCacheVersion = -1;
    private int finalReviewStateVersion = 0;
    private DateTime finalReviewCacheBuiltAt = DateTime.MinValue;
    private string finalReviewCacheInvalidationReason = "Inicial";
    private int finalReviewCacheBuildCount = 0;
    private int finalReviewCacheHitCount = 0;
    private long finalReviewLastBuildMs = 0;

    /// <summary>
    /// Invalida la revisión final cuando cambia cualquier dato que afecta el checklist.
    /// Hist.: evita ejecutar ValidationService múltiples veces por render, pero mantiene datos frescos.
    /// </summary>
    private void InvalidateFinalReviewCache(string reason = "")
    {
        unchecked { finalReviewStateVersion++; }
        InvalidateBudgetCalculationCache(reason);
        finalReviewSummaryCache = null;
        finalReviewCacheVersion = -1;
        finalReviewCacheInvalidationReason = string.IsNullOrWhiteSpace(reason) ? "Cambio de proyecto" : reason.Trim();
    }

    /// <summary>
    /// Devuelve la revisión final desde caché. Solo recalcula si hubo invalidación o si se fuerza.
    /// </summary>
    private FinalReviewSummary GetCachedFinalReviewSummary(bool forceRefresh = false)
    {
        if (!forceRefresh && finalReviewSummaryCache != null && finalReviewCacheVersion == finalReviewStateVersion)
        {
            finalReviewCacheHitCount++;
            return finalReviewSummaryCache;
        }

        var sw = Stopwatch.StartNew();
        var snapshot = CreateProjectSnapshot();
        var summary = shell.FinalReview.FinalReview.Build(
            Itemizado,
            Materiales,
            Cubicacion,
            Apus,
            snapshot.Proyecto,
            CurrentBudgetSettings(),
            OrdenesCambio,
            snapshot.Proyecto?.AntecedentesTecnicos,
            Mediciones);

        sw.Stop();
        finalReviewSummaryCache = summary;
        finalReviewCacheVersion = finalReviewStateVersion;
        finalReviewCacheBuiltAt = DateTime.Now;
        finalReviewCacheBuildCount++;
        finalReviewLastBuildMs = sw.ElapsedMilliseconds;
        return summary;
    }

    private string FinalReviewCacheDiagnosticText()
    {
        string state = finalReviewSummaryCache == null ? "sin caché" : "cacheado";
        string built = finalReviewCacheBuiltAt == DateTime.MinValue ? "nunca" : finalReviewCacheBuiltAt.ToString("HH:mm:ss");
        return $"Revisión final {state} · builds {finalReviewCacheBuildCount:N0} · hits {finalReviewCacheHitCount:N0} · último {finalReviewLastBuildMs:N0} ms · generado {built} · {finalReviewCacheInvalidationReason}";
    }
}
