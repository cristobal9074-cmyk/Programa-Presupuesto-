using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    // ─────────────────────────────────────────────────────────────────────
    // Hist.: pegado multi-celda estilo Excel en la grilla de cubicación.
    // Ctrl+V pega un rango tab-separado (copiado desde Excel u otra grilla)
    // a partir de la celda actual, reutilizando la misma ruta de escritura
    // que la edición manual (CellValuePushed), por lo que respeta fórmulas,
    // zonas Q1..Qn y recálculo de cantidades.
    // ─────────────────────────────────────────────────────────────────────

    private bool excelPasteHookInstalled = false;

    private void InstallCubicacionExcelPasteHook()
    {
        if (excelPasteHookInstalled || gridFixed == null) return;
        gridFixed.KeyDown += CubicacionGrid_ExcelPasteKeyDown;
        excelPasteHookInstalled = true;
    }

    private void CubicacionGrid_ExcelPasteKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Control || e.KeyCode != Keys.V) return;
        if (gridFixed == null || gridFixed.CurrentCell == null) return;
        if (gridFixed.IsCurrentCellInEditMode) return;
        if (loadingCubicacion || string.IsNullOrWhiteSpace(currentItemId)) return;

        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrEmpty(text)) return;

            // Filas separadas por \n, columnas por \t (formato estándar de Excel).
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
                .Split('\n')
                .ToList();
            while (lines.Count > 0 && string.IsNullOrEmpty(lines[^1])) lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0) return;

            // Un solo valor sin tabulación: dejar que la edición normal lo maneje.
            if (lines.Count == 1 && !lines[0].Contains('\t')) return;

            int startRow = gridFixed.CurrentCell.RowIndex;
            int startCol = gridFixed.CurrentCell.ColumnIndex;
            int pasted = 0, skipped = 0;

            for (int r = 0; r < lines.Count; r++)
            {
                int targetRow = startRow + r;
                if (targetRow >= gridFixed.RowCount) { skipped++; continue; }

                var cells = lines[r].Split('\t');
                for (int c = 0; c < cells.Length; c++)
                {
                    int targetCol = startCol + c;
                    if (targetCol >= gridFixed.Columns.Count) { skipped++; continue; }

                    string columnName = gridFixed.Columns[targetCol].Name;
                    bool writable = IsQtyGridColumn(targetCol)
                        || columnName.Equals("Codigo", StringComparison.OrdinalIgnoreCase)
                        || columnName.Equals("FormulaTotal", StringComparison.OrdinalIgnoreCase);
                    if (!writable) { skipped++; continue; }

                    var args = new DataGridViewCellValueEventArgs(targetCol, targetRow)
                    {
                        Value = cells[c].Trim()
                    };
                    CubicacionVirtual_CellValuePushed(gridFixed, args);
                    pasted++;
                }
            }

            if (pasted > 0)
            {
                gridFixed.Invalidate();
                UpdateCubicacionTotals();
                MarkProjectDirty("cubicacion");
                string suffix = skipped > 0 ? $" · {skipped} celdas omitidas (solo lectura o fuera de rango)" : "";
                ShowToast("Pegado Excel", $"{pasted} celdas pegadas{suffix}", ToastKind.Success);
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Pegado multi-celda en cubicación", showUser: true);
        }
    }
}
