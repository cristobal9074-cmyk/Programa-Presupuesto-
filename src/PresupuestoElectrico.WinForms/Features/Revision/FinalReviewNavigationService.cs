using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class FinalReviewNavigationService
{
    private readonly MainForm _shell;
    private bool exportAllowedFromFinalReview;
    private string pendingFinalReviewExport = "";

    internal string PendingExportKind
    {
        get => pendingFinalReviewExport;
        set => pendingFinalReviewExport = value ?? "";
    }
    internal bool ExportAllowedFromFinalReview
    {
        get => exportAllowedFromFinalReview;
        set => exportAllowedFromFinalReview = value;
    }

    internal FinalReviewNavigationService(MainForm shell) => _shell = shell;

    internal void CorrectFinalReviewIssue(FinalReviewIssue issue)
    {
        switch (issue.Category)
        {
            case FinalReviewCategory.EmptyPartida:
            case FinalReviewCategory.ZeroQuantity:
            case FinalReviewCategory.AreaNotAssigned:
                NavigateToCubicacionIssue(issue.ItemId);
                break;

            case FinalReviewCategory.MaterialWithoutPrice:
            case FinalReviewCategory.PriceTraceability:
                NavigateToMaterialPriceIssue(issue);
                break;

            case FinalReviewCategory.MissingApu:
            case FinalReviewCategory.ApuIncomplete:
                _shell.ShellNavigation.Navigate(NavigationPage.HojaCosto);
                break;

            case FinalReviewCategory.MissingCurrencyUf:
            case FinalReviewCategory.IvaInconsistent:
            case FinalReviewCategory.MarkupInvalid:
            case FinalReviewCategory.NegativeMargin:
            case FinalReviewCategory.ZeroTotalSale:
                _shell.ShellNavigation.Navigate(NavigationPage.Proyecto);
                break;

            default:
                _shell.ShellNavigation.RenderPage(NavigationPage.RevisionFinal);
                break;
        }
    }

    internal FinalReviewSummary BuildCurrentFinalReviewSummary(bool forceRefresh = false)
        => _shell.ShellOps.GetCachedFinalReviewSummary(forceRefresh);

    internal void NavigateToCubicacionIssue(string itemId, string codigo = "")
    {
        if (string.IsNullOrWhiteSpace(itemId)) return;

        _shell.ShellNavigation.Navigate(NavigationPage.Cubicacion);
        _shell.ShellPresentation.SafeBeginInvoke(() => SelectCubicacionItemFromReview(itemId, codigo));
    }

    internal void SelectCubicacionItemFromReview(string itemId, string codigo)
    {
        try
        {
            var gridPartidas = _shell.ShellNavigation.CubicacionPage.GridPartidas;
            if (gridPartidas == null || gridPartidas.IsDisposed || gridPartidas.Rows.Count == 0) return;

            int rowIndex = _shell.ShellNavigation.CubicacionPage.FindVisiblePartidaRowIndex(itemId);
            if (rowIndex < 0)
            {
                _shell.ShellState.PartidasItemFilter = "";
                _shell.ShellNavigation.CubicacionPage.LoadPartidasCubicacionGrid("");
                rowIndex = _shell.ShellNavigation.CubicacionPage.FindVisiblePartidaRowIndex(itemId);
            }

            if (rowIndex >= 0)
            {
                _shell.ShellState.InternalNavigation = true;
                gridPartidas.ClearSelection();
                gridPartidas.CurrentCell = gridPartidas.Rows[rowIndex].Cells["Descripcion"];
                gridPartidas.Rows[rowIndex].Selected = true;
                _shell.ShellState.InternalNavigation = false;
                _shell.ShellNavigation.CubicacionPage.SelectPartida();
            }

            var gridFixed = _shell.ShellNavigation.CubicacionPage.GridFixed;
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
            _shell.ShellState.InternalNavigation = false;
        }
    }

    internal void NavigateToMaterialPriceIssue(FinalReviewIssue issue)
    {
        string code = issue.Codigo.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            NavigateToCubicacionIssue(issue.ItemId);
            return;
        }

        var existing = _shell.ShellState.Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            _shell.ShellOps.PushUndoPoint("Crear precio pendiente desde revisión final");
            var source = _shell.ShellState.Cubicacion.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
            _shell.ShellState.Materiales.Add(new MaterialRow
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
            _shell.ShellOps.InvalidateMaterialSearchIndex();
            _shell.ShellPersistence.MarkProjectDirty("materiales");
        }

        _shell.ShellState.Session.PendingMaterialSelectionCode = code;
        _shell.ShellNavigation.Navigate(NavigationPage.Buscador);
    }

    internal void RequestExportThroughFinalReview(string kind)
    {
        pendingFinalReviewExport = kind;
        if (string.Equals(_shell.ShellState.CurrentPage, "RevisionFinal", StringComparison.OrdinalIgnoreCase))
            _shell.ShellNavigation.RenderPage(NavigationPage.RevisionFinal);
        else
            _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal);
    }

    internal void BeginExportFromFinalReview(string kind)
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
                _shell.ShellOps.ExportPdfWithDialog();
            else
                _shell.ShellOps.ExportExcelWithDialog();
        }
        finally
        {
            exportAllowedFromFinalReview = false;
        }
    }
}
