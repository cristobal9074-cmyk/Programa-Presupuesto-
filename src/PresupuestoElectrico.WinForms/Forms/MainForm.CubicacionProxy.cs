using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private static bool ContainsFocusSafe(Control? control) => control != null && !control.IsDisposed && control.ContainsFocus;

    private void ApplyPartidaStatusCellStyle(DataGridViewCell cell, PartidaCompletionState state)
    {
        cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        cell.Style.Font = AppTheme.Fonts.Micro(System.Drawing.FontStyle.Bold);
        cell.Style.BackColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.SuccessSoft,
            PartidaCompletionState.Incomplete => AppTheme.WarningSoft,
            _ => AppTheme.ErrorSoft
        };
        cell.Style.ForeColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.Green,
            PartidaCompletionState.Incomplete => AppTheme.Amber,
            _ => AppTheme.Red
        };
    }

    private bool HandleCubicacionItemNavigationShortcut(KeyEventArgs e) => cubicacionPage.HandleCubicacionItemNavigationShortcut(e);
    private void HideInlineMaterialSuggest() => cubicacionPage.HideInlineMaterialSuggest();
    private void EndCubicacionGridEdits() => cubicacionPage.EndCubicacionGridEdits();
    private void SaveQtyHeaderValues() => cubicacionPage.SaveQtyHeaderValues();
    private int FindVisiblePartidaRowIndex(string itemId) => cubicacionPage.FindVisiblePartidaRowIndex(itemId);
    private void LoadPartidasCubicacionGrid() => cubicacionPage.LoadPartidasCubicacionGrid("");
    private void SelectPartida() => cubicacionPage.SelectPartida();
    private void ResetCubicacionPaging() => cubicacionPage.ResetCubicacionPaging();
    private void ShowCloneCubicacionDialog() => cubicacionPage.ShowCloneCubicacionDialog();
    private void ShowCopyQtyZoneDialog() => cubicacionPage.ShowCopyQtyZoneDialog();
    private void ShowCubicacionRowRulesDialog() => cubicacionPage.ShowCubicacionRowRulesDialog();
    private void SeedProfessionalElectricalCatalog() => cubicacionPage.SeedProfessionalElectricalCatalog();
    private void CubicacionGrid_KeyDown(object? sender, KeyEventArgs e) => cubicacionPage.CubicacionGrid_KeyDown(sender, e);
    private void CubicacionGrid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e) => cubicacionPage.CubicacionGrid_EditingControlShowing(sender, e);
    private string FormatCompletionBadge(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup) => cubicacionPage.FormatCompletionBadge(state, detail, isGroup);
    private string FormatCompletionTooltip(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup) => cubicacionPage.FormatCompletionTooltip(state, detail, isGroup);
    private string[] NormalizeQtyExpressions(string[]? expressions) => cubicacionPage.NormalizeQtyExpressions(expressions);
    private void MigrateQtyHeadersToZonas() => cubicacionPage.MigrateQtyHeadersToZonas();
}
