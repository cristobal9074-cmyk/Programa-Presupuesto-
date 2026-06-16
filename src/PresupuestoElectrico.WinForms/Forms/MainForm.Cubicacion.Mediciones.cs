using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private DataGridView? gridMedicion;
    private Label? lblMedicionTitulo;
    private Label? lblMedicionTotal;
    private int medicionZoneOffset = -1;
    private string medicionRowId = "";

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
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        // Header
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
        btnCerrar.Click += (_, _) => HideMedicionPanel();

        headerPanel.Controls.Add(lblMedicionTitulo);
        headerPanel.Controls.Add(btnCerrar);
        inner.Controls.Add(headerPanel, 0, 0);

        // Grid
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

        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Comentario", HeaderText = "Comentario", FillWeight = 40 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "N", HeaderText = "Nº", FillWeight = 10 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Largo", HeaderText = "Largo", FillWeight = 12 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ancho", HeaderText = "Ancho", FillWeight = 12 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Alto", HeaderText = "Alto", FillWeight = 12 });
        gridMedicion.Columns.Add(new DataGridViewTextBoxColumn { Name = "Parcial", HeaderText = "Parcial", FillWeight = 14, ReadOnly = true });

        foreach (DataGridViewColumn col in gridMedicion.Columns)
        {
            col.DefaultCellStyle.Alignment = col.Name == "Comentario"
                ? DataGridViewContentAlignment.MiddleLeft
                : DataGridViewContentAlignment.MiddleRight;
        }

        gridMedicion.CellEndEdit += GridMedicion_CellEndEdit;
        gridMedicion.UserDeletedRow += (_, _) => RecalcMedicionTotals();
        inner.Controls.Add(gridMedicion, 0, 1);

        // Footer
        var footerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        lblMedicionTotal = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(60, 60, 80),
            Text = "Total: —"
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
        parentLayout.Controls.Add(cubicacionMedicionPanel, 0, 3);
    }

    private void ShowMedicionPanel(int gridRow, int zoneOffset)
    {
        if (cubicacionDetailLayout == null) return;

        medicionZoneOffset = zoneOffset;
        medicionRowId = GetCubicacionVirtualRow(gridRow)?.Id ?? "";

        if (lblMedicionTitulo != null)
        {
            var zona = GetZonaNombre(zoneOffset);
            var codigo = GetCubicacionVirtualRow(gridRow)?.Codigo ?? "";
            lblMedicionTitulo.Text = $"Libro de medición — {codigo} / {zona}";
        }

        LoadMedicionRows();

        cubicacionDetailLayout.RowStyles[3] = new RowStyle(SizeType.Absolute, 200);
        if (cubicacionMedicionPanel != null) cubicacionMedicionPanel.Visible = true;
    }

    private void HideMedicionPanel()
    {
        if (cubicacionDetailLayout == null) return;
        cubicacionDetailLayout.RowStyles[3] = new RowStyle(SizeType.Absolute, 0);
        if (cubicacionMedicionPanel != null) cubicacionMedicionPanel.Visible = false;
        medicionZoneOffset = -1;
        medicionRowId = "";
    }

    private void LoadMedicionRows()
    {
        if (gridMedicion == null) return;
        gridMedicion.Rows.Clear();

        var lineas = Mediciones
            .Where(m => m.CubicacionRowId == medicionRowId && m.ZonaOffset == medicionZoneOffset)
            .OrderBy(m => m.Orden)
            .ToList();

        foreach (var m in lineas)
        {
            decimal parcial = MeasurementLineService.ComputeParcial(m);
            gridMedicion.Rows.Add(
                m.Comentario,
                FormatMedNum(m.Unidades),
                FormatMedNum(m.Longitud),
                FormatMedNum(m.Anchura),
                FormatMedNum(m.Altura),
                FormatMedNum(parcial));
        }

        RecalcMedicionTotals();
    }

    private void GridMedicion_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (gridMedicion == null) return;
        var row = gridMedicion.Rows[e.RowIndex];
        var tmp = new MeasurementLineRow
        {
            Unidades = ParseMedNum(row.Cells["N"].Value),
            Longitud = ParseMedNum(row.Cells["Largo"].Value),
            Anchura = ParseMedNum(row.Cells["Ancho"].Value),
            Altura = ParseMedNum(row.Cells["Alto"].Value)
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
            lblMedicionTotal.Text = $"Total: {total:N3}";
    }

    private void BtnAplicarMedicion_Click(object? sender, EventArgs e)
    {
        if (gridMedicion == null || medicionRowId == "" || medicionZoneOffset < 0) return;

        Mediciones.RemoveAll(m => m.CubicacionRowId == medicionRowId && m.ZonaOffset == medicionZoneOffset);

        int orden = 0;
        decimal total = 0;
        foreach (DataGridViewRow row in gridMedicion.Rows)
        {
            if (row.IsNewRow) continue;
            var linea = new MeasurementLineRow
            {
                CubicacionRowId = medicionRowId,
                ZonaOffset = medicionZoneOffset,
                Comentario = row.Cells["Comentario"].Value?.ToString() ?? "",
                Unidades = ParseMedNum(row.Cells["N"].Value),
                Longitud = ParseMedNum(row.Cells["Largo"].Value),
                Anchura = ParseMedNum(row.Cells["Ancho"].Value),
                Altura = ParseMedNum(row.Cells["Alto"].Value),
                Orden = orden++
            };
            decimal parcial = MeasurementLineService.ComputeParcial(linea);
            total += parcial;
            Mediciones.Add(linea);
        }

        // Escribir total en la celda de cantidad de la zona
        var cubRow = Cubicacion.FirstOrDefault(r => r.Id == medicionRowId);
        if (cubRow != null)
        {
            var exprs = cubRow.QtyExpressions ?? Array.Empty<string>();
            if (exprs.Length <= medicionZoneOffset)
            {
                var arr = new string[medicionZoneOffset + 1];
                exprs.CopyTo(arr, 0);
                cubRow.QtyExpressions = arr;
            }
            cubRow.QtyExpressions![medicionZoneOffset] = total == 0 ? "" : total.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
        }

        MarkProjectDirty("cubicacion");
        gridFixed?.Invalidate();
        HideMedicionPanel();
    }

    private void WireMedicionF4Key()
    {
        if (gridFixed == null) return;
        gridFixed.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F4) return;
            if (gridFixed.CurrentCell == null) return;

            int gridRow = gridFixed.CurrentCell.RowIndex;
            int col = gridFixed.CurrentCell.ColumnIndex;
            int zoneOffset = col - 4; // 4 columnas fijas: Codigo, Descripcion, Unidad, EstadoFila
            if (zoneOffset < 0 || zoneOffset >= ActiveZoneCount) return;

            string rowId = GetCubicacionVirtualRow(gridRow)?.Id ?? "";
            if (cubicacionMedicionPanel?.Visible == true &&
                medicionRowId == rowId && medicionZoneOffset == zoneOffset)
            {
                HideMedicionPanel();
            }
            else
            {
                ShowMedicionPanel(gridRow, zoneOffset);
            }
            e.Handled = true;
        };
    }

    private static decimal ParseMedNum(object? v)
    {
        if (v == null) return 0;
        return decimal.TryParse(v.ToString(), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;
    }

    private static string FormatMedNum(decimal v) =>
        v == 0 ? "" : v.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
}
