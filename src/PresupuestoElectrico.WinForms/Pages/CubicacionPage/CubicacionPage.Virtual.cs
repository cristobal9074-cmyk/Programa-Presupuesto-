using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionPage
{
    private const int CubicacionVirtualBufferRows = 20;
    private readonly BindingSource cubicacionVirtualBindingSource = new();
    private int cubicacionVirtualDataVersion = -1;
    private int cubicacionVirtualRowCount = 0;

    private bool UseCubicacionVirtualMode()
    {
        // Hist.: Cubicación usa VirtualMode por defecto.
        // Hist.: una sola grilla unificada se alimenta del origen virtual.
        return true;
    }

    private void LoadCubicacionVirtualGrids()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;

        loadingCubicacion = true;
        BeginSmoothUpdate(gridFixed);
        try
        {
            ConfigureCubicacionVirtualColumns();
            InstallCubicacionVirtualEvents();

            var allRows = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId);
            cubicacionVirtualRowCount = Math.Max(16, allRows.Count + CubicacionVirtualBufferRows);
            cubicacionGridTotalRows = allRows.Count;
            cubicacionGridPageIndex = 0;

            // BindingSource único: actúa como identidad del origen virtual.
            // No contiene filas reales; DataGridView pide valores con CellValueNeeded.
            cubicacionVirtualBindingSource.DataSource = new CubicacionVirtualBindingMarker(currentItemId, host.ProjectSession.GetScopeVersion("cubicacion"), cubicacionVirtualRowCount);
            cubicacionVirtualDataVersion = host.ProjectSession.GetScopeVersion("cubicacion");

            gridFixed.VirtualMode = true;
            gridFixed.RowCount = cubicacionVirtualRowCount;

            NormalizeCubicacionVirtualGridRows();
            UpdateCubicacionPagerVirtual(allRows.Count);

            var codedRows = allRows.Where(x => !string.IsNullOrWhiteSpace(x.Codigo)).ToList();
            UpdateKpis(codedRows);
            UpdateGridEmptyState(
                gridFixed,
                "CubicacionDetalle",
                "",
                "",
                "",
                null,
                forceVisible: false);
        }
        finally
        {
            EndSmoothUpdate(gridFixed);
            loadingCubicacion = false;
        }
    }

    private sealed record CubicacionVirtualBindingMarker(string ItemId, int Version, int RowCount);

    private void ConfigureCubicacionVirtualColumns()
    {
        ResetGridBeforeVirtualColumnRebuild(gridFixed);

        gridFixed.Columns.Clear();

        // Identidad del material: columnas congeladas a la izquierda.
        gridFixed.Columns.Add("Codigo", "Código");
        gridFixed.Columns.Add("Descripcion", "Descripción");
        gridFixed.Columns.Add("Unidad", "Ud.");
        gridFixed.Columns.Add("EstadoFila", "Estado");

        // Las columnas congeladas exigen ancho fijo (Fill + Frozen lanza excepción).
        gridFixed.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        gridFixed.Columns["Codigo"].Width = 104;
        gridFixed.Columns["Descripcion"].Width = 300;
        gridFixed.Columns["Unidad"].Width = 54;
        gridFixed.Columns["EstadoFila"].Width = 126;
        gridFixed.Columns["Codigo"].Frozen = true;
        gridFixed.Columns["Descripcion"].Frozen = true;
        gridFixed.Columns["Unidad"].Frozen = true;
        gridFixed.Columns["EstadoFila"].Frozen = true;
        gridFixed.Columns["Descripcion"].ReadOnly = true;
        gridFixed.Columns["Unidad"].ReadOnly = true;
        gridFixed.Columns["EstadoFila"].ReadOnly = true;
        gridFixed.Columns["EstadoFila"].SortMode = DataGridViewColumnSortMode.NotSortable;

        // Zonas/planos: una columna por cada ZonaProyecto activa.
        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (activas.Count == 0)
            activas = Enumerable.Range(0, 5).Select(i => new ZonaProyecto { Nombre = $"Zona {i + 1}", Orden = i, Activa = true }).ToList();

        for (int i = 0; i < activas.Count && i < QtyColumnCount; i++)
        {
            string label = activas[i].Nombre;
            gridFixed.Columns.Add($"Q{i + 1}", label);
            var col = gridFixed.Columns[$"Q{i + 1}"];
            if (col == null) continue;
            col.Width = QtyColumnWidth;
            col.ToolTipText = $"{label} · acepta fórmulas: 14.5*2+3 o largo_corredor*1.1 · doble clic en el encabezado para renombrar";
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        // Total por fila. Hist.: la columna "Fórmula total" se eliminó por no usarse.
        gridFixed.Columns.Add("Cantidad", "Total");
        gridFixed.Columns["Cantidad"].Width = 92;
        gridFixed.Columns["Cantidad"].ReadOnly = true;

        // Costos: solo lectura, a la derecha.
        gridFixed.Columns.Add("Mat", $"Mat. {ProjectCurrencyLabel()}");
        gridFixed.Columns.Add("Mo", $"M/O {ProjectCurrencyLabel()}");
        gridFixed.Columns.Add("Unit", $"{ProjectCurrencyLabel()} unit.");
        gridFixed.Columns.Add("Total", $"{ProjectCurrencyLabel()} total");
        foreach (string name in new[] { "Mat", "Mo", "Unit", "Total" })
        {
            var col = gridFixed.Columns[name];
            if (col == null) continue;
            col.Width = 96;
            col.ReadOnly = true;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        gridFixed.ScrollBars = ScrollBars.Both;
        ApplyCubicacionMaterialColumnStyles();
        ApplyCubicacionCostColumnStyles();
        ApplyQtyHeaderVisualStyle();
        LoadQtyHeaderValues();
        ApplyCubicacionZoneVisibility();
    }

    private static void ResetGridBeforeVirtualColumnRebuild(DataGridView grid)
    {
        try
        {
            if (grid.VirtualMode)
                grid.RowCount = 0;
            grid.VirtualMode = false;
            grid.Rows.Clear();
        }
        catch
        {
            // La reconstrucción de columnas no debe fallar por estado intermedio.
        }
    }

    private void InstallCubicacionVirtualEvents()
    {
        gridFixed.CellValueNeeded -= CubicacionVirtual_CellValueNeeded;
        gridFixed.CellValuePushed -= CubicacionVirtual_CellValuePushed;

        gridFixed.CellValueNeeded += CubicacionVirtual_CellValueNeeded;
        InstallCubicacionExcelPasteHook();
        gridFixed.CellValuePushed += CubicacionVirtual_CellValuePushed;
    }

    private void CubicacionVirtual_CellValueNeeded(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (e.ColumnIndex >= gridFixed.Columns.Count) return;

        // Hist.: virtualización por columnas visibles. Evita calcular celdas ocultas
        // cuando hay filtros, redimensionamiento o layouts compactos en proyectos grandes.
        if (!gridFixed.Columns[e.ColumnIndex].Displayed && !gridFixed.Columns[e.ColumnIndex].Frozen)
        {
            e.Value = "";
            return;
        }

        var row = GetCubicacionVirtualRow(e.RowIndex);
        if (row == null)
        {
            e.Value = "";
            return;
        }

        string column = gridFixed.Columns[e.ColumnIndex].Name;

        if (IsQtyGridColumn(e.ColumnIndex))
        {
            int offset = QtyOffsetFromGlobal(e.ColumnIndex);
            string[] expressions = NormalizeQtyExpressions(row.QtyExpressions);
            bool hasStoredExpressions = expressions.Any(v => !string.IsNullOrWhiteSpace(v));
            if (offset < expressions.Length && !string.IsNullOrWhiteSpace(expressions[offset]))
                e.Value = expressions[offset];
            else if (!hasStoredExpressions && offset == 0 && row.Cantidad != 0m)
                e.Value = FormatQty(row.Cantidad);
            else
                e.Value = "";
            return;
        }

        e.Value = column switch
        {
            "Codigo" => row.Codigo,
            "Descripcion" => row.Descripcion,
            "Unidad" => row.Unidad,
            "EstadoFila" => GetCubicacionRowStatus(row).Label,
            "Cantidad" => row.Cantidad != 0m ? FormatQty(row.Cantidad) : "",
            "FormulaTotal" => row.TotalExpression,
            "Mat" => ConvertUfToProjectCurrency(row.MatUf).ToString(ProjectCurrencyNumberFormat()),
            "Mo" => ConvertUfToProjectCurrency(row.MoUf).ToString(ProjectCurrencyNumberFormat()),
            "Unit" => ConvertUfToProjectCurrency(row.UfUnit).ToString(ProjectCurrencyNumberFormat()),
            "Total" => ConvertUfToProjectCurrency(row.UfTotal).ToString(ProjectCurrencyNumberFormat()),
            _ => ""
        };
    }

    private void CubicacionVirtual_CellValuePushed(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (loadingCubicacion || string.IsNullOrWhiteSpace(currentItemId)) return;
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= gridFixed.Columns.Count) return;

        var row = services.Cubicacion.GetOrCreateVisualRow(Cubicacion, currentItemId, e.RowIndex);

        if (IsQtyGridColumn(e.ColumnIndex))
        {
            int offset = QtyOffsetFromGlobal(e.ColumnIndex);
            var expressions = NormalizeQtyExpressions(row.QtyExpressions);
            if (offset >= expressions.Length)
                Array.Resize(ref expressions, offset + 1);
            expressions[offset] = (Convert.ToString(e.Value) ?? "").Trim();
            row.QtyExpressions = TrimQtyExpressions(expressions);
            row.Cantidad = EvaluateStoredQtyExpressions(row);
        }
        else
        {
            string column = gridFixed.Columns[e.ColumnIndex].Name;
            if (column.Equals("Codigo", StringComparison.OrdinalIgnoreCase))
                row.Codigo = (Convert.ToString(e.Value) ?? "").Trim();
            else if (column.Equals("FormulaTotal", StringComparison.OrdinalIgnoreCase))
            {
                row.TotalExpression = (Convert.ToString(e.Value) ?? "").Trim();
                row.Cantidad = EvaluateStoredQtyExpressions(row);
            }
        }

        InvalidateCubicacionVirtualRows(e.RowIndex);
    }

    private CubicacionRow? GetCubicacionVirtualRow(int visualRow)
    {
        if (visualRow < 0) return null;
        return services.Cubicacion.GetVisualRow(Cubicacion, currentItemId, visualRow);
    }

    private string[] GetQtyHeadersForCurrentItem()
    {
        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (activas.Count > 0)
        {
            var names = new string[activas.Count];
            for (int i = 0; i < activas.Count; i++)
                names[i] = activas[i].Nombre;
            return names;
        }

        var defaults = new string[5];
        for (int i = 0; i < 5; i++)
            defaults[i] = $"Zona {i + 1}";
        return defaults;
    }

    private static string[] TrimQtyExpressions(string[] values)
    {
        int last = values.Length - 1;
        while (last >= 0 && string.IsNullOrWhiteSpace(values[last])) last--;
        if (last < 0) return Array.Empty<string>();
        Array.Resize(ref values, last + 1);
        return values;
    }

    private void InvalidateCubicacionVirtualRows(int row = -1)
    {
        try
        {
            if (row >= 0)
            {
                if (gridFixed != null && row < gridFixed.RowCount) gridFixed.InvalidateRow(row);
            }
            else
            {
                gridFixed?.Invalidate();
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Invalidar Cubicación virtual", showUser: false);
        }
    }

    private void NormalizeCubicacionVirtualGridRows()
    {
        const int rowH = 36;
        const int headerH = 38;

        if (gridFixed == null) return;
        gridFixed.RowTemplate.Height = rowH;
        foreach (DataGridViewRow row in gridFixed.Rows)
            row.Height = rowH;

        gridFixed.ColumnHeadersVisible = true;
        gridFixed.ColumnHeadersHeight = headerH;
    }

    private void UpdateCubicacionPagerVirtual(int totalRows)
    {
        if (lblCubicacionPageInfo != null && !lblCubicacionPageInfo.IsDisposed)
            lblCubicacionPageInfo.Text = totalRows == 0
                ? "0 filas"
                : $"{totalRows:N0} fila(s)";
    }
}
