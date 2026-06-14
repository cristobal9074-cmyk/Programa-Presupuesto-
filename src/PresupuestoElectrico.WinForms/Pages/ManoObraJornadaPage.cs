using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Convierte HH/APU en jornadas, cuadrillas y duración estimada por partida.
/// </summary>
public sealed class ManoObraJornadaPage : UserControl
{
    private readonly List<ItemizadoRow> itemizado;
    private readonly List<ApuRow> apus;
    private readonly LaborDaySettingsRow settings;
    private readonly Action<LaborDaySettingsRow> saveSettings;

    public ManoObraJornadaPage(
        List<ItemizadoRow> itemizado,
        List<ApuRow> apus,
        LaborDaySettingsRow settings,
        Action<LaborDaySettingsRow> saveSettings)
    {
        this.itemizado = itemizado;
        this.apus = apus;
        this.settings = settings;
        this.saveSettings = saveSettings;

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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(root);

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.White
        };

        var txtHours = Input(settings.HorasPorJornada <= 0 ? "8" : settings.HorasPorJornada.ToString("N2"), 80);
        var txtFactor = Input(settings.FactorProductividad <= 0 ? "1" : settings.FactorProductividad.ToString("N2"), 80);
        var txtValue = Input(settings.ValorJornadaUf.ToString("N4"), 90);
        var txtCrew = Input(settings.CuadrillaDefault, 210);

        top.Controls.Add(Caption("Horas/jornada", 95)); top.Controls.Add(txtHours);
        top.Controls.Add(Caption("Factor", 50)); top.Controls.Add(txtFactor);
        top.Controls.Add(Caption("UF/jornada", 82)); top.Controls.Add(txtValue);
        top.Controls.Add(Caption("Cuadrilla", 70)); top.Controls.Add(txtCrew);

        var save = MakeButton("Guardar parámetros", AppTheme.Navy, Color.White);
        save.Click += (_, _) =>
        {
            settings.HorasPorJornada = Math.Max(1m, ParseDecimal(txtHours.Text));
            settings.FactorProductividad = Math.Max(0.1m, ParseDecimal(txtFactor.Text));
            settings.ValorJornadaUf = Math.Max(0m, ParseDecimal(txtValue.Text));
            settings.CuadrillaDefault = string.IsNullOrWhiteSpace(txtCrew.Text) ? "1 maestro + 1 ayudante" : txtCrew.Text.Trim();
            saveSettings(settings);
        };
        top.Controls.Add(save);
        root.Controls.Add(top, 0, 0);

        root.Controls.Add(BuildGrid(), 0, 1);
        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Base: HHUnitarias del APU × cantidad de partida ÷ horas por jornada ÷ factor de productividad.",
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
        g.Columns.Add("Item", "ITEM");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Unidad", "UD");
        g.Columns.Add("Cantidad", "CANTIDAD");
        g.Columns.Add("HH", "HH TOTAL");
        g.Columns.Add("Jornadas", "JORNADAS");
        g.Columns.Add("Costo", "COSTO JORNADA UF");
        g.Columns.Add("Cuadrilla", "CUADRILLA");

        decimal hours = settings.HorasPorJornada <= 0 ? 8m : settings.HorasPorJornada;
        decimal factor = settings.FactorProductividad <= 0 ? 1m : settings.FactorProductividad;

        foreach (var item in itemizado.Where(x => !x.EsTitulo))
        {
            var apu = apus.FirstOrDefault(a => string.Equals(a.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            decimal qty = apu?.CantidadPartida > 0 ? apu.CantidadPartida : Math.Max(1m, item.Cantidad);
            decimal hhUnit = apu?.HHUnitarias > 0 ? apu.HHUnitarias : (apu?.Recursos?.Sum(r => r.HHUnitarias) ?? 0m);
            decimal totalHh = hhUnit * qty;
            decimal jornadas = totalHh <= 0 ? 0 : totalHh / hours / factor;
            decimal costo = jornadas * settings.ValorJornadaUf;
            int idx = g.Rows.Add(item.Item, item.Descripcion, item.Unidad,
                qty.ToString("N2"), totalHh.ToString("N2"),
                jornadas.ToString("N2"), costo.ToString("N4"),
                apu?.CuadrillaBase ?? settings.CuadrillaDefault);
            if (totalHh <= 0) g.Rows[idx].DefaultCellStyle.ForeColor = AppTheme.Muted;
        }
        return g;
    }

    private static TextBox Input(string value, int width)
        => new() { Text = value ?? "", Width = width, Height = 28, Font = AppTheme.Fonts.Body(), BorderStyle = BorderStyle.FixedSingle, Margin = AppTheme.Pad(4, 12, 8, 4) };

    private static Label Caption(string text, int width)
        => new() { Text = text, Width = width, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted };

    private static Button MakeButton(string text, Color bg, Color fg)
        => new() { Text = text, AutoSize = true, BackColor = bg, ForeColor = fg, FlatStyle = FlatStyle.Flat, Font = AppTheme.Fonts.Table(FontStyle.Bold), Margin = AppTheme.Pad(4, 12, 0, 4), Height = AppTheme.Metrics.ButtonHeight };

    private static decimal ParseDecimal(string? text)
    {
        string raw = (text ?? "").Trim().Replace(',', '.');
        return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m;
    }
}
