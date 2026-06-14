using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Panel de varianza en tiempo real: presupuesto base vs actual por partida.
/// </summary>
public sealed class VarianzaPage : UserControl
{
    private readonly List<ItemizadoRow> itemizado;
    private readonly List<CubicacionRow> cubicacion;
    private readonly List<BudgetVersionRow> versions;
    private readonly List<RealCostRow> realCosts;
    private readonly decimal thresholdPct;
    private readonly BudgetVarianceService varianceService;
    private readonly Action<string> navigate;
    private readonly Action showAlertsConfig;

    public VarianzaPage(
        List<ItemizadoRow> itemizado,
        List<CubicacionRow> cubicacion,
        List<BudgetVersionRow> versions,
        List<RealCostRow> realCosts,
        decimal thresholdPct,
        BudgetVarianceService varianceService,
        Action<string> navigate,
        Action showAlertsConfig)
    {
        this.itemizado = itemizado;
        this.cubicacion = cubicacion;
        this.versions = versions;
        this.realCosts = realCosts;
        this.thresholdPct = thresholdPct <= 0m ? 8m : thresholdPct;
        this.varianceService = varianceService;
        this.navigate = navigate;
        this.showAlertsConfig = showAlertsConfig;

        BackColor = Color.White;
        Font = AppTheme.Fonts.Table();
        Build();
    }

    private void Build()
    {
        var summary = varianceService.Analyze(itemizado, cubicacion, versions, realCosts, thresholdPct);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        root.Controls.Add(BuildSummaryStrip(summary), 0, 0);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White, WrapContents = false };
        var config = MakeButton("Configurar umbrales", Color.White, AppTheme.Navy);
        var alerts = MakeButton("Ver alertas", AppTheme.Navy, Color.White);
        config.Click += (_, _) => showAlertsConfig();
        alerts.Click += (_, _) => navigate("AlertasProactivas");
        actions.Controls.Add(config);
        actions.Controls.Add(alerts);
        root.Controls.Add(actions, 0, 1);

        var grid = BuildGrid();
        foreach (var row in summary.Rows)
        {
            int idx = grid.Rows.Add(
                row.Estado,
                row.Item,
                row.Descripcion,
                row.PresupuestoBaseUf.ToString("N2", CultureInfo.CurrentCulture),
                row.PresupuestoActualUf.ToString("N2", CultureInfo.CurrentCulture),
                row.DesviacionVsBaseUf.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture),
                row.DesviacionVsBasePct.ToString("+0.0;-0.0;0.0", CultureInfo.CurrentCulture) + "%");
            var c = VarianceColor(row.DesviacionVsBasePct);
            grid.Rows[idx].Cells["Estado"].Style.BackColor = c;
            grid.Rows[idx].Cells["Estado"].Style.ForeColor = Color.White;
        }
        root.Controls.Add(grid, 0, 2);
    }

    private Control BuildSummaryStrip(BudgetVarianceSummary summary)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0)
        };
        for (int i = 0; i < 4; i++) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        panel.Controls.Add(MiniMetric("BASE", Uf(summary.BaseUf), "Primera versión guardada", AppTheme.Navy), 0, 0);
        panel.Controls.Add(MiniMetric("ACTUAL", Uf(summary.ActualUf), "Cubicación vigente", AppTheme.Blue), 1, 0);
        panel.Controls.Add(MiniMetric("DELTA", UfDelta(summary.DeltaActualVsBaseUf), $"{summary.DeltaActualVsBasePct:+0.0;-0.0;0.0}% vs base", VarianceColor(summary.DeltaActualVsBasePct)), 2, 0);
        panel.Controls.Add(MiniMetric("ESTADO", summary.Estado, $"Umbral {thresholdPct:N1}%", summary.Estado == "Alerta" ? AppTheme.Red : AppTheme.Green), 3, 0);
        return panel;
    }

    private Control MiniMetric(string title, string value, string caption, Color accent)
    {
        var p = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(250, 252, 255), Margin = AppTheme.Pad(AppTheme.SpaceXS), Padding = AppTheme.Pad(12) };
        p.Paint += (_, e) => { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using var pen = new Pen(AppTheme.Border); using var path = AppTheme.RoundedRect(new Rectangle(0, 0, p.Width - 1, p.Height - 1), 8); e.Graphics.DrawPath(pen, path); };
        p.Controls.Add(new Label { Dock = DockStyle.Top, Height = 20, Text = title, Font = AppTheme.Fonts.Micro(FontStyle.Bold), ForeColor = AppTheme.Muted, BackColor = Color.Transparent });
        p.Controls.Add(new Label { Dock = DockStyle.Fill, Text = value, Font = AppTheme.Fonts.Title(FontStyle.Bold), ForeColor = accent, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft });
        p.Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 22, Text = caption, Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted, BackColor = Color.Transparent, AutoEllipsis = true });
        return p;
    }

    private Color VarianceColor(decimal pct)
    {
        if (Math.Abs(pct) >= thresholdPct) return AppTheme.Red;
        if (Math.Abs(pct) >= thresholdPct * 0.55m) return AppTheme.Orange;
        return AppTheme.Green;
    }

    private static DataGridView BuildGrid()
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
        g.Columns.Add("Item", "ITEM");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Base", "BASE UF");
        g.Columns.Add("Actual", "ACTUAL UF");
        g.Columns.Add("Delta", "DELTA UF");
        g.Columns.Add("Pct", "DELTA %");
        g.Columns["Estado"].Width = 90;
        g.Columns["Item"].Width = 80;
        g.Columns["Descripcion"].Width = 420;
        return g;
    }

    private static Button MakeButton(string text, Color bg, Color fg)
    {
        return new Button
        {
            Text = text,
            AutoSize = true,
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 4, 8, 4),
            Height = AppTheme.Metrics.ButtonHeight
        };
    }

    private static string Uf(decimal v) => v.ToString("#,0.##", CultureInfo.CurrentCulture) + " UF";
    private static string UfDelta(decimal v) => v.ToString("+#,0.##;-#,0.##;0", CultureInfo.CurrentCulture) + " UF";
}
