using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // Hist.: las etiquetas de plano/zona ya no viven en una grilla aparte.
    // Son los encabezados reales de las columnas Q1..Qn de la grilla unificada.
    // La edición se hace con doble clic sobre el encabezado (ShowZoneHeaderEditDialog).

    private void SaveQtyHeaderValues()
    {
        // Compatibilidad: las etiquetas se persisten al momento de editarlas
        // (SaveZoneHeaderLabel). No hay estado de UI pendiente que volcar.
    }


    private void LoadQtyHeaderValues()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;
        if (gridFixed.Columns.Count == 0) return;

        var values = services.Cubicacion.GetHeadersForItem(qtyHeadersByItem, currentItemId, QtyColumnCount);

        for (int i = 0; i < QtyColumnCount && i < values.Length; i++)
            ApplyQtyHeaderToColumn(i, values[i]);
    }


    private void SaveZoneHeaderLabel(int zoneOffset, string? label)
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;
        if (zoneOffset < 0 || zoneOffset >= QtyColumnCount) return;

        var current = GetQtyHeadersForCurrentItem();
        var rawValues = new List<string?>(QtyColumnCount);
        for (int i = 0; i < QtyColumnCount; i++)
            rawValues.Add(i < current.Length ? current[i] : "");
        rawValues[zoneOffset] = label ?? "";

        var result = services.Cubicacion.SaveHeadersForItem(qtyHeadersByItem, currentItemId, rawValues, QtyColumnCount);

        for (int i = 0; i < QtyColumnCount && i < result.Values.Length; i++)
            ApplyQtyHeaderToColumn(i, result.Values[i]);

        if (result.Changed && !loadingCubicacion)
            MarkProjectDirty("qty_headers");

        ApplyCubicacionZoneVisibility();
        UpdateCubicacionFormulaBar();
        status.Text = $"Zona {zoneOffset + 1} renombrada: {NormalizeQtyHeaderLabel(zoneOffset, label)}";
    }


    private string DefaultQtyHeaderLabel(int index) => services.Cubicacion.DefaultQtyHeaderLabel(index);


    private string NormalizeQtyHeaderLabel(int index, string? value)
    {
        return services.Cubicacion.NormalizeQtyHeaderLabel(index, value);
    }


    private bool SameQtyHeaders(string[]? left, string[] right)
    {
        return services.Cubicacion.SameQtyHeaders(left, right, QtyColumnCount);
    }


    private bool AllQtyHeadersAreDefaults(string[] values)
    {
        return services.Cubicacion.AllQtyHeadersAreDefaults(values, QtyColumnCount);
    }


    private void ApplyQtyHeaderToColumn(int index, string label)
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;
        if (index < 0 || index >= QtyColumnCount) return;

        string columnName = $"Q{index + 1}";
        if (!gridFixed.Columns.Contains(columnName)) return;

        var column = gridFixed.Columns[columnName]!;
        string clean = string.IsNullOrWhiteSpace(label) ? DefaultQtyHeaderLabel(index) : label;
        column.HeaderText = clean;
        column.ToolTipText = $"{clean} · acepta fórmulas: 14.5*2+3 · doble clic en el encabezado para renombrar";
    }


    private void ApplyQtyHeaderVisualStyle()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;

        // Encabezados de zona destacados en azul suave para diferenciarlos
        // de identidad (izquierda) y costos (derecha).
        foreach (DataGridViewColumn col in gridFixed.Columns)
        {
            if (!IsQtyColumnName(col.Name)) continue;
            col.HeaderCell.Style.BackColor = AppTheme.InfoSoft;
            col.HeaderCell.Style.ForeColor = AppTheme.Navy;
            col.HeaderCell.Style.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
            col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
    }


    private void SyncQtyHeaderScroll()
    {
        // Hist.: ya no existe grilla de encabezados separada; nada que sincronizar.
    }

    private void EnsureQtyColumnVisible(int qtyOffset)
    {
        if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Columns.Count == 0) return;

        int globalIndex = QtyGlobalFromOffset(qtyOffset);
        if (globalIndex < 0 || globalIndex >= gridFixed.Columns.Count) return;

        try
        {
            var rect = gridFixed.GetColumnDisplayRectangle(globalIndex, true);
            if (rect.Width >= gridFixed.Columns[globalIndex].Width) return;
            gridFixed.FirstDisplayedScrollingColumnIndex = globalIndex;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Mostrar columna de cubicación", showUser: false);
        }
    }
}
