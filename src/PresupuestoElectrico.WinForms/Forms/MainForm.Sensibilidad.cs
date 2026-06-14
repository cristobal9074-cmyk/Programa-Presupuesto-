using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private DataGridView gridSensibilidadEscenarios = new();
    private DataGridView gridSensibilidadAreas = new();
    private TrackBar? trackSensibilidadMaterial = null;
    private NumericUpDown? numSensibilidadMaterial = null;
    private Label? lblSensibilidadTituloResultado = null;
    private Label? lblSensibilidadTotalVenta = null;
    private Label? lblSensibilidadDelta = null;
    private Label? lblSensibilidadDirecto = null;
    private Label? lblSensibilidadMaterial = null;
    private Label? lblSensibilidadGgUtilidad = null;
    private Panel? panelSensibilidadChart = null;
    private decimal sensitivityMaterialPct = 10m;
    private readonly decimal[] sensitivityDefaultScenarios = new decimal[] { -10m, -5m, 0m, 5m, 10m, 15m, 20m, 30m, 40m };

    private void ShowSensibilidad()
    {
        ClearWorkspaceControls();

        var card = CleanCard(
            "07 · ANÁLISIS DE SENSIBILIDAD",
            "Simula alzas o bajas de materiales y mide el impacto en costo directo, GG, utilidad y total venta");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = Color.White,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 122));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        card.Controls.Add(root);
        root.BringToFront();

        var header = BuildSensitivityHeader();
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        root.Controls.Add(BuildSensitivitySliderCard(), 0, 1);
        root.Controls.Add(BuildSensitivityResultCard(), 1, 1);

        var scenariosCard = CleanCard("ESCENARIOS", "Tabla rápida para discutir riesgo de precios antes de enviar oferta");
        gridSensibilidadEscenarios = MakeGrid();
        gridSensibilidadEscenarios.Dock = DockStyle.Fill;
        gridSensibilidadEscenarios.ReadOnly = true;
        gridSensibilidadEscenarios.AllowUserToAddRows = false;
        gridSensibilidadEscenarios.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridSensibilidadEscenarios.CellFormatting += (_, e) => FormatSensitivityScenarioCell(e);
        scenariosCard.Controls.Add(gridSensibilidadEscenarios);
        gridSensibilidadEscenarios.BringToFront();
        root.Controls.Add(scenariosCard, 0, 2);

        var chartCard = CleanCard("CURVA DE IMPACTO", "Cómo cambia el total venta según % de variación de materiales");
        panelSensibilidadChart = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        panelSensibilidadChart.Paint += DrawSensitivityCurve;
        chartCard.Controls.Add(panelSensibilidadChart);
        panelSensibilidadChart.BringToFront();
        root.Controls.Add(chartCard, 1, 2);

        var areaCard = CleanCard("IMPACTO POR ÁREA", "Áreas más expuestas a variación de materiales");
        gridSensibilidadAreas = MakeGrid();
        gridSensibilidadAreas.Dock = DockStyle.Fill;
        gridSensibilidadAreas.ReadOnly = true;
        gridSensibilidadAreas.AllowUserToAddRows = false;
        gridSensibilidadAreas.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        areaCard.Controls.Add(gridSensibilidadAreas);
        gridSensibilidadAreas.BringToFront();
        root.Controls.Add(areaCard, 0, 3);
        root.SetColumnSpan(areaCard, 2);

        RefreshSensitivityAnalysis();
    }

    private Control BuildSensitivityHeader()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0, 0, 0, 12)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));

        var totals = GetProjectTotals();
        var cost = GetCostBreakdown();
        decimal matPct = totals.Total > 0m ? totals.Material / totals.Total : 0m;

        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Simulación profesional de riesgo de materiales\nAjusta el slider y revisa cuánto cambia el número final antes de presentar la oferta.",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(8, 0, 0, 0)
        };
        panel.Controls.Add(title, 0, 0);
        panel.Controls.Add(SensitivityKpiCard("Materiales base", FormatMoneyFromUf(totals.Material), $"{matPct:P1} del costo directo", AppTheme.Blue), 1, 0);
        panel.Controls.Add(SensitivityKpiCard("M.O. base", FormatMoneyFromUf(totals.ManoObra), "No se ajusta en este escenario", AppTheme.Green), 2, 0);
        panel.Controls.Add(SensitivityKpiCard("Total venta base", FormatMoneyFromUf(cost.Venta), $"GG {gastosGeneralesPct:N1}% · Utilidad {utilidadPct:N1}%", AppTheme.Navy), 3, 0);
        panel.Controls.Add(SensitivityKpiCard("UF / m² base", cost.UfM2 > 0 ? FormatMoneyFromUf(cost.UfM2) : "Sin m²", metrosCuadrados > 0 ? $"m² {metrosCuadrados:N0}" : "Configurar en proyecto", AppTheme.Orange), 4, 0);
        return panel;
    }

    private Panel SensitivityKpiCard(string title, string value, string caption, Color accent)
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = AppTheme.Pad(14, 10, 14, 8),
            Margin = AppTheme.Pad(5, 0, 5, 0)
        };
        p.Paint += (_, e) =>
        {
            DrawProjectSoftCard(p, e.Graphics);
            using var brush = new SolidBrush(accent);
            e.Graphics.FillRectangle(brush, 0, 0, 4, p.Height);
        };

        var lTitle = new Label { Dock = DockStyle.Top, Height = 22, Text = title, ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.BodySmall(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var lValue = new Label { Dock = DockStyle.Top, Height = 32, Text = value, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var lCaption = new Label { Dock = DockStyle.Fill, Text = caption, ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Caption(), TextAlign = ContentAlignment.TopLeft };
        p.Controls.Add(lCaption);
        p.Controls.Add(lValue);
        p.Controls.Add(lTitle);

        var tip = new ToolTip { AutomaticDelay = 250, AutoPopDelay = 9000 };
        tip.SetToolTip(p, "Los valores base se calculan con la cubicación actual y los porcentajes de GG/utilidad configurados en Datos del proyecto.");
        return p;
    }

    private Control BuildSensitivitySliderCard()
    {
        var card = CleanCard("SIMULADOR", "Materiales suben o bajan X% respecto del precio actual");

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = Color.White,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(layout);
        layout.BringToFront();

        lblSensibilidadTituloResultado = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Si los materiales suben 10%, el total venta queda en —",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblSensibilidadTituloResultado, 0, 0);
        layout.SetColumnSpan(lblSensibilidadTituloResultado, 3);

        var minLabel = new Label { Dock = DockStyle.Fill, Text = "-30%", ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleRight, Font = AppTheme.Fonts.Body(FontStyle.Bold) };
        layout.Controls.Add(minLabel, 0, 1);

        trackSensibilidadMaterial = new TrackBar
        {
            Dock = DockStyle.Fill,
            Minimum = -30,
            Maximum = 50,
            TickFrequency = 5,
            LargeChange = 5,
            SmallChange = 1,
            Value = (int)Math.Max(-30, Math.Min(50, sensitivityMaterialPct))
        };
        trackSensibilidadMaterial.ValueChanged += (_, _) =>
        {
            sensitivityMaterialPct = trackSensibilidadMaterial.Value;
            if (numSensibilidadMaterial != null && !numSensibilidadMaterial.IsDisposed && numSensibilidadMaterial.Value != sensitivityMaterialPct)
                numSensibilidadMaterial.Value = sensitivityMaterialPct;
            RefreshSensitivityAnalysis();
        };
        layout.Controls.Add(trackSensibilidadMaterial, 1, 1);

        numSensibilidadMaterial = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Minimum = -30,
            Maximum = 50,
            DecimalPlaces = 0,
            Increment = 1,
            Value = sensitivityMaterialPct,
            TextAlign = HorizontalAlignment.Right,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold)
        };
        numSensibilidadMaterial.ValueChanged += (_, _) =>
        {
            sensitivityMaterialPct = numSensibilidadMaterial.Value;
            if (trackSensibilidadMaterial != null && !trackSensibilidadMaterial.IsDisposed && trackSensibilidadMaterial.Value != (int)sensitivityMaterialPct)
                trackSensibilidadMaterial.Value = (int)sensitivityMaterialPct;
            RefreshSensitivityAnalysis();
        };
        layout.Controls.Add(numSensibilidadMaterial, 2, 1);

        var note = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Uso recomendado: simular 5%, 10%, 15%, 20% y 30% para decidir colchón de riesgo, renegociar validez de oferta o congelar precios con proveedor.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(note, 0, 2);
        layout.SetColumnSpan(note, 3);

        var tip = new ToolTip { AutomaticDelay = 250, AutoPopDelay = 10000 };
        tip.SetToolTip(trackSensibilidadMaterial, "Modifica solamente el costo de materiales. Mano de obra, GG y utilidad se mantienen según configuración del proyecto.");
        tip.SetToolTip(numSensibilidadMaterial, "Puedes ingresar el porcentaje exacto de alza o baja de materiales.");
        return card;
    }

    private Control BuildSensitivityResultCard()
    {
        var card = CleanCard("RESULTADO DEL ESCENARIO", "Lectura inmediata para decisión comercial");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Color.White,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        card.Controls.Add(layout);
        layout.BringToFront();

        lblSensibilidadTotalVenta = SensitivityResultLabel("TOTAL VENTA NUEVO", "—", AppTheme.Navy);
        lblSensibilidadDelta = SensitivityResultLabel("DELTA VS BASE", "—", AppTheme.Orange);
        lblSensibilidadDirecto = SensitivityResultLabel("COSTO DIRECTO", "—", AppTheme.Blue);
        lblSensibilidadMaterial = SensitivityResultLabel("MATERIAL AJUSTADO", "—", AppTheme.Green);
        lblSensibilidadGgUtilidad = SensitivityResultLabel("GG + UTILIDAD", "—", AppTheme.Muted);
        var btnReset = ActionButton("Volver a 0%", Color.White, AppTheme.Navy, 116);
        btnReset.Click += (_, _) =>
        {
            sensitivityMaterialPct = 0m;
            if (numSensibilidadMaterial != null) numSensibilidadMaterial.Value = 0m;
            if (trackSensibilidadMaterial != null) trackSensibilidadMaterial.Value = 0;
            RefreshSensitivityAnalysis();
        };

        layout.Controls.Add(lblSensibilidadTotalVenta, 0, 0);
        layout.Controls.Add(lblSensibilidadDelta, 1, 0);
        layout.Controls.Add(lblSensibilidadDirecto, 0, 1);
        layout.Controls.Add(lblSensibilidadMaterial, 1, 1);
        layout.Controls.Add(lblSensibilidadGgUtilidad, 0, 2);
        layout.Controls.Add(btnReset, 1, 2);
        return card;
    }

    private Label SensitivityResultLabel(string title, string value, Color accent)
    {
        var label = new Label
        {
            Dock = DockStyle.Fill,
            Text = title + "\n" + value,
            ForeColor = accent,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(8, 0, 8, 0)
        };
        var tip = new ToolTip { AutomaticDelay = 250, AutoPopDelay = 9000 };
        tip.SetToolTip(label, "Cálculo dinámico: materiales ajustados + mano de obra + gastos generales + utilidad.");
        return label;
    }

    private void RefreshSensitivityAnalysis()
    {
        try
        {
            decimal pct = sensitivityMaterialPct;
            var baseCost = GetCostBreakdown();
            var current = services.SensitivityAnalysis.Calculate(Cubicacion, Apus, Itemizado, pct, CurrentBudgetSettings());
            current.DeltaVentaUf = current.TotalVentaUf - baseCost.Venta;
            current.DeltaVentaPct = baseCost.Venta != 0m ? current.DeltaVentaUf / baseCost.Venta * 100m : 0m;

            if (lblSensibilidadTituloResultado != null)
                lblSensibilidadTituloResultado.Text = $"Si los materiales {(pct >= 0 ? "suben" : "bajan")} {Math.Abs(pct):N0}%, el total venta queda en {FormatMoneyFromUf(current.TotalVentaUf)}";

            if (lblSensibilidadTotalVenta != null)
                lblSensibilidadTotalVenta.Text = "TOTAL VENTA NUEVO\n" + FormatMoneyFromUf(current.TotalVentaUf);

            if (lblSensibilidadDelta != null)
            {
                string sign = current.DeltaVentaUf >= 0 ? "+" : "";
                lblSensibilidadDelta.Text = $"DELTA VS BASE\n{sign}{FormatMoneyFromUf(current.DeltaVentaUf)} · {sign}{current.DeltaVentaPct:N2}%";
                lblSensibilidadDelta.ForeColor = current.DeltaVentaUf >= 0 ? AppTheme.Orange : AppTheme.Green;
            }

            if (lblSensibilidadDirecto != null)
                lblSensibilidadDirecto.Text = "COSTO DIRECTO\n" + FormatMoneyFromUf(current.CostoDirectoUf);

            if (lblSensibilidadMaterial != null)
                lblSensibilidadMaterial.Text = "MATERIAL AJUSTADO\n" + FormatMoneyFromUf(current.MaterialNuevoUf);

            if (lblSensibilidadGgUtilidad != null)
                lblSensibilidadGgUtilidad.Text = "GG + UTILIDAD\n" + FormatMoneyFromUf(current.GastosGeneralesUf + current.UtilidadUf);

            RefreshSensitivityScenarioGrid();
            RefreshSensitivityAreaGrid();
            panelSensibilidadChart?.Invalidate();
            status.Text = $"Sensibilidad: materiales {pct:+0;-0;0}% · venta {FormatMoneyFromUf(current.TotalVentaUf)}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar análisis de sensibilidad", showUser: false);
        }
    }

    private void RefreshSensitivityScenarioGrid()
    {
        if (gridSensibilidadEscenarios == null || gridSensibilidadEscenarios.IsDisposed) return;

        var scenarios = BuildSensitivityScenarioList();
        gridSensibilidadEscenarios.Columns.Clear();
        gridSensibilidadEscenarios.Rows.Clear();
        gridSensibilidadEscenarios.Columns.Add("Pct", "MAT. %");
        gridSensibilidadEscenarios.Columns.Add("Material", $"MATERIAL {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("Directo", $"DIRECTO {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("GG", $"GG {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("Utilidad", $"UTILIDAD {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("Venta", $"TOTAL VENTA {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("Delta", $"DELTA {ProjectCurrencyLabel()}");
        gridSensibilidadEscenarios.Columns.Add("DeltaPct", "DELTA %");
        gridSensibilidadEscenarios.Columns.Add("Estado", "ESTADO");

        foreach (DataGridViewColumn col in gridSensibilidadEscenarios.Columns)
        {
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.DefaultCellStyle.Font = AppTheme.Fonts.BodySmall();
        }

        gridSensibilidadEscenarios.Columns["Pct"].Width = 75;
        gridSensibilidadEscenarios.Columns["Estado"].Width = 120;
        gridSensibilidadEscenarios.Columns["Venta"].Width = 130;
        gridSensibilidadEscenarios.Columns["Delta"].Width = 115;
        gridSensibilidadEscenarios.Columns["Material"].Width = 115;
        gridSensibilidadEscenarios.Columns["Directo"].Width = 115;
        gridSensibilidadEscenarios.Columns["GG"].Width = 90;
        gridSensibilidadEscenarios.Columns["Utilidad"].Width = 95;
        gridSensibilidadEscenarios.Columns["DeltaPct"].Width = 82;

        foreach (var row in scenarios)
        {
            int idx = gridSensibilidadEscenarios.Rows.Add(
                row.MaterialVariationPct.ToString("+0;-0;0", CultureInfo.CurrentCulture) + "%",
                FormatMoneyNumber(row.MaterialNuevoUf),
                FormatMoneyNumber(row.CostoDirectoUf),
                FormatMoneyNumber(row.GastosGeneralesUf),
                FormatMoneyNumber(row.UtilidadUf),
                FormatMoneyNumber(row.TotalVentaUf),
                FormatMoneyNumber(row.DeltaVentaUf),
                row.DeltaVentaPct.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture) + "%",
                row.Estado);
            gridSensibilidadEscenarios.Rows[idx].Tag = row;

            if (Math.Abs(row.MaterialVariationPct - sensitivityMaterialPct) < 0.01m)
            {
                gridSensibilidadEscenarios.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(235, 243, 254);
                gridSensibilidadEscenarios.Rows[idx].DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
            }
        }
    }

    private string FormatMoneyNumber(decimal uf)
    {
        return ConvertUfToProjectCurrency(uf).ToString(ProjectCurrencyNumberFormat(), CultureInfo.CurrentCulture);
    }

    private void FormatSensitivityScenarioCell(DataGridViewCellFormattingEventArgs e)
    {
        if (gridSensibilidadEscenarios == null || e.CellStyle == null || e.RowIndex < 0 || e.ColumnIndex < 0 || gridSensibilidadEscenarios.Rows[e.RowIndex].Tag is not SensitivityScenarioRow row) return;
        var style = e.CellStyle;
        if (gridSensibilidadEscenarios.Columns[e.ColumnIndex].Name is "Delta" or "DeltaPct")
            style.ForeColor = row.DeltaVentaUf >= 0 ? AppTheme.Orange : AppTheme.Green;
        if (gridSensibilidadEscenarios.Columns[e.ColumnIndex].Name == "Estado")
        {
            style.ForeColor = row.Estado == "Alto impacto" ? AppTheme.Red : row.Estado == "Revisar oferta" ? AppTheme.Orange : AppTheme.Green;
            style.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
        }
    }

    private void RefreshSensitivityAreaGrid()
    {
        if (gridSensibilidadAreas == null || gridSensibilidadAreas.IsDisposed) return;

        var rows = services.SensitivityAnalysis.BuildAreaImpact(Cubicacion, Apus, Itemizado, sensitivityMaterialPct, CurrentBudgetSettings());
        gridSensibilidadAreas.Columns.Clear();
        gridSensibilidadAreas.Rows.Clear();
        gridSensibilidadAreas.Columns.Add("Area", "ÁREA");
        gridSensibilidadAreas.Columns.Add("Material", $"MATERIAL BASE {ProjectCurrencyLabel()}");
        gridSensibilidadAreas.Columns.Add("Base", $"VENTA BASE {ProjectCurrencyLabel()}");
        gridSensibilidadAreas.Columns.Add("Nuevo", $"VENTA NUEVA {ProjectCurrencyLabel()}");
        gridSensibilidadAreas.Columns.Add("Delta", $"DELTA {ProjectCurrencyLabel()}");
        gridSensibilidadAreas.Columns.Add("DeltaPct", "DELTA %");

        gridSensibilidadAreas.Columns["Area"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        foreach (DataGridViewColumn col in gridSensibilidadAreas.Columns)
        {
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            if (col.Name != "Area")
            {
                col.Width = 135;
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }

        foreach (var row in rows.Take(100))
        {
            int idx = gridSensibilidadAreas.Rows.Add(
                row.Area,
                FormatMoneyNumber(row.MaterialBaseUf),
                FormatMoneyNumber(row.TotalVentaBaseUf),
                FormatMoneyNumber(row.TotalVentaNuevoUf),
                FormatMoneyNumber(row.DeltaVentaUf),
                row.DeltaVentaPct.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture) + "%");
            gridSensibilidadAreas.Rows[idx].Cells["Delta"].Style.ForeColor = row.DeltaVentaUf >= 0 ? AppTheme.Orange : AppTheme.Green;
            gridSensibilidadAreas.Rows[idx].Cells["DeltaPct"].Style.ForeColor = row.DeltaVentaUf >= 0 ? AppTheme.Orange : AppTheme.Green;
        }

        if (rows.Count == 0)
        {
            int idx = gridSensibilidadAreas.Rows.Add("Sin cubicación valorizada", "", "", "", "", "");
            gridSensibilidadAreas.Rows[idx].DefaultCellStyle.ForeColor = AppTheme.Muted;
        }
    }

    private List<SensitivityScenarioRow> BuildSensitivityScenarioList()
    {
        var pcts = sensitivityDefaultScenarios.Concat(new[] { sensitivityMaterialPct }).Distinct().OrderBy(x => x).ToList();
        return services.SensitivityAnalysis.BuildScenarios(Cubicacion, Apus, Itemizado, pcts, CurrentBudgetSettings());
    }

    private void DrawSensitivityCurve(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);

        var scenarios = BuildSensitivityScenarioList().OrderBy(x => x.MaterialVariationPct).ToList();
        var titleFont = AppTheme.Fonts.Body(FontStyle.Bold);
        var smallFont = AppTheme.Fonts.Caption();
        using var dark = new SolidBrush(AppTheme.TextDark);
        using var muted = new SolidBrush(AppTheme.Muted);
        e.Graphics.DrawString("Total venta según variación de materiales", titleFont, dark, 18, 16);

        if (scenarios.Count == 0 || scenarios.All(x => x.TotalVentaUf == 0m))
        {
            e.Graphics.DrawString("Sin cubicación valorizada para simular.", smallFont, muted, 18, 46);
            return;
        }

        var plot = new Rectangle(50, 54, Math.Max(100, c.Width - 82), Math.Max(100, c.Height - 96));
        decimal minX = scenarios.Min(x => x.MaterialVariationPct);
        decimal maxX = scenarios.Max(x => x.MaterialVariationPct);
        decimal minY = scenarios.Min(x => x.TotalVentaUf);
        decimal maxY = scenarios.Max(x => x.TotalVentaUf);
        if (minX == maxX) { minX -= 1m; maxX += 1m; }
        if (minY == maxY) { minY *= 0.95m; maxY *= 1.05m; }
        if (minY == maxY) { minY = 0m; maxY = 1m; }

        using var gridPen = new Pen(Color.FromArgb(232, 236, 245));
        using var axisPen = new Pen(AppTheme.Border);
        using var linePen = new Pen(AppTheme.Blue, 2.4F);
        using var selectedBrush = new SolidBrush(AppTheme.Orange);
        using var pointBrush = new SolidBrush(AppTheme.Blue);

        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Bottom - i * plot.Height / 4;
            e.Graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            decimal val = minY + (maxY - minY) * i / 4m;
            e.Graphics.DrawString(FormatMoneyFromUfCompact(val), smallFont, muted, 4, y - 7);
        }
        e.Graphics.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        e.Graphics.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

        PointF? prev = null;
        foreach (var s in scenarios)
        {
            float x = plot.Left + (float)((s.MaterialVariationPct - minX) / (maxX - minX) * plot.Width);
            float y = plot.Bottom - (float)((s.TotalVentaUf - minY) / (maxY - minY) * plot.Height);
            var pt = new PointF(x, y);
            if (prev.HasValue) e.Graphics.DrawLine(linePen, prev.Value, pt);
            prev = pt;
        }

        foreach (var s in scenarios)
        {
            float x = plot.Left + (float)((s.MaterialVariationPct - minX) / (maxX - minX) * plot.Width);
            float y = plot.Bottom - (float)((s.TotalVentaUf - minY) / (maxY - minY) * plot.Height);
            bool selected = Math.Abs(s.MaterialVariationPct - sensitivityMaterialPct) < 0.01m;
            e.Graphics.FillEllipse(selected ? selectedBrush : pointBrush, x - (selected ? 5 : 3), y - (selected ? 5 : 3), selected ? 10 : 6, selected ? 10 : 6);
            if (selected)
            {
                string label = $"{s.MaterialVariationPct:+0;-0;0}% · {FormatMoneyFromUfCompact(s.TotalVentaUf)}";
                e.Graphics.DrawString(label, smallFont, dark, Math.Min(x + 8, plot.Right - 130), Math.Max(plot.Top + 2, y - 20));
            }
        }

        e.Graphics.DrawString($"{minX:+0;-0;0}%", smallFont, muted, plot.Left - 4, plot.Bottom + 7);
        e.Graphics.DrawString($"{maxX:+0;-0;0}%", smallFont, muted, plot.Right - 32, plot.Bottom + 7);
    }

    private void ExportClosedXmlSensibilidad(XLWorkbook wb)
    {
        var ws = wb.Worksheets.Add("07_SENSIBILIDAD");
        var baseCost = GetCostBreakdown();
        var current = services.SensitivityAnalysis.Calculate(Cubicacion, Apus, Itemizado, sensitivityMaterialPct, CurrentBudgetSettings());
        current.DeltaVentaUf = current.TotalVentaUf - baseCost.Venta;
        current.DeltaVentaPct = baseCost.Venta != 0m ? current.DeltaVentaUf / baseCost.Venta * 100m : 0m;

        ws.Cell(1, 1).Value = "07 · ANÁLISIS DE SENSIBILIDAD";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 16;
        ws.Range(1, 1, 1, 8).Merge();

        ws.Cell(3, 1).Value = "Proyecto";
        ws.Cell(3, 2).Value = ProjectTitle();
        ws.Cell(4, 1).Value = "Cliente";
        ws.Cell(4, 2).Value = currentClientName;
        ws.Cell(5, 1).Value = "Escenario actual materiales";
        ws.Cell(5, 2).Value = sensitivityMaterialPct / 100m;
        ws.Cell(5, 2).Style.NumberFormat.Format = "+0.00%;-0.00%;0.00%";
        ws.Cell(6, 1).Value = "Total venta base UF";
        ws.Cell(6, 2).Value = baseCost.Venta;
        ws.Cell(7, 1).Value = "Total venta escenario UF";
        ws.Cell(7, 2).Value = current.TotalVentaUf;
        ws.Cell(8, 1).Value = "Delta UF";
        ws.Cell(8, 2).Value = current.DeltaVentaUf;
        ws.Cell(9, 1).Value = "Delta %";
        ws.Cell(9, 2).Value = current.DeltaVentaPct / 100m;
        ws.Cell(9, 2).Style.NumberFormat.Format = "+0.00%;-0.00%;0.00%";

        int row = 12;
        string[] headers = { "Escenario materiales", "Material UF", "M.O. UF", "Costo directo UF", "GG UF", "Utilidad UF", "Total venta UF", "Delta UF", "Delta %", "Estado" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(row, i + 1).Value = headers[i];
            ws.Cell(row, i + 1).Style.Font.Bold = true;
            ws.Cell(row, i + 1).Style.Fill.BackgroundColor = XLColor.FromColor(AppTheme.Navy);
            ws.Cell(row, i + 1).Style.Font.FontColor = XLColor.White;
        }
        row++;

        foreach (var s in BuildSensitivityScenarioList())
        {
            ws.Cell(row, 1).Value = s.MaterialVariationPct / 100m;
            ws.Cell(row, 1).Style.NumberFormat.Format = "+0%;-0%;0%";
            ws.Cell(row, 2).Value = s.MaterialNuevoUf;
            ws.Cell(row, 3).Value = s.ManoObraUf;
            ws.Cell(row, 4).Value = s.CostoDirectoUf;
            ws.Cell(row, 5).Value = s.GastosGeneralesUf;
            ws.Cell(row, 6).Value = s.UtilidadUf;
            ws.Cell(row, 7).Value = s.TotalVentaUf;
            ws.Cell(row, 8).Value = s.DeltaVentaUf;
            ws.Cell(row, 9).Value = s.DeltaVentaPct / 100m;
            ws.Cell(row, 9).Style.NumberFormat.Format = "+0.00%;-0.00%;0.00%";
            ws.Cell(row, 10).Value = s.Estado;
            row++;
        }
        StyleClosedXmlTable(ws, 12, 1, Math.Max(12, row - 1), 10, "tbl_sensibilidad_escenarios");

        row += 2;
        ws.Cell(row, 1).Value = "Impacto por área";
        ws.Cell(row, 1).Style.Font.Bold = true;
        row++;
        string[] areaHeaders = { "Área", "Material base UF", "Venta base UF", "Venta nueva UF", "Delta UF", "Delta %" };
        for (int i = 0; i < areaHeaders.Length; i++)
        {
            ws.Cell(row, i + 1).Value = areaHeaders[i];
            ws.Cell(row, i + 1).Style.Font.Bold = true;
            ws.Cell(row, i + 1).Style.Fill.BackgroundColor = XLColor.FromColor(AppTheme.Blue);
            ws.Cell(row, i + 1).Style.Font.FontColor = XLColor.White;
        }
        int startArea = row;
        row++;
        foreach (var a in services.SensitivityAnalysis.BuildAreaImpact(Cubicacion, Apus, Itemizado, sensitivityMaterialPct, CurrentBudgetSettings()))
        {
            ws.Cell(row, 1).Value = a.Area;
            ws.Cell(row, 2).Value = a.MaterialBaseUf;
            ws.Cell(row, 3).Value = a.TotalVentaBaseUf;
            ws.Cell(row, 4).Value = a.TotalVentaNuevoUf;
            ws.Cell(row, 5).Value = a.DeltaVentaUf;
            ws.Cell(row, 6).Value = a.DeltaVentaPct / 100m;
            ws.Cell(row, 6).Style.NumberFormat.Format = "+0.00%;-0.00%;0.00%";
            row++;
        }
        StyleClosedXmlTable(ws, startArea, 1, Math.Max(startArea, row - 1), 6, "tbl_sensibilidad_areas");
        ws.Columns().AdjustToContents();
    }
}
