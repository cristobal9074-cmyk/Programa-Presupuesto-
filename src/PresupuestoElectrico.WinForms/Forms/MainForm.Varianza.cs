using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string WorkflowDraft = "Borrador";
    private const string WorkflowReview = "En revisión";
    private const string WorkflowApproved = "Aprobado";

    // ── Página Varianza ──────────────────────────────────────────────────────
    private void ShowVariancePanelPage()
    {
        var card = CleanCard("PANEL DE VARIANZA EN TIEMPO REAL", "Presupuesto base vs actual por área/partida con semáforo configurable");
        workspace.Controls.Add(card);

        var page = new VarianzaPage(
            Itemizado,
            Cubicacion,
            BudgetVersions,
            RealCosts,
            _prefs.BudgetVarianceAlertThresholdPct,
            services.BudgetVariance,
            navigate: Navigate,
            showAlertsConfig: ShowProactiveAlertsConfig);
        page.Dock = DockStyle.Fill;
        card.Controls.Add(page);
        page.BringToFront();
    }

    // ── Página Mano de Obra por Jornada ─────────────────────────────────────
    private void ShowLaborByDayPage()
    {
        var card = CleanCard("MANO DE OBRA POR JORNADA", "Convierte HH/APU en jornadas, cuadrillas y duración estimada por partida");
        workspace.Controls.Add(card);

        var page = new ManoObraJornadaPage(
            Itemizado,
            Apus,
            LaborDaySettings,
            saveSettings: _ =>
            {
                MarkProjectDirty("mano_obra_jornada");
                Navigate("ManoObraJornada");
            });
        page.Dock = DockStyle.Fill;
        card.Controls.Add(page);
        page.BringToFront();
    }

    // ── Página Precios Vencidos ──────────────────────────────────────────────
    private void ShowPriceExpiryAlertsPage()
    {
        var card = CleanCard("ALERTA DE VENCIMIENTO DE PRECIO", "Detecta materiales con precio antiguo y permite ajustar umbrales por proyecto");
        workspace.Controls.Add(card);

        var page = new PreciosVencidosPage(
            Materiales,
            ProjectInfo.PriceExpiryWarningDays,
            ProjectInfo.PriceExpiryCriticalDays,
            saveThresholds: (w, c) =>
            {
                ProjectInfo.PriceExpiryWarningDays = w;
                ProjectInfo.PriceExpiryCriticalDays = c;
                MarkProjectDirty("alerta_vencimiento_precio");
                Navigate("PreciosVencidos");
            });
        page.Dock = DockStyle.Fill;
        card.Controls.Add(page);
        page.BringToFront();
    }

    // ── Card del Dashboard ───────────────────────────────────────────────────
    private Control BuildRealtimeVarianceDashboardCard()
    {
        decimal threshold = _prefs.BudgetVarianceAlertThresholdPct <= 0m ? 8m : _prefs.BudgetVarianceAlertThresholdPct;
        var summary = services.BudgetVariance.Analyze(Itemizado, Cubicacion, BudgetVersions, RealCosts, threshold);

        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14)
        };
        panel.Paint += (_, e) => DrawCard(panel, e.Graphics);
        panel.Cursor = Cursors.Hand;
        panel.Click += (_, _) => Navigate("Varianza");

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(root);

        Color varColor = VarianceColor(summary.DeltaActualVsBasePct, threshold);
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "VARIANZA", Font = AppTheme.Fonts.Micro(FontStyle.Bold), ForeColor = AppTheme.Muted, BackColor = Color.Transparent }, 0, 0);
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = summary.DeltaActualVsBasePct.ToString("+0.0;-0.0;0.0") + "%", Font = AppTheme.Fonts.Title(FontStyle.Bold), ForeColor = varColor, BackColor = Color.Transparent }, 0, 1);
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{FormatUfDelta(summary.DeltaActualVsBaseUf)} vs base · {summary.Estado}", Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.TextDark, BackColor = Color.Transparent }, 0, 2);
        root.Controls.Add(BuildVarianceBar(summary, threshold), 0, 3);
        return panel;
    }

    private Control BuildVarianceBar(BudgetVarianceSummary summary, decimal threshold)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        p.Paint += (_, e) =>
        {
            var r = new Rectangle(4, p.Height / 2 - 5, Math.Max(10, p.Width - 8), 10);
            using var bg = new SolidBrush(Color.FromArgb(234, 240, 248));
            e.Graphics.FillRectangle(bg, r);
            decimal pct = Math.Min(100m, Math.Abs(summary.DeltaActualVsBasePct));
            int w = (int)(r.Width * pct / 100m);
            using var fg = new SolidBrush(VarianceColor(summary.DeltaActualVsBasePct, threshold));
            e.Graphics.FillRectangle(fg, new Rectangle(r.Left, r.Top, Math.Max(4, w), r.Height));
        };
        return p;
    }


    private BudgetVarianceSummary AnalyzeVariance()
    {
        decimal threshold = _prefs.BudgetVarianceAlertThresholdPct <= 0m ? 8m : _prefs.BudgetVarianceAlertThresholdPct;
        return services.BudgetVariance.Analyze(Itemizado, Cubicacion, BudgetVersions, RealCosts, threshold);
    }

    private static Color VarianceColor(decimal pct, decimal threshold)
    {
        threshold = threshold <= 0m ? 8m : threshold;
        if (Math.Abs(pct) >= threshold) return AppTheme.Red;
        if (Math.Abs(pct) >= threshold * 0.55m) return AppTheme.Orange;
        return AppTheme.Green;
    }
}
