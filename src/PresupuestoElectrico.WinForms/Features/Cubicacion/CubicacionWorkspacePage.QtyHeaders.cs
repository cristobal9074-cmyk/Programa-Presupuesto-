using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    // Hist.: las etiquetas de plano/zona ya no viven en una grilla aparte.
    // Son los encabezados reales de las columnas Q1..Qn de la grilla unificada.
    // La edición se hace con doble clic sobre el encabezado (ShowZoneHeaderEditDialog).

    internal void SaveQtyHeaderValues()
    {
        // Compatibilidad: las etiquetas se persisten al momento de editarlas
        // (SaveZoneHeaderLabel). No hay estado de UI pendiente que volcar.
    }


    private void LoadQtyHeaderValues()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;
        if (gridFixed.Columns.Count == 0) return;

        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        for (int i = 0; i < activas.Count && i < QtyColumnCount; i++)
            ApplyQtyHeaderToColumn(i, activas[i].Nombre);
    }


    private void SaveZoneHeaderLabel(int zoneOffset, string? label)
    {
        if (zoneOffset < 0 || zoneOffset >= QtyColumnCount) return;

        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (zoneOffset >= activas.Count) return;

        string nombre = string.IsNullOrWhiteSpace(label) ? $"Zona {zoneOffset + 1}" : label.Trim();
        activas[zoneOffset].Nombre = nombre;
        ApplyQtyHeaderToColumn(zoneOffset, nombre);

        if (!loadingCubicacion)
            MarkProjectDirty("zonas");

        ApplyCubicacionZoneVisibility();
        UpdateCubicacionFormulaBar();
        status.Text = $"Zona {zoneOffset + 1} renombrada: {nombre}";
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
