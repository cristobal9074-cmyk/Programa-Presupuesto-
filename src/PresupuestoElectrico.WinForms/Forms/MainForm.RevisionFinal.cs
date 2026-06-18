using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // Proxy llamado desde Dashboard para corregir issues de revisión final.
    private void CorrectFinalReviewIssue(FinalReviewIssue issue)
    {
        pageRenderers.RenderOrDefault(NavigationPage.RevisionFinal);
    }

    private FinalReviewSummary BuildCurrentFinalReviewSummary(bool forceRefresh = false)
    {
        return GetCachedFinalReviewSummary(forceRefresh);
    }

    private void NavigateToCubicacionIssue(string itemId, string codigo = "")
    {
        if (string.IsNullOrWhiteSpace(itemId)) return;

        Navigate("Cubicacion");
        SafeBeginInvoke(() => SelectCubicacionItemFromReview(itemId, codigo));
    }

    private void SelectCubicacionItemFromReview(string itemId, string codigo)
    {
        try
        {
            if (gridPartidas == null || gridPartidas.IsDisposed || gridPartidas.Rows.Count == 0) return;

            int rowIndex = FindVisiblePartidaRowIndex(itemId);
            if (rowIndex < 0)
            {
                partidasItemFilter = "";
                LoadPartidasCubicacionGrid();
                rowIndex = FindVisiblePartidaRowIndex(itemId);
            }

            if (rowIndex >= 0)
            {
                internalNavigation = true;
                gridPartidas.ClearSelection();
                gridPartidas.CurrentCell = gridPartidas.Rows[rowIndex].Cells["Descripcion"];
                gridPartidas.Rows[rowIndex].Selected = true;
                internalNavigation = false;
                SelectPartida();
            }

            if (!string.IsNullOrWhiteSpace(codigo) && gridFixed != null)
            {
                for (int i = 0; i < gridFixed.Rows.Count; i++)
                {
                    string rowCode = Convert.ToString(gridFixed.Rows[i].Cells["Codigo"].Value) ?? "";
                    if (string.Equals(rowCode.Trim(), codigo.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        gridFixed.CurrentCell = gridFixed.Rows[i].Cells["Codigo"];
                        gridFixed.Rows[i].Selected = true;
                        gridFixed.Focus();
                        return;
                    }
                }
            }

            if (gridFixed != null && gridFixed.Rows.Count > 0)
            {
                gridFixed.CurrentCell = gridFixed.Rows[0].Cells["Codigo"];
                gridFixed.Focus();
                gridFixed.BeginEdit(true);
            }
        }
        finally
        {
            internalNavigation = false;
        }
    }

    private void NavigateToMaterialPriceIssue(FinalReviewIssue issue)
    {
        string code = issue.Codigo.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            NavigateToCubicacionIssue(issue.ItemId);
            return;
        }

        var existing = Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            PushUndoPoint("Crear precio pendiente desde revisión final");
            var source = Cubicacion.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
            Materiales.Add(new MaterialRow
            {
                Codigo = code,
                Descripcion = string.IsNullOrWhiteSpace(source?.Descripcion) ? issue.Descripcion : source!.Descripcion,
                Unidad = string.IsNullOrWhiteSpace(source?.Unidad) ? "UN" : source!.Unidad,
                Categoria = "Pendiente precio",
                Subcategoria = "Sin clasificar",
                Subcategoria2 = "",
                TipoInstalacion = "Sin definir",
                EspecificacionTecnica = "Creado automáticamente desde revisión final",
                MatUf = 0m,
                MoUf = 0m
            });
            InvalidateMaterialSearchIndex();
            MarkProjectDirty("materiales");
        }

        projectSession.PendingMaterialSelectionCode = code;
        Navigate("Buscador");
    }

    private void RequestExportThroughFinalReview(string kind)
    {
        pendingFinalReviewExport = kind;
        if (string.Equals(currentPage, "RevisionFinal", StringComparison.OrdinalIgnoreCase))
            pageRenderers.RenderOrDefault(NavigationPage.RevisionFinal);
        else
            Navigate("RevisionFinal");
    }

    private void BeginExportFromFinalReview(string kind)
    {
        var summary = BuildCurrentFinalReviewSummary();
        if (summary.BlockingCount > 0)
        {
            MessageBox.Show(
                $"La oferta final está BLOQUEADA. Existen {summary.BlockingCount:N0} hallazgo(s) bloqueante(s).\n\nCorrige los bloqueantes en Revisión final antes de exportar PDF/Excel cliente.",
                "Revisión final bloqueante",
                MessageBoxButtons.OK,
                MessageBoxIcon.Stop);
            return;
        }

        if (summary.CriticalCount > 0)
        {
            var resp = MessageBox.Show(
                $"Todavía existen {summary.CriticalCount:N0} problema(s) crítico(s).\n\nPuedes exportar solo si lo marcarás como BORRADOR interno.\n\n¿Quieres exportar de todas formas?",
                "Revisión final",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (resp != DialogResult.Yes) return;
        }

        exportAllowedFromFinalReview = true;
        try
        {
            pendingFinalReviewExport = "";
            if (string.Equals(kind, "PDF", StringComparison.OrdinalIgnoreCase))
                ExportPdfWithDialog();
            else
                ExportExcelWithDialog();
        }
        finally
        {
            exportAllowedFromFinalReview = false;
        }
    }
}
