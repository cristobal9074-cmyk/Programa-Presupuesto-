using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    private DataGridView? gridMedicion;
    private Label? lblMedicionTitulo;
    private Label? lblMedicionTotal;
    private string medicionItemId = "";
    private bool medicionPanelUserClosed = false;

    private void BuildMedicionPanel(TableLayoutPanel parentLayout)
    {
        cubicacionMedicionPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(245, 248, 255),
            Padding = new Padding(6, 4, 6, 4),
            Visible = false
        };

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));

        var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        lblMedicionTitulo = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = AppTheme.Blue,
            Text = "Libro de medición"
        };
        var btnCerrar = new Button
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.Gray,
            Font = new Font("Segoe UI", 8f),
            Cursor = Cursors.Hand
        };
        btnCerrar.FlatAppearance.BorderSize = 0;
        btnCerrar.Click += (_, _) =>
        {
            medicionPanelUserClosed = true;
            HideMedicionPanel();
        };
        headerPanel.Controls.Add(lblMedicionTitulo);
        headerPanel.Controls.Add(btnCerrar);
        inner.Controls.Add(headerPanel, 0, 0);

        gridMedicion = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 22,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            GridColor = Color.FromArgb(220, 225, 235),
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 8.5f)
        };
        typeof(DataGridView).GetProperty("DoubleBuffered",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(gridMedicion, true);

        var colZona = new DataGridViewComboBoxColumn
        {
            Name = "Zona",
            HeaderText = "Zona",
            FillWeight = 18,
            DisplayStyleForCurrentCellOnly = true
        };
        gridMedicion.Columns.Add(colZona);
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plano", HeaderText = "Plano", FillWeight = 13 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Revision", HeaderText = "Rev.", FillWeight = 8 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Piso", HeaderText = "Piso", FillWeight = 9 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sector", HeaderText = "Sector", FillWeight = 14 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nota", HeaderText = "Nota", FillWeight = 24 });

        var colSigno = new DataGridViewComboBoxColumn
        {
            Name = "Signo",
            HeaderText = "+/−",
            FillWeight = 7,
            DisplayStyleForCurrentCellOnly = true
        };
        colSigno.Items.AddRange("+", "-");
        gridMedicion.Columns.Add(colSigno);

        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "N", HeaderText = "Nº", FillWeight = 9 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Largo", HeaderText = "Largo (ml)", FillWeight = 18 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ancho", HeaderText = "Ancho", FillWeight = 11, Visible = false });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Alto", HeaderText = "Alto", FillWeight = 11, Visible = false });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Formula", HeaderText = "Fórmula", FillWeight = 16 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Parcial", HeaderText = "Cantidad", FillWeight = 13, ReadOnly = true });

        var colEstado = new DataGridViewComboBoxColumn
        {
            Name = "Estado",
            HeaderText = "Estado",
            FillWeight = 14,
            DisplayStyleForCurrentCellOnly = true
        };
        colEstado.Items.AddRange("Pendiente", "Revisado", "Excluido");
        gridMedicion.Columns.Add(colEstado);

        foreach (DataGridViewColumn col in gridMedicion.Columns)
        {
            col.DefaultCellStyle.Alignment = col.Name is "Nota" or "Plano" or "Revision" or "Piso" or "Sector" or "Zona" or "Formula"
                ? DataGridViewContentAlignment.MiddleLeft
                : DataGridViewContentAlignment.MiddleRight;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        gridMedicion.Columns["Signo"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridMedicion.Columns["Estado"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        gridMedicion.CellEndEdit += GridMedicion_CellEndEdit;
        gridMedicion.UserDeletedRow += (_, _) => RecalcMedicionTotals();
        gridMedicion.DataError += (_, e) => e.Cancel = true;
        inner.Controls.Add(gridMedicion, 0, 1);

        var footerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        lblMedicionTotal = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(60, 60, 80),
            Text = "Total medido: —"
        };
        var btnAplicar = new Button
        {
            Text = "Aplicar",
            Dock = DockStyle.Right,
            Width = 80,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Blue,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAplicar.FlatAppearance.BorderSize = 0;
        btnAplicar.Click += BtnAplicarMedicion_Click;
        footerPanel.Controls.Add(lblMedicionTotal);
        footerPanel.Controls.Add(btnAplicar);
        inner.Controls.Add(footerPanel, 0, 2);

        cubicacionMedicionPanel.Controls.Add(inner);
        parentLayout.Controls.Add(cubicacionMedicionPanel, 0, 4);
    }

    private void ShowMedicionPanel(string itemId)
    {
        if (cubicacionDetailLayout == null || string.IsNullOrEmpty(itemId)) return;

        medicionItemId = itemId;
        medicionPanelUserClosed = false;

        RefreshMedicionZonaCombo();

        var item = Itemizado.FirstOrDefault(x => x.Id == itemId);
        if (lblMedicionTitulo != null)
        {
            string lbl = item != null
                ? $"Libro de medición — {item.Item} {item.Descripcion}".TrimEnd()
                : "Libro de medición";
            lblMedicionTitulo.Text = lbl;
        }

        LoadMedicionRows();

        cubicacionDetailLayout.RowStyles[4] = new RowStyle(SizeType.Absolute, 280);
        if (cubicacionMedicionPanel != null) cubicacionMedicionPanel.Visible = true;
    }

    private void HideMedicionPanel()
    {
        if (cubicacionDetailLayout == null) return;
        cubicacionDetailLayout.RowStyles[4] = new RowStyle(SizeType.Absolute, 0);
        if (cubicacionMedicionPanel != null) cubicacionMedicionPanel.Visible = false;
    }

    private void RefreshMedicionZonaCombo()
    {
        if (gridMedicion?.Columns["Zona"] is not DataGridViewComboBoxColumn colZona) return;
        colZona.Items.Clear();
        for (int i = 0; i < ActiveZoneCount; i++)
            colZona.Items.Add(GetZonaNombre(i));
    }

    private void LoadMedicionRows()
    {
        if (gridMedicion == null || string.IsNullOrEmpty(medicionItemId)) return;
        gridMedicion.Rows.Clear();

        var cubRowIds = Cubicacion
            .Where(c => string.Equals(c.ItemId, medicionItemId, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var lineas = Mediciones
            .Where(m => string.Equals(m.ItemId, medicionItemId, StringComparison.OrdinalIgnoreCase)
                     || cubRowIds.Contains(m.CubicacionRowId))
            .OrderBy(m => m.Area)
            .ThenBy(m => m.Orden)
            .ToList();

        foreach (var m in lineas)
        {
            decimal parcial = MeasurementLineService.ComputeParcial(m);
            string zona = string.IsNullOrWhiteSpace(m.Area) ? GetZonaNombre(m.ZonaOffset) : m.Area;
            string estado = string.IsNullOrEmpty(m.Estado) ? "Pendiente" : m.Estado;
            gridMedicion.Rows.Add(
                zona,
                m.Plano,
                m.RevisionPlano,
                m.Piso,
                string.IsNullOrWhiteSpace(m.Sector) ? m.Area : m.Sector,
                string.IsNullOrWhiteSpace(m.Nota) ? m.Comentario : m.Nota,
                m.Signo < 0 ? "-" : "+",
                FormatMedNum(m.Unidades),
                FormatMedNum(m.Longitud),
                FormatMedNum(m.Anchura),
                FormatMedNum(m.Altura),
                m.FormulaParcial,
                FormatMedNum(parcial),
                estado);
        }

        RecalcMedicionTotals();
    }

    private void GridMedicion_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (gridMedicion == null) return;
        var row = gridMedicion.Rows[e.RowIndex];
        bool isNeg = string.Equals(row.Cells["Signo"].Value?.ToString(), "-");
        var tmp = new MeasurementLineRow
        {
            Signo = isNeg ? -1 : 1,
            Unidades = ParseMedNum(row.Cells["N"].Value),
            Longitud = ParseMedNum(row.Cells["Largo"].Value),
            Anchura = ParseMedNum(row.Cells["Ancho"].Value),
            Altura = ParseMedNum(row.Cells["Alto"].Value),
            FormulaParcial = row.Cells["Formula"].Value?.ToString() ?? ""
        };
        decimal parcial = MeasurementLineService.ComputeParcial(tmp);
        row.Cells["Parcial"].Value = FormatMedNum(parcial);
        RecalcMedicionTotals();
    }

    private void RecalcMedicionTotals()
    {
        if (gridMedicion == null) return;
        decimal total = 0;
        foreach (DataGridViewRow row in gridMedicion.Rows)
        {
            if (row.IsNewRow) continue;
            total += ParseMedNum(row.Cells["Parcial"].Value);
        }
        if (lblMedicionTotal != null)
            lblMedicionTotal.Text = $"Total medido: {total:N3}";
    }

    private void BtnAplicarMedicion_Click(object? sender, EventArgs e)
    {
        if (gridMedicion == null || string.IsNullOrEmpty(medicionItemId)) return;

        var cubRowIds = Cubicacion
            .Where(c => string.Equals(c.ItemId, medicionItemId, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Mediciones.RemoveAll(m =>
            string.Equals(m.ItemId, medicionItemId, StringComparison.OrdinalIgnoreCase) ||
            cubRowIds.Contains(m.CubicacionRowId));

        string user = UserDisplayName();
        var now = DateTime.Now;
        int orden = 0;
        var newLines = new List<MeasurementLineRow>();

        foreach (DataGridViewRow row in gridMedicion.Rows)
        {
            if (row.IsNewRow) continue;
            bool isNeg = string.Equals(row.Cells["Signo"].Value?.ToString(), "-");
            var line = new MeasurementLineRow
            {
                ItemId = medicionItemId,
                Area = row.Cells["Zona"].Value?.ToString() ?? "",
                ZonaOffset = GetZoneOffsetByName(row.Cells["Zona"].Value?.ToString()),
                Orden = orden++,
                Plano = row.Cells["Plano"].Value?.ToString() ?? "",
                RevisionPlano = row.Cells["Revision"].Value?.ToString() ?? "",
                Piso = row.Cells["Piso"].Value?.ToString() ?? "",
                Sector = row.Cells["Sector"].Value?.ToString() ?? "",
                Nota = row.Cells["Nota"].Value?.ToString() ?? "",
                Comentario = row.Cells["Nota"].Value?.ToString() ?? "",
                Signo = isNeg ? -1 : 1,
                Unidades = ParseMedNum(row.Cells["N"].Value),
                Longitud = ParseMedNum(row.Cells["Largo"].Value),
                Anchura = ParseMedNum(row.Cells["Ancho"].Value),
                Altura = ParseMedNum(row.Cells["Alto"].Value),
                FormulaParcial = row.Cells["Formula"].Value?.ToString() ?? "",
                Estado = row.Cells["Estado"].Value?.ToString() ?? "Pendiente",
                UsuarioModificacion = user,
                FechaModificacion = now
            };
            newLines.Add(line);
            Mediciones.Add(line);
        }

        // Agrupar por zona → actualizar QtyExpressions en todas las CubicacionRow de esta partida
        var totalsByZona = newLines
            .Where(l => l.ZonaOffset >= 0)
            .GroupBy(l => l.ZonaOffset)
            .ToDictionary(g => g.Key, g => g.Sum(l => MeasurementLineService.ComputeParcial(l)));

        var cubRows = Cubicacion
            .Where(c => string.Equals(c.ItemId, medicionItemId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var (zoneOffset, total) in totalsByZona)
        {
            foreach (var cubRow in cubRows)
            {
                var exprs = cubRow.QtyExpressions;
                if (exprs == null || exprs.Length <= zoneOffset)
                {
                    var arr = new string[zoneOffset + 1];
                    if (exprs != null) exprs.CopyTo(arr, 0);
                    cubRow.QtyExpressions = arr;
                    exprs = arr;
                }
                exprs[zoneOffset] = total == 0 ? "" : total.ToString("G", CultureInfo.InvariantCulture);
            }
        }

        MarkProjectDirty("cubicacion");
        gridFixed?.Invalidate();
        LoadCubicacionGrids();
    }

    private int GetZoneOffsetByName(string? zonaNombre)
    {
        if (string.IsNullOrWhiteSpace(zonaNombre)) return -1;
        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        for (int i = 0; i < activas.Count; i++)
        {
            if (string.Equals(activas[i].Nombre, zonaNombre, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private void WireMedicionF4Key()
    {
        // Libro de medición movido al menú "Más ▾" — ya no se activa con F4.
    }

    private static decimal ParseMedNum(object? v)
    {
        if (v == null) return 0;
        return decimal.TryParse(v.ToString(), NumberStyles.Any,
            CultureInfo.InvariantCulture, out var d) ? d : 0;
    }

    private static string FormatMedNum(decimal v) =>
        v == 0 ? "" : v.ToString("G", CultureInfo.InvariantCulture);
}
