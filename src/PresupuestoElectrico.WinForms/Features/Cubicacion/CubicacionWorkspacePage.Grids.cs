using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    // ─────────────────────────────────────────────────────────────────────────
    // Hist.: helpers de la grilla unificada de cubicación.
    // Las columnas de zona se llaman Q1..Qn; estos helpers traducen entre el
    // índice global de columna y el offset de zona (0-based).
    // ─────────────────────────────────────────────────────────────────────────

    private bool IsQtyGridColumn(int globalColumnIndex)
    {
        if (gridFixed == null || globalColumnIndex < 0 || globalColumnIndex >= gridFixed.Columns.Count)
            return false;
        return IsQtyColumnName(gridFixed.Columns[globalColumnIndex].Name);
    }

    private static bool IsQtyColumnName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2 || name[0] != 'Q') return false;
        for (int i = 1; i < name.Length; i++)
            if (!char.IsDigit(name[i])) return false;
        return true;
    }

    private int QtyGridStartIndex
    {
        get
        {
            if (gridFixed != null && gridFixed.Columns.Contains("Q1"))
                return gridFixed.Columns["Q1"]!.Index;
            return 3;
        }
    }

    private int QtyOffsetFromGlobal(int globalColumnIndex) => globalColumnIndex - QtyGridStartIndex;

    private int QtyGlobalFromOffset(int qtyOffset) => QtyGridStartIndex + Math.Max(0, qtyOffset);

    private int QtyOffsetOrZero(int globalColumnIndex)
        => IsQtyGridColumn(globalColumnIndex) ? QtyOffsetFromGlobal(globalColumnIndex) : 0;


    private void LoadCubicacionGrids()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;

        // Hist.: el modo virtual es el único camino de carga; la grilla unificada
        // muestra todas las filas con scroll, sin paginación legacy.
        LoadCubicacionVirtualGrids();
        UpdateCubicacionTotals();
    }


    private void ApplyCubicacionMaterialColumnStyles()
    {
        if (gridFixed == null || gridFixed.Columns.Count == 0) return;

        if (gridFixed.Columns.Contains("Codigo"))
        {
            gridFixed.Columns["Codigo"]!.DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular);
            gridFixed.Columns["Codigo"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        if (gridFixed.Columns.Contains("Descripcion"))
            gridFixed.Columns["Descripcion"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

        if (gridFixed.Columns.Contains("Unidad"))
            gridFixed.Columns["Unidad"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        if (gridFixed.Columns.Contains("EstadoFila"))
        {
            gridFixed.Columns["EstadoFila"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            gridFixed.Columns["EstadoFila"]!.DefaultCellStyle.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        }

        if (gridFixed.Columns.Contains("Cantidad"))
        {
            gridFixed.Columns["Cantidad"]!.DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Bold);
            gridFixed.Columns["Cantidad"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        if (gridFixed.Columns.Contains("FormulaTotal"))
        {
            gridFixed.Columns["FormulaTotal"]!.DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular);
            gridFixed.Columns["FormulaTotal"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }
    }

    private void ApplyCubicacionCostColumnStyles()
    {
        if (gridFixed == null || gridFixed.Columns.Count == 0) return;

        foreach (string name in new[] { "Mat", "Mo", "Unit", "Total" })
        {
            if (!gridFixed.Columns.Contains(name)) continue;
            var col = gridFixed.Columns[name]!;
            col.DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular);
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            col.DefaultCellStyle.BackColor = AppTheme.PanelSoft;
            col.HeaderCell.Style.BackColor = AppTheme.GridHeaderSoft;
        }

        foreach (DataGridViewColumn col in gridFixed.Columns)
        {
            if (!IsQtyColumnName(col.Name)) continue;
            col.DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular);
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
    }


    internal void FlushCubicacionEdits()
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;
        EndCubicacionGridEdits();
        SaveCubicacionFromGrids();
        SaveQtyHeaderValues();
    }

    private void SaveCubicacionFromGrids()
    {
        if (loadingCubicacion) return;
        if (string.IsNullOrWhiteSpace(currentItemId)) return;
        if (gridFixed == null || gridFixed.Columns.Count == 0) return;

        string beforeSignature = BuildCubicacionItemSignature(currentItemId);

        EndCubicacionGridEdits();
        services.Cubicacion.RemoveEmptyRowsForItem(Cubicacion, currentItemId);
        UpdateKpis(services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true));

        string afterSignature = BuildCubicacionItemSignature(currentItemId);
        if (!string.Equals(beforeSignature, afterSignature, StringComparison.Ordinal))
            MarkProjectDirty("cubicacion");

        InvalidateCubicacionVirtualRows();
        RefreshCubicacionCompletionIndicators();
    }


    private void ClearCubicacionVisualRow(int r, CubicacionRow? rowData = null)
    {
        if (r < 0) return;

        if (rowData != null)
        {
            services.Cubicacion.ClearRow(rowData);
        }

        InvalidateCubicacionVirtualRows(r);
    }


    private void SaveSingleCubicacionVisualRow(int r, bool updateKpisAfter = true)
    {
        if (loadingCubicacion) return;
        if (r < 0) return;
        if (gridFixed == null) return;
        if (r >= gridFixed.Rows.Count) return;
        if (!gridFixed.Columns.Contains("Codigo")) return;

        string codeInput = GetCubicacionVirtualRow(r)?.Codigo ?? "";
        codeInput = codeInput.Trim();

        bool codeIsBlank = string.IsNullOrWhiteSpace(codeInput);

        int absoluteRow = ToAbsoluteCubicacionRowIndex(r);
        CubicacionRow? rowData = services.Cubicacion.GetVisualRow(Cubicacion, currentItemId, absoluteRow);

        // V2.8.9:
        // Si el código queda vacío, limpiar TODA la fila.
        // Hist.: si tampoco existía fila de datos (clic en fila vacía sin escribir nada),
        // NO marcar el proyecto sucio: evita disparar el guardado incremental en cada clic.
        if (codeIsBlank)
        {
            if (rowData == null)
                return;

            ClearCubicacionVisualRow(r, rowData);

            // Si la fila quedó totalmente vacía, eliminarla de la lista para no dejar basura.
            Cubicacion.Remove(rowData);

            if (updateKpisAfter)
            {
                UpdateKpis(services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true));
                MarkProjectDirty("cubicacion");
                RequestCubicacionCompletionRefresh();
            }

            return;
        }

        if (rowData == null)
        {
            rowData = services.Cubicacion.GetOrCreateVisualRow(Cubicacion, currentItemId, absoluteRow);
        }

        var mat = ResolveMaterialFromInput(codeInput);

        if (mat != null)
        {
            ApplyMaterialToRow(rowData, mat);
        }
        else
        {
            // Si el usuario escribe algo genérico como PVC y hay varias opciones,
            // abrir selector para elegir el código completo.
            var matches = FindMaterialMatches(codeInput, 20);

            if (matches.Count == 1)
            {
                ApplyMaterialToRow(rowData, matches[0]);
            }
            else
            {
                // V2.8.16:
                // Si hay muchas coincidencias, no abrir ventana modal.
                // La selección se hace con el popup inline tipo Python.
                rowData.Codigo = codeInput;
            }
        }

        rowData.QtyExpressions = GetQtyExpressionsForVisualRow(r);
        rowData.Cantidad = EvaluateStoredQtyExpressions(rowData);

        InvalidateCubicacionVirtualRows(r);
        ApplyCubicacionZoneVisibility();
        UpdateCubicacionFormulaBar();

        if (updateKpisAfter)
        {
            UpdateKpis(services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true));
            MarkProjectDirty("cubicacion");
            RequestCubicacionCompletionRefresh();
        }
    }


    private void NormalizeCubicacionGridRows()
    {
        try
        {
            NormalizeCubicacionVirtualGridRows();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ajuste visual de cubicación", showUser: false);
        }
    }


    private decimal SumQtyRow(int row)
    {
        if (gridFixed == null) return 0m;
        if (row < 0 || row >= gridFixed.Rows.Count) return 0m;

        var virtualRow = GetCubicacionVirtualRow(row);
        if (virtualRow == null) return 0m;
        return EvaluateStoredQtyExpressions(virtualRow);
    }


    private void ApplyMaterialToRow(CubicacionRow rowData, MaterialRow mat)
    {
        services.Cubicacion.ApplyMaterial(rowData, mat);
    }

    private void PaintCubicacionRow(int visualRow, CubicacionRow rowData)
    {
        if (rowData == null || string.IsNullOrWhiteSpace(rowData.Codigo))
        {
            ClearCubicacionVisualRow(visualRow, rowData);
            return;
        }

        if (visualRow < 0 || gridFixed == null || visualRow >= gridFixed.Rows.Count) return;

        InvalidateCubicacionVirtualRows(visualRow);
    }


    private MaterialRow? ResolveMaterialFromInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        string raw = input.Trim();

        // Si viene desde la sugerencia completa:
        // PVC-20 | Tubo PVC conduit 20 mm | ML
        if (raw.Contains("|"))
            raw = raw.Split('|')[0].Trim();

        string query = NormalizeMaterialSearch(raw);
        if (string.IsNullOrWhiteSpace(query)) return null;

        EnsureMaterialSearchIndex();

        // 1) Código exacto, tolerando guiones, puntos y espacios.
        var exactCode = materialSearchIndex.FirstOrDefault(x =>
            x.CodigoKey.Equals(query, StringComparison.OrdinalIgnoreCase)).Material;

        if (exactCode != null) return exactCode;

        // 2) Descripción exacta normalizada.
        var exactDesc = materialSearchIndex.FirstOrDefault(x =>
            x.DescripcionKey.Equals(query, StringComparison.OrdinalIgnoreCase)).Material;

        if (exactDesc != null) return exactDesc;

        // 3) Si hay una sola coincidencia clara, se usa automáticamente.
        var matches = FindMaterialMatches(query, 3);
        if (matches.Count == 1)
            return matches[0];

        return null;
    }
}
