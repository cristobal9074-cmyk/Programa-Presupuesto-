using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class DashboardWorkspacePage : WorkspacePageBase
{
    private readonly DashboardPageDeps _deps;

    private readonly ToolTip pageToolTip = new()
    {
        AutoPopDelay = 16000,
        InitialDelay = 450,
        ReshowDelay = 120,
        ShowAlways = true,
        IsBalloon = false,
        BackColor = AppTheme.Panel,
        ForeColor = AppTheme.TextDark
    };

    private CancellationTokenSource? loadCts;
    private TableLayoutPanel _root = null!;

    private BudgetProjectSession Project => _deps.Session;
    private ICurrencyConversionService CurrencyConversion => _deps.CurrencyConversion;
    private IDashboardServices DashboardServices => _deps.DashboardServices;

    public override NavigationPage Page => NavigationPage.Dashboard;

    public DashboardWorkspacePage(DashboardPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceSM),
            Margin = AppTheme.Pad(0)
        };
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 144));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
        Controls.Add(_root);
    }

    public override void OnNavigatedTo() => RefreshContent();

    public override void OnNavigatedFrom()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = null;
    }

    private void RefreshContent()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();

        ClearControls(_root);
        _root.Controls.Add(BuildSkeleton("Revisando alertas..."), 0, 0);
        _root.Controls.Add(BuildSkeleton("Calculando KPIs..."), 0, 1);
        _root.Controls.Add(BuildSkeleton("Preparando ranking de partidas y materiales..."), 0, 2);
        _root.Controls.Add(BuildSkeleton("Preparando análisis ejecutivo..."), 0, 3);

        _ = LoadAsync(_root, loadCts.Token);
    }

    private bool IsStale(CancellationToken cancellationToken, Control page)
        => cancellationToken.IsCancellationRequested || page.IsDisposed || IsDisposed;

    private static Panel BuildSkeleton(string text)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(16)
        };
        panel.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        };
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        });
        return panel;
    }

    private async Task LoadAsync(TableLayoutPanel page, CancellationToken cancellationToken)
    {
        if (IsStale(cancellationToken, page))
            return;

        try
        {
            var state = await Task.Run(() => DashboardServices.BuildPageState(), cancellationToken);

            if (IsStale(cancellationToken, page))
                return;

            if (page.InvokeRequired)
            {
                page.BeginInvoke(new Action(() => ApplyContent(page, state, cancellationToken)));
                return;
            }

            ApplyContent(page, state, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Carga diferida del Dashboard", showUser: false);
        }
    }

    private void ApplyContent(TableLayoutPanel page, DashboardPageState dashboardState, CancellationToken cancellationToken)
    {
        if (IsStale(cancellationToken, page))
            return;

        try
        {
            var cost = dashboardState.Cost;
            var review = dashboardState.Alerts;
            var executive = dashboardState.Executive;

            page.SuspendLayout();
            ClearControls(page);

            page.Controls.Add(DashboardServices.BuildAlertPanel(review, cost.Inconsistencias), 0, 0);
            page.Controls.Add(BuildExecutiveKpiCards(executive), 0, 1);

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Bg,
                Margin = AppTheme.Pad(0)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            page.Controls.Add(top, 0, 2);

            top.Controls.Add(BuildTopPartidasEjecutivoCard(executive.TopPartidas), 0, 0);
            top.Controls.Add(BuildTopMaterialesCriticosCard(executive.TopMateriales), 1, 0);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = AppTheme.Bg,
                Margin = AppTheme.Pad(0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            page.Controls.Add(bottom, 0, 3);

            bottom.Controls.Add(BuildAreaDistributionEjecutivoCard(cost), 0, 0);
            bottom.Controls.Add(BuildAlertasCriticasEjecutivoCard(review), 1, 0);
            bottom.Controls.Add(BuildSensitivityExecutiveCard(cost, executive), 2, 0);
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Pintado del Dashboard", showUser: false);
        }
        finally
        {
            if (!page.IsDisposed) page.ResumeLayout(true);
        }
    }

    private Panel BuildExecutiveKpiCards(DashboardExecutiveViewModel executive)
        => DashboardKpiCardFactory.BuildRow(
            executive.Kpis,
            pageToolTip,
            kpi => DashboardKpiCardFactory.FormatKpiValue(kpi, FormatMoneyFromUf));

    private Panel BuildTopPartidasEjecutivoCard(IReadOnlyList<DashboardExecutivePartidaRow> rows)
    {
        var card = DashboardSectionCardFactory.Create("TOP 10 PARTIDAS MÁS CARAS", "Pareto ejecutivo: identifica dónde se concentra el costo");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Item", "ÍTEM");
        grid.Columns.Add("Partida", "PARTIDA");
        grid.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        grid.Columns.Add("Pct", "% COSTO");
        grid.Columns.Add("Acum", "% ACUM.");
        grid.Columns[0].Width = 82;
        grid.Columns[1].Width = 330;
        grid.Columns[2].Width = 120;
        grid.Columns[3].Width = 80;
        grid.Columns[4].Width = 80;
        card.Controls.Add(grid);
        grid.BringToFront();

        var topRows = rows.Take(10).ToList();
        decimal total = Math.Max(0m, topRows.Sum(x => x.TotalUf));
        decimal acumulado = 0m;
        foreach (var row in topRows)
        {
            acumulado += row.TotalUf;
            decimal pct = total > 0m ? row.TotalUf / total : 0m;
            decimal accPct = total > 0m ? acumulado / total : 0m;
            int idx = grid.Rows.Add(row.Item, row.Partida, FormatMoneyFromUf(row.TotalUf), pct.ToString("P1"), accPct.ToString("P1"));
            if (accPct <= 0.80m)
                grid.Rows[idx].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin partidas valorizadas todavía", "-", "-", "-");

        return card;
    }

    private Panel BuildTopMaterialesCriticosCard(IReadOnlyList<DashboardExecutiveMaterialRow> rows)
    {
        var card = DashboardSectionCardFactory.Create("TOP 10 MATERIALES CRÍTICOS", "Materiales que más mueven el precio y deben confirmarse con proveedor");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Codigo", "CÓDIGO");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("Unidad", "UN");
        grid.Columns.Add("Cantidad", "CANT.");
        grid.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        grid.Columns[0].Width = 90;
        grid.Columns[1].Width = 280;
        grid.Columns[2].Width = 48;
        grid.Columns[3].Width = 72;
        grid.Columns[4].Width = 112;
        card.Controls.Add(grid);
        grid.BringToFront();

        foreach (var m in rows.Take(10))
            grid.Rows.Add(m.Codigo, m.Descripcion, m.Unidad, FormatQty(m.Cantidad), FormatMoneyFromUf(m.TotalUf));

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin materiales valorizados todavía", "-", "-", "-");

        return card;
    }

    private Panel BuildAreaDistributionEjecutivoCard(CostBreakdown cost)
    {
        var card = DashboardSectionCardFactory.Create("DISTRIBUCIÓN POR ÁREA", "Costo directo agrupado por área / sector del proyecto");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Area", "ÁREA");
        grid.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        grid.Columns.Add("Pct", "%");
        grid.Columns[0].Width = 210;
        grid.Columns[1].Width = 120;
        grid.Columns[2].Width = 70;
        card.Controls.Add(grid);
        grid.BringToFront();

        var areas = cost.Origenes
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Area = g.Key, TotalUf = g.Sum(x => x.TotalUf) })
            .OrderByDescending(x => x.TotalUf)
            .Take(12)
            .ToList();
        decimal total = areas.Sum(x => x.TotalUf);
        foreach (var a in areas)
        {
            decimal pct = total > 0m ? a.TotalUf / total : 0m;
            grid.Rows.Add(a.Area, FormatMoneyFromUf(a.TotalUf), pct.ToString("P1"));
        }
        if (grid.Rows.Count == 0)
            grid.Rows.Add("General", "Sin datos", "-");
        return card;
    }

    private Panel BuildAlertasCriticasEjecutivoCard(FinalReviewSummary review)
    {
        var card = DashboardSectionCardFactory.Create("ALERTAS CRÍTICAS PARA OFERTAR", "Qué falta corregir antes de enviar al cliente");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Nivel", "NIVEL");
        grid.Columns.Add("Problema", "PROBLEMA");
        grid.Columns.Add("Accion", "ACCIÓN RECOMENDADA");
        grid.Columns[0].Width = 84;
        grid.Columns[1].Width = 260;
        grid.Columns[2].Width = 330;
        card.Controls.Add(grid);
        grid.BringToFront();

        foreach (var issue in review.Issues
                     .OrderBy(x => x.Severity == FinalReviewSeverity.Blocker ? 0 : x.Severity == FinalReviewSeverity.Critical ? 1 : x.Severity == FinalReviewSeverity.Warning ? 2 : 3)
                     .Take(8))
        {
            string nivel = issue.Severity == FinalReviewSeverity.Blocker ? "BLOQUEANTE" : issue.Severity == FinalReviewSeverity.Critical ? "CRÍTICO" : issue.Severity == FinalReviewSeverity.Warning ? "REVISAR" : "INFO";
            int idx = grid.Rows.Add(nivel, issue.Problem, issue.Recommendation);
            grid.Rows[idx].Tag = issue;
            grid.Rows[idx].DefaultCellStyle.ForeColor = issue.Severity == FinalReviewSeverity.Blocker || issue.Severity == FinalReviewSeverity.Critical ? AppTheme.Red : issue.Severity == FinalReviewSeverity.Warning ? AppTheme.Orange : AppTheme.TextDark;
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("OK", "Sin hallazgos bloqueantes", "Puedes pasar a oferta PDF / Excel");

        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is FinalReviewIssue issue)
                DashboardServices.CorrectIssue(issue);
        };

        return card;
    }

    private Panel BuildSensitivityExecutiveCard(CostBreakdown cost, DashboardExecutiveViewModel executive)
    {
        var card = DashboardSectionCardFactory.Create("CURVA DE SENSIBILIDAD", "Impacto en total venta si los materiales suben o bajan");
        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        var capturedCost = cost;
        var capturedExecutive = executive;
        panel.Paint += (_, e) => DrawExecutiveSensitivityCurve(panel, capturedCost, capturedExecutive, e);
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private void DrawExecutiveSensitivityCurve(Control c, CostBreakdown cost, DashboardExecutiveViewModel executive, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(AppTheme.Panel);
        var values = executive.SensitivityCurve;
        if (values.Count == 0 || cost.TotalVentaUf <= 0m)
        {
            var f = AppTheme.Fonts.Caption();
            using var b = new SolidBrush(AppTheme.Muted);
            g.DrawString("Sin presupuesto valorizado para simular.", f, b, 16, 20);
            return;
        }

        var titleFont = AppTheme.Fonts.Body(FontStyle.Bold);
        var smallFont = AppTheme.Fonts.Micro();
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        using var mutedBrush = new SolidBrush(AppTheme.Muted);
        g.DrawString("TOTAL VENTA SEGÚN VARIACIÓN MATERIAL", titleFont, textBrush, 16, 12);

        var chart = new Rectangle(28, 58, Math.Max(120, c.Width - 56), Math.Max(80, c.Height - 116));
        using var axisPen = new Pen(AppTheme.Border, 1F);
        g.DrawLine(axisPen, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
        g.DrawLine(axisPen, chart.Left, chart.Top, chart.Left, chart.Bottom);

        decimal min = values.Min(x => x.TotalVentaUf);
        decimal max = values.Max(x => x.TotalVentaUf);
        if (max == min) max = min + 1m;

        PointF[] points = values.Select((v, i) =>
        {
            float x = chart.Left + chart.Width * i / Math.Max(1, values.Count - 1);
            float y = chart.Bottom - (float)((v.TotalVentaUf - min) / (max - min)) * chart.Height;
            return new PointF(x, y);
        }).ToArray();

        using var linePen = new Pen(AppTheme.Blue, 2.4F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (points.Length >= 2) g.DrawLines(linePen, points);
        using var dot = new SolidBrush(AppTheme.Blue);
        for (int i = 0; i < points.Length; i++)
        {
            g.FillEllipse(dot, points[i].X - 3.5F, points[i].Y - 3.5F, 7, 7);
            g.DrawString(values[i].MaterialVariationPct.ToString("+0;-0;0") + "%", smallFont, mutedBrush, points[i].X - 14, chart.Bottom + 8);
        }

        var point10 = values.FirstOrDefault(v => v.MaterialVariationPct == 10m);
        decimal total10 = point10?.TotalVentaUf ?? cost.TotalVentaUf;
        decimal delta10 = total10 - cost.TotalVentaUf;
        string text = $"+10% materiales = {FormatMoneyFromUf(total10)}  ({(cost.TotalVentaUf > 0m ? delta10 / cost.TotalVentaUf : 0m):P1})";
        g.DrawString(text, smallFont, textBrush, 16, c.Height - 32);
    }

    private static void ClearControls(Control? parent)
    {
        if (parent == null || parent.IsDisposed) return;
        parent.SuspendLayout();
        while (parent.Controls.Count > 0)
        {
            var c = parent.Controls[0];
            parent.Controls.RemoveAt(0);
            c.Dispose();
        }
        parent.ResumeLayout(false);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        var project = Project.ProjectInfo;
        return CurrencyConversion.FormatMoneyFromUf(uf, project.MonedaPresupuesto, project.ValorUfClp, project.TipoCambioUsdClp);
    }

    private string ProjectCurrencyLabel()
    {
        string label = (Project.ProjectInfo.MonedaPresupuesto ?? "").Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(label) ? "UF" : label;
    }

    private static string FormatQty(decimal v) => v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");
}
