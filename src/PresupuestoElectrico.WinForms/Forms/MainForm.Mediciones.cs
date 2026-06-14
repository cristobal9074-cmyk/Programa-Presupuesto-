using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // ─────────────────────────────────────────────────────────────────────
    // Hist.: líneas de medición detalladas (estilo Presto / Arquímedes).
    // Acceso directo: sidebar "Mediciones y pagos" y paleta de comandos.
    // ─────────────────────────────────────────────────────────────────────
    private void ShowMedicionesDialog()
    {
        try
        {
            using var form = new MedicionesForm();
            form.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Líneas de medición", showUser: true);
        }
    }
}

/// <summary>
/// Calculadora de líneas de medición: Comentario · Nº · Longitud · Anchura · Altura,
/// con signo para deducciones. Calcula parciales y total en vivo y permite copiar
/// el resultado para pegarlo en la cantidad de una partida.
/// </summary>
public sealed class MedicionesForm : Form
{
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = true,
        AllowUserToDeleteRows = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None
    };

    private readonly Label lblTotal = new()
    {
        Dock = DockStyle.Bottom,
        Height = 32,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
    };

    private readonly Button btnCopiar = new() { Text = "Copiar total", Width = 120 };
    private readonly Button btnLimpiar = new() { Text = "Limpiar", Width = 90 };
    private readonly Button btnCerrar = new() { Text = "Cerrar", Width = 90 };

    public MedicionesForm()
    {
        Text = "Líneas de medición · cómputo métrico";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(920, 560);
        MinimumSize = new Size(760, 420);
        Font = new Font("Segoe UI", 9f);

        BuildColumns();

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        bottom.Controls.Add(btnCerrar);
        bottom.Controls.Add(btnCopiar);
        bottom.Controls.Add(btnLimpiar);

        var help = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(8, 7, 8, 0),
            ForeColor = Color.DimGray,
            Text = "Nº × Longitud × Anchura × Altura. Deja en 0 los factores que no apliquen. Signo -1 para descuentos."
        };

        Controls.Add(grid);
        Controls.Add(lblTotal);
        Controls.Add(bottom);
        Controls.Add(help);

        grid.CellEndEdit += (_, _) => Recalcular();
        grid.RowsRemoved += (_, _) => Recalcular();
        btnCopiar.Click += (_, _) =>
        {
            try { Clipboard.SetText(ComputeTotal().ToString("0.###", CultureInfo.CurrentCulture)); } catch { }
        };
        btnLimpiar.Click += (_, _) => { grid.Rows.Clear(); Recalcular(); };
        btnCerrar.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };

        Recalcular();
    }

    private void BuildColumns()
    {
        grid.Columns.Clear();
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Comentario", HeaderText = "Comentario", FillWeight = 180 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Signo", HeaderText = "Signo (+/-)", FillWeight = 55 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Uds", HeaderText = "Nº uds", FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Longitud", HeaderText = "Longitud", FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Anchura", HeaderText = "Anchura", FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Altura", HeaderText = "Altura", FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Parcial", HeaderText = "Parcial", FillWeight = 70, ReadOnly = true });
        foreach (DataGridViewColumn col in grid.Columns)
            if (col.Name is "Signo" or "Uds" or "Longitud" or "Anchura" or "Altura" or "Parcial")
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        grid.Columns["Parcial"]!.DefaultCellStyle.BackColor = Color.FromArgb(242, 247, 253);
    }

    private static decimal Parse(object? value)
    {
        string raw = (Convert.ToString(value) ?? "").Trim().Replace("%", "");
        if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal v)) return v;
        if (decimal.TryParse(raw.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
        return 0m;
    }

    private List<MeasurementLineRow> ReadLines()
    {
        var lines = new List<MeasurementLineRow>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            int signo = Parse(row.Cells["Signo"].Value) < 0 ? -1 : 1;
            lines.Add(new MeasurementLineRow
            {
                Comentario = Convert.ToString(row.Cells["Comentario"].Value) ?? "",
                Signo = signo,
                Unidades = Parse(row.Cells["Uds"].Value),
                Longitud = Parse(row.Cells["Longitud"].Value),
                Anchura = Parse(row.Cells["Anchura"].Value),
                Altura = Parse(row.Cells["Altura"].Value)
            });
        }
        return lines;
    }

    private decimal ComputeTotal() => MeasurementLineService.ComputeTotal(ReadLines());

    private void Recalcular()
    {
        decimal total = 0m;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            int signo = Parse(row.Cells["Signo"].Value) < 0 ? -1 : 1;
            var line = new MeasurementLineRow
            {
                Signo = signo,
                Unidades = Parse(row.Cells["Uds"].Value),
                Longitud = Parse(row.Cells["Longitud"].Value),
                Anchura = Parse(row.Cells["Anchura"].Value),
                Altura = Parse(row.Cells["Altura"].Value)
            };
            decimal parcial = MeasurementLineService.ComputeParcial(line);
            row.Cells["Parcial"].Value = parcial.ToString("0.###", CultureInfo.CurrentCulture);
            total += parcial;
        }
        lblTotal.Text = $"   Total medición: {total.ToString("0.###", CultureInfo.CurrentCulture)}";
    }
}
