using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string WorkflowDraft = "Borrador";
    private const string WorkflowReview = "En revisión";
    private const string WorkflowApproved = "Aprobado";

    private ShellCompositionService shellComposition = null!;

    private void InitializeShellComposition() => shellComposition = new ShellCompositionService(this);

    private void BuildShell() => shellComposition.BuildShell();
    private void BuildSidebar() => shellComposition.BuildSidebar();
    private void ToggleCustomWindowState() => shellComposition.ToggleCustomWindowState();
    private void ApplyCustomMaximizedBounds() => shellComposition.ApplyCustomMaximizedBounds();
    private void UpdateCustomTitleBarState() => shellComposition.UpdateCustomTitleBarState();
    private void ApplyNativeRoundedCorners() => shellComposition.ApplyNativeRoundedCorners();
    private Button ActionButton(string text, Color bg, Color fg, int width) => shellComposition.ActionButton(text, bg, fg, width);
    private ModernActionButton ActionButtonWithIcon(string text, string iconGlyph, Color bg, Color fg, int width)
        => shellComposition.ActionButtonWithIcon(text, iconGlyph, bg, fg, width);
    private BudgetVarianceSummary AnalyzeVariance() => shellComposition.AnalyzeVariance();
    private static Color VarianceColor(decimal pct, decimal threshold) => ShellCompositionService.VarianceColor(pct, threshold);
}
