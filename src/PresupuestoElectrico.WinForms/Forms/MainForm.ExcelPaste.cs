using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // ─────────────────────────────────────────────────────────────────────
    // Pegado Excel bidireccional (Ctrl+C / Ctrl+V) para todas las grillas
    // donde tiene sentido: Itemizado, Materiales, APU recursos y APU MO.
    //
    // Copia (Ctrl+C): ya funciona via ClipboardCopyMode = EnableAlwaysIncludeHeaderText
    // configurado en MakeGrid(). El usuario selecciona celdas y copia al portapapeles
    // en formato tab-separado que Excel, Google Sheets y LibreOffice leen directamente.
    //
    // Pegado (Ctrl+V): se intercepta el KeyDown antes de que el DataGridView lo procese.
    // El texto tab-separado del portapapeles se mapea a partir de la celda actual y se
    // escribe celda a celda respetando la columna ReadOnly. Para grillas en VirtualMode
    // se llama al handler CellValuePushed directamente (mismo patrón que Cubicación).
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Instala Ctrl+V en una grilla de modo normal (no VirtualMode).
    /// Usa la misma columna de inicio que la celda actual, avanza hacia la derecha y abajo.
    /// </summary>
    private void InstallExcelPasteHook(DataGridView grid, Action? afterPaste = null)
    {
        grid.KeyDown += (_, e) =>
        {
            if (!e.Control || e.KeyCode != Keys.V) return;
            if (grid.CurrentCell == null || grid.IsCurrentCellInEditMode) return;

            try
            {
                if (!Clipboard.ContainsText()) return;
                string text = Clipboard.GetText();
                if (DoCellPaste(grid, text, afterPaste))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Pegado multi-celda", showUser: true);
            }
        };
    }

    /// <summary>
    /// Pega texto tab-separado en la grilla a partir de la celda actual.
    /// Devuelve true si se pegó al menos una celda.
    /// </summary>
    private bool DoCellPaste(DataGridView grid, string text, Action? afterPaste = null)
    {
        if (string.IsNullOrEmpty(text) || grid.CurrentCell == null) return false;

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n').ToList();
        while (lines.Count > 0 && string.IsNullOrEmpty(lines[^1]))
            lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0) return false;

        // Una sola celda sin tabulación: dejar al control.
        if (lines.Count == 1 && !lines[0].Contains('\t')) return false;

        int startRow = grid.CurrentCell.RowIndex;
        int startCol = grid.CurrentCell.ColumnIndex;
        int pasted = 0, skipped = 0;

        for (int r = 0; r < lines.Count; r++)
        {
            int targetRow = startRow + r;
            if (targetRow >= grid.RowCount) { skipped++; continue; }

            var cells = lines[r].Split('\t');
            for (int c = 0; c < cells.Length; c++)
            {
                int targetCol = startCol + c;
                if (targetCol >= grid.ColumnCount) { skipped++; continue; }

                var col = grid.Columns[targetCol];
                if (col.ReadOnly || !col.Visible) { skipped++; continue; }

                string val = cells[c].Trim();
                grid.Rows[targetRow].Cells[targetCol].Value = val;
                pasted++;
            }
        }

        if (pasted > 0)
        {
            afterPaste?.Invoke();
            string suffix = skipped > 0 ? $" · {skipped} celdas omitidas" : "";
            ShowToast("Pegado Excel", $"{pasted} celdas pegadas{suffix}", ToastKind.Success);
        }

        return pasted > 0;
    }

    // ─── Itemizado ───────────────────────────────────────────────────────

    private void InstallItemizadoExcelPasteHook()
    {
        if (gridItemizado == null) return;
        InstallExcelPasteHook(gridItemizado, () =>
        {
            SaveItemizadoFromGrid();
            MarkProjectDirty("itemizado");
        });
    }

    // ─── Materiales (VirtualMode) ─────────────────────────────────────────

    private void InstallMaterialesExcelPasteHook()
    {
        if (gridMateriales == null) return;
        gridMateriales.KeyDown += MaterialesGrid_ExcelPasteKeyDown;
    }

    private void MaterialesGrid_ExcelPasteKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Control || e.KeyCode != Keys.V) return;
        if (gridMateriales == null || gridMateriales.CurrentCell == null) return;
        if (gridMateriales.IsCurrentCellInEditMode) return;

        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrEmpty(text)) return;

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
                .Split('\n').ToList();
            while (lines.Count > 0 && string.IsNullOrEmpty(lines[^1]))
                lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0) return;

            if (lines.Count == 1 && !lines[0].Contains('\t')) return;

            int startRow = gridMateriales.CurrentCell.RowIndex;
            int startCol = gridMateriales.CurrentCell.ColumnIndex;
            int pasted = 0, skipped = 0;

            for (int r = 0; r < lines.Count; r++)
            {
                int targetRow = startRow + r;
                if (targetRow >= gridMateriales.RowCount) { skipped++; continue; }

                var cells = lines[r].Split('\t');
                for (int c = 0; c < cells.Length; c++)
                {
                    int targetCol = startCol + c;
                    if (targetCol >= gridMateriales.ColumnCount) { skipped++; continue; }

                    var col = gridMateriales.Columns[targetCol];
                    if (col.ReadOnly || !col.Visible) { skipped++; continue; }

                    var args = new DataGridViewCellValueEventArgs(targetCol, targetRow)
                    {
                        Value = cells[c].Trim()
                    };
                    MaterialesGrid_CellValuePushed(gridMateriales, args);
                    pasted++;
                }
            }

            if (pasted > 0)
            {
                gridMateriales.Invalidate();
                SaveMaterialesFromGrid();
                string suffix = skipped > 0 ? $" · {skipped} celdas omitidas" : "";
                ShowToast("Pegado Excel", $"{pasted} celdas pegadas{suffix}", ToastKind.Success);
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Pegado multi-celda en materiales", showUser: true);
        }
    }

    // ─── APU (recursos y mano de obra) ───────────────────────────────────

    private void InstallApuResourceGridPasteHook(DataGridView grid, bool includeTipo)
    {
        InstallExcelPasteHook(grid, () => UpdateApuGridTotals(grid, includeTipo));
    }

    private void InstallApuMoGridPasteHook(DataGridView grid)
    {
        InstallExcelPasteHook(grid, () => UpdateApuMoGridTotals(grid));
    }
}
