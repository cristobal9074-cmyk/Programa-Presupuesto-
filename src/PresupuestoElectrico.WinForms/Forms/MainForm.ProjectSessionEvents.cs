using System;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int projectSessionEventVersion = 0;
    private ProjectSessionChangedEventArgs? lastProjectSessionChange = null;

    private void InstallProjectSessionSubscriptions()
    {
        projectSession.Changed += (_, e) => HandleProjectSessionChanged(e);
        projectSession.MaterialsChanged += (_, e) => HandleMaterialsSessionChanged(e);
        projectSession.CubicacionChanged += (_, e) => HandleCubicacionSessionChanged(e);
        projectSession.ItemizadoChanged += (_, e) => HandleItemizadoSessionChanged(e);
        projectSession.ApuChanged += (_, e) => HandleBudgetDomainSessionChanged(e);
        projectSession.VersionsChanged += (_, e) => HandleBudgetDomainSessionChanged(e);
    }

    private void HandleProjectSessionChanged(ProjectSessionChangedEventArgs e)
    {
        projectSessionEventVersion++;
        lastProjectSessionChange = e;

        InvalidateAlertCountCache();

        if (IsBudgetInvalidatingScope(e.Scope))
        {
            InvalidateBudgetCalculationCache(e.Scope);
            if (e.Scope.Equals("cubicacion", StringComparison.OrdinalIgnoreCase) ||
                e.Scope.Equals("materiales", StringComparison.OrdinalIgnoreCase) ||
                e.Scope.Equals("itemizado", StringComparison.OrdinalIgnoreCase))
                InvalidateAnalisisDatasetCaches();
        }
    }

    private void HandleMaterialsSessionChanged(ProjectSessionChangedEventArgs e)
    {
        materialesUiState.MaterialSearchDirty = true;
        materialesUiState.MaterialFilterOptionsDirty = true;
        materialesUiState.MaterialPvcHighlightCache.Clear();
    }

    private void HandleCubicacionSessionChanged(ProjectSessionChangedEventArgs e)
    {
        InvalidateBudgetCalculationCache(e.Scope);
        InvalidateFinalReviewCache(e.Scope);
    }

    private void HandleItemizadoSessionChanged(ProjectSessionChangedEventArgs e)
    {
        InvalidateBudgetCalculationCache(e.Scope);
        InvalidateFinalReviewCache(e.Scope);
    }

    private void HandleBudgetDomainSessionChanged(ProjectSessionChangedEventArgs e)
    {
        InvalidateBudgetCalculationCache(e.Scope);
        InvalidateFinalReviewCache(e.Scope);
    }

    private static bool IsBudgetInvalidatingScope(string scope)
    {
        if (string.IsNullOrWhiteSpace(scope)) return true;
        return scope.Equals("project_info", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("itemizado", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("cubicacion", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("qty_headers", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("apu", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("ordenes_cambio", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("versiones", StringComparison.OrdinalIgnoreCase)
            || scope.Equals("materiales", StringComparison.OrdinalIgnoreCase);
    }

    private string ProjectSessionDiagnosticText()
    {
        if (lastProjectSessionChange == null)
            return "Sesión sin eventos registrados";

        return $"Sesión v{projectSession.StateVersion:N0} · eventos {projectSessionEventVersion:N0} · último {lastProjectSessionChange.Scope} · dirty {projectSession.IsDirty}";
    }
}
