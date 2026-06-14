using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Detecta materiales con precio antiguo y permite ajustar umbrales por proyecto.
/// </summary>
public sealed class PreciosVencidosPage : UserControl
{
    private readonly List<MaterialRow> materiales;
    private readonly int warningDays;
    private readonly int criticalDays;
    private readonly Action<int, int> saveThresholds;

    public PreciosVencidosPage(
        List<MaterialRow> materiales,
        int warningDays,
        int criticalDays,
        Action<int, int> saveThresholds)
    {
        this.materiales = materiales;
        this.warningDays = warningDays <= 0 ? 150 : warningDays;
        this.criticalDays = criticalDays <= 0 ? 180 : criticalDays;
        this.saveThresholds = saveThresholds;

        BackColor = Color.White;
        Font = AppTheme.Fonts.Table();
        Build();
    }

    private void Build()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(root);

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.White,
            WrapContents = false
        };

        var warn = Input(warningDays.ToString(CultureInfo.InvariantCulture), 80);
        var crit = Input(criticalDays.ToString(CultureInfo.InvariantCulture), 80);
        var save = MakeButton("Guardar umbrales", AppTheme.Navy, Color.White);
        save.Click += (_, _) =>
        {
            int w = Math.Max(1, ParseInt(warn.Text));
            int c = Math.Max(w + 1, ParseInt(crit.Text));
            saveThresholds(w, c);
        };

        top.Controls.Add(Caption("Advertencia días", 115)); top.Controls.Add(warn);
        top.Controls.Add(Caption("Crítico días", 90)); top.Controls.Add(crit);
        top.Controls.Add(save);
        root.Controls.Add(top, 0, 0);

        root.Controls.Add(BuildGrid(), 0, 1);
        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = BuildSummary(),
            BackColor = Color.White,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 2);
    }

    private DataGridView BuildGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.BorderSoft,
            ReadOnly = true,
            Font = AppTheme.Fonts.Table()
        };
        AppTheme.ApplyProfessionalGridTheme(g);
        g.Columns.Add("Estado", "ESTADO");
        g.Columns.Add("Codigo", "CÓDIGO");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Proveedor", "PROVEEDOR");
        g.Columns.Add("Precio", "PRECIO UF");
        g.Columns.Add("Fecha", "FECHA PRECIO");
        g.Columns.Add("Dias", "DÍAS");

        foreach (var m in materiales.OrderByDescending(x => x.PrecioAntiguedadDias))
        {
            string state = m.PrecioAntiguedadDias >= criticalDays ? "Vencido"
                : m.PrecioAntiguedadDias >= warningDays ? "Revisar" : "OK";
            int idx = g.Rows.Add(state, m.Codigo, m.Descripcion, m.Proveedor,
                m.MatUf.ToString("N4"),
                (m.FechaPrecio == default ? DateTime.Today : m.FechaPrecio).ToString("dd/MM/yyyy"),
                m.PrecioAntiguedadDias.ToString("N0"));
            var c = state == "Vencido" ? AppTheme.Red : state == "Revisar" ? AppTheme.Orange : AppTheme.Green;
            g.Rows[idx].Cells["Estado"].Style.BackColor = c;
            g.Rows[idx].Cells["Estado"].Style.ForeColor = Color.White;
        }
        return g;
    }

    private string BuildSummary()
    {
        int old = materiales.Count(m => m.PrecioAntiguedadDias >= criticalDays);
        int warn = materiales.Count(m => m.PrecioAntiguedadDias >= warningDays && m.PrecioAntiguedadDias < criticalDays);
        return $"Precios vencidos: {old:N0} · Por revisar: {warn:N0} · Umbrales: advertencia {warningDays} días / crítico {criticalDays} días.";
    }

    private static TextBox Input(string value, int width)
        => new() { Text = value, Width = width, Height = 28, Font = AppTheme.Fonts.Body(), BorderStyle = BorderStyle.FixedSingle, Margin = AppTheme.Pad(4, 16, 8, 4) };

    private static Label Caption(string text, int width)
        => new() { Text = text, Width = width, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted };

    private static Button MakeButton(string text, Color bg, Color fg)
        => new() { Text = text, AutoSize = true, BackColor = bg, ForeColor = fg, FlatStyle = FlatStyle.Flat, Font = AppTheme.Fonts.Table(FontStyle.Bold), Margin = AppTheme.Pad(4, 16, 0, 4), Height = AppTheme.Metrics.ButtonHeight };

    private static int ParseInt(string? text)
    {
        string raw = (text ?? "").Trim();
        return int.TryParse(raw, out int v) ? v : 0;
    }
}
