using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class DashboardPage : IAppPageRenderer
{
    private readonly IShellHost host;
    private readonly Func<DashboardPageState> buildPageState;
    private readonly Func<FinalReviewSummary, IEnumerable<BudgetInconsistencia>?, Control>? buildPersistentAlertPanel;
    private readonly Func<Control>? buildRealtimeVarianceDashboardCard;
    private readonly Action<string, IReadOnlyList<decimal>, Color>? showMetricHistory;
    private readonly Action<FinalReviewIssue>? correctIssue;
    private readonly Action<Control>? applyTheme;

    private readonly ToolTip pageToolTip = new()
    {
        AutoPopDelay = 16000,
        InitialDelay = 450,
        ReshowDelay = 120,
        ShowAlways = true,
        IsBalloon = true,
        ToolTipIcon = ToolTipIcon.Info
    };

    private CancellationTokenSource? loadCts;

    public NavigationPage Page => NavigationPage.Dashboard;

    public DashboardPage(
        IShellHost host,
        Func<DashboardPageState> buildPageState,
        Func<FinalReviewSummary, IEnumerable<BudgetInconsistencia>?, Control>? buildPersistentAlertPanel = null,
        Func<Control>? buildRealtimeVarianceDashboardCard = null,
        Action<string, IReadOnlyList<decimal>, Color>? showMetricHistory = null,
        Action<FinalReviewIssue>? correctIssue = null,
        Action<Control>? applyTheme = null)
    {
        this.host = host;
        this.buildPageState = buildPageState;
        this.buildPersistentAlertPanel = buildPersistentAlertPanel;
        this.buildRealtimeVarianceDashboardCard = buildRealtimeVarianceDashboardCard;
        this.showMetricHistory = showMetricHistory;
        this.correctIssue = correctIssue;
        this.applyTheme = applyTheme;
    }

    public void Render()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = new CancellationTokenSource();

        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceSM),
            Margin = AppTheme.Pad(0)
        };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 144));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
        host.Workspace.Controls.Add(page);

        page.Controls.Add(BuildSkeleton("Revisando alertas..."), 0, 0);
        page.Controls.Add(BuildSkeleton("Calculando KPIs..."), 0, 1);
        page.Controls.Add(BuildSkeleton("Preparando ranking de partidas y materiales..."), 0, 2);
        page.Controls.Add(BuildSkeleton("Preparando análisis ejecutivo..."), 0, 3);

        var token = loadCts.Token;
        _ = LoadAsync(page, token);
    }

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
        if (page.IsDisposed || !string.Equals(host.CurrentPageKey, "Dashboard", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var state = await Task.Run(() => buildPageState(), cancellationToken);

            if (cancellationToken.IsCancellationRequested || page.IsDisposed || !string.Equals(host.CurrentPageKey, "Dashboard", StringComparison.OrdinalIgnoreCase))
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
            host.ReportError(ex, "Carga diferida del Dashboard");
        }
    }

    private void ApplyContent(TableLayoutPanel page, DashboardPageState dashboardState, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || page.IsDisposed || !string.Equals(host.CurrentPageKey, "Dashboard", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var cost = dashboardState.Cost;
            var review = dashboardState.Alerts;

            page.SuspendLayout();
            ClearControls(page);

            if (buildPersistentAlertPanel != null)
                page.Controls.Add(buildPersistentAlertPanel(review, cost.Inconsistencias), 0, 0);
            page.Controls.Add(BuildExecutiveKpiCards(cost, review), 0, 1);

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

            top.Controls.Add(BuildTopPartidasEjecutivoCard(cost), 0, 0);
            top.Controls.Add(BuildTopMaterialesCriticosCard(cost), 1, 0);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = AppTheme.Bg,
                Margin = AppTheme.Pad(0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            page.Controls.Add(bottom, 0, 3);

            bottom.Controls.Add(BuildAreaDistributionEjecutivoCard(cost), 0, 0);
            bottom.Controls.Add(BuildAlertasCriticasEjecutivoCard(review), 1, 0);
            bottom.Controls.Add(BuildSensitivityExecutiveCard(cost), 2, 0);
            if (buildRealtimeVarianceDashboardCard != null)
                bottom.Controls.Add(buildRealtimeVarianceDashboardCard(), 3, 0);
        }
        catch (Exception ex)
        {
            host.ReportError(ex, "Pintado del Dashboard");
        }
        finally
        {
            if (!page.IsDisposed) page.ResumeLayout(true);
            if (AppTheme.IsDarkMode && !page.IsDisposed)
                applyTheme?.Invoke(page);
        }
    }

    private Panel BuildExecutiveKpiCards(CostBreakdown cost, FinalReviewSummary review)
    {
        var itemizado = host.ProjectSession.Itemizado;
        int totalPartidas = itemizado.Count(x => !x.EsTitulo);
        int listas = CountPartidasListasEjecutivo(review, totalPartidas);
        decimal subida10 = CalculateExecutiveSensitivityTotal(cost, 10m);
        decimal impacto10 = cost.TotalVentaUf > 0m ? (subida10 - cost.TotalVentaUf) / cost.TotalVentaUf * 100m : 0m;
        string riesgo = ExecutiveRiskLabel(review, impacto10);

        var wrap = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(0, 0, 0, 4),
            Margin = AppTheme.Pad(0)
        };

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 6; i++)
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var cards = new List<(string Title, string Value, string Caption, Color Accent, bool Primary, string Help, List<decimal> Spark)>
        {
            ("TOTAL VENTA", FormatMoneyFromUf(cost.TotalVentaUf), "Valor comercial oficial", AppTheme.Blue, true,
                "Total venta calculado por BudgetEngine: costo directo + riesgo + gastos generales + utilidad - descuento + IVA si corresponde.",
                GetKpiHistoryValues("Venta", cost.TotalVentaUf)),
            ("COSTO DIRECTO", FormatMoneyFromUf(cost.CostoDirectoUf), "Materiales + MO + equipos", AppTheme.Navy, false,
                "Costo directo: materiales, mano de obra, equipos, subcontratos, herramientas, transporte y mermas.",
                GetKpiHistoryValues("CostoDirecto", cost.CostoDirectoUf)),
            ("MARGEN REAL", cost.MargenRealPct.ToString("N1") + "%", "Sobre precio de venta", AppTheme.Green, false,
                "Margen real = (Total venta - costo directo) / total venta. Mide la holgura real del presupuesto.",
                BuildSeedSparkValues(cost.MargenRealPct)),
            ($"{ProjectCurrencyLabel()} / m\u00b2", cost.UfM2 > 0m ? FormatMoneyFromUf(cost.UfM2) : "Configurar m\u00b2", "Costo comercial por superficie", AppTheme.Orange, false,
                "UF/m\u00b2 = total venta / metros cuadrados del proyecto. Debes configurar m\u00b2 en datos del proyecto.",
                GetKpiHistoryValues("UfM2", cost.UfM2)),
            ("PARTIDAS LISTAS", totalPartidas > 0 ? $"{listas:N0}/{totalPartidas:N0}" : "0/0", $"Confianza {review.ConfidencePct:N0}%", AppTheme.Blue, false,
                "Partidas listas seg\u00fan revisi\u00f3n final: sin vac\u00edos cr\u00edticos y con APU cuando corresponde.",
                BuildSeedSparkValues(listas)),
            ("RIESGO OFERTA", riesgo, $"+10% materiales: {impacto10:N1}%", RiskColor(riesgo), false,
                "Riesgo de oferta combina cr\u00edticos del checklist, advertencias y sensibilidad ante alza de materiales.",
                BuildSeedSparkValues(Math.Abs(impacto10))),
        };

        for (int i = 0; i < cards.Count; i++)
        {
            var k = cards[i];
            row.Controls.Add(ExecutiveKpiCard(k.Title, k.Value, k.Caption, k.Accent, k.Primary, k.Help, k.Spark), i, 0);
        }

        wrap.Controls.Add(row);
        return wrap;
    }

    private Panel ExecutiveKpiCard(string title, string value, string caption, Color accent, bool primary, string help, List<decimal> sparkValues)
    {
        Color bg = primary ? AppTheme.Navy : AppTheme.Panel;
        Color main = primary ? Color.White : AppTheme.TextDark;
        Color muted = primary ? Color.FromArgb(178, 199, 224) : AppTheme.Muted;

        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 12, 14, 10),
            BackColor = bg
        };

        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(AppTheme.Bg);

            if (card.Width < 8 || card.Height < 8)
                return;

            var shadowRect = new Rectangle(4, 6, Math.Max(1, card.Width - 10), Math.Max(1, card.Height - 12));
            var rect = new Rectangle(1, 1, Math.Max(1, card.Width - 7), Math.Max(1, card.Height - 9));
            int glassRadius = Math.Max(2, Math.Min(18, Math.Min(rect.Width, rect.Height) / 2));

            using var shadowPath = RoundedRect(shadowRect, glassRadius);
            using var shadow = new SolidBrush(primary ? Color.FromArgb(42, 0, 18, 45) : Color.FromArgb(24, 16, 30, 55));
            e.Graphics.FillPath(shadow, shadowPath);

            using var path = RoundedRect(rect, glassRadius);
            Color top = primary ? Color.FromArgb(28, 75, 132) : Color.FromArgb(246, AppTheme.Panel);
            Color bottom = primary ? AppTheme.Navy : AppTheme.Panel;
            using var fill = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical);
            using var border = new Pen(primary ? Color.FromArgb(95, 190, 220, 255) : Color.FromArgb(155, AppTheme.Border), 1.15F);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);

            using var sheenPath = RoundedRect(new Rectangle(rect.X + 1, rect.Y + 1, Math.Max(1, rect.Width - 2), Math.Max(10, rect.Height / 2)), glassRadius);
            using var sheen = new SolidBrush(primary ? Color.FromArgb(22, Color.White) : Color.FromArgb(45, Color.White));
            e.Graphics.FillPath(sheen, sheenPath);

            using var accentBrush = new LinearGradientBrush(
                new Rectangle(rect.X, rect.Y, 5, Math.Max(1, rect.Height)),
                Color.FromArgb(235, accent),
                Color.FromArgb(125, accent),
                LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(accentBrush, rect.X, rect.Y + 10, 5, Math.Max(1, rect.Height - 20));

            Rectangle spark = new Rectangle(Math.Max(18, card.Width - 106), Math.Max(52, card.Height - 42), 78, 24);
            AppTheme.DrawSparkline(e.Graphics, spark, sparkValues, accent, primary ? Color.FromArgb(32, Color.White) : Color.FromArgb(22, accent));
        };

        var titleLbl = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = muted,
            BackColor = Color.Transparent,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        };
        bool isConfigValue = IsKpiConfigurationMessage(value);
        var valueLbl = new Label
        {
            Text = value,
            Tag = value,
            Dock = DockStyle.Top,
            Height = isConfigValue ? 52 : 44,
            ForeColor = main,
            BackColor = Color.Transparent,
            Font = isConfigValue ? AppTheme.Fonts.Body(FontStyle.Bold) : AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = !isConfigValue,
            UseMnemonic = false
        };
        valueLbl.SizeChanged += (_, _) => ApplyResponsiveKpiValueLabel(valueLbl, centerText: false);
        var capLbl = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            ForeColor = muted,
            BackColor = Color.Transparent,
            Font = AppTheme.Fonts.Caption(FontStyle.Regular),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        };

        card.Controls.Add(capLbl);
        card.Controls.Add(valueLbl);
        card.Controls.Add(titleLbl);
        pageToolTip.SetToolTip(card, help);
        if (showMetricHistory != null)
            BindClickRecursive(card, (_, _) => showMetricHistory(title, sparkValues, accent));
        return card;
    }

    private static bool IsKpiConfigurationMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return value.Contains("Configurar", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m\u00b2", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m2", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyResponsiveKpiValueLabel(Label label, bool centerText)
    {
        if (label == null || label.IsDisposed) return;

        string raw = label.Tag as string ?? label.Text ?? string.Empty;
        bool isConfigMessage = IsKpiConfigurationMessage(raw);
        int availableWidth = Math.Max(1, label.ClientSize.Width - label.Padding.Horizontal - 2);

        label.TextAlign = centerText ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
        label.AutoEllipsis = !isConfigMessage;

        if (isConfigMessage && raw.Contains(' '))
        {
            Size bodySize = TextRenderer.MeasureText(
                raw,
                AppTheme.Fonts.Body(FontStyle.Bold),
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (bodySize.Width > availableWidth)
            {
                label.Text = raw.Replace(" ", Environment.NewLine);
                label.Font = AppTheme.Fonts.MutedText(FontStyle.Bold);
                label.AutoEllipsis = false;
                return;
            }
        }

        label.Text = raw;

        Font[] candidates = isConfigMessage
            ? new[]
            {
                AppTheme.Fonts.Body(FontStyle.Bold),
                AppTheme.Fonts.MutedText(FontStyle.Bold),
                AppTheme.Fonts.Table(FontStyle.Bold),
                AppTheme.Fonts.Micro(FontStyle.Bold)
            }
            : new[]
            {
                AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                AppTheme.Fonts.Body(FontStyle.Bold),
                AppTheme.Fonts.MutedText(FontStyle.Bold),
                AppTheme.Fonts.Table(FontStyle.Bold)
            };

        label.Font = candidates[^1];
        foreach (Font font in candidates)
        {
            Size textSize = TextRenderer.MeasureText(
                raw,
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (textSize.Width <= availableWidth)
            {
                label.Font = font;
                break;
            }
        }
    }

    private Panel BuildTopPartidasEjecutivoCard(CostBreakdown cost)
    {
        var card = Card("TOP 10 PARTIDAS M\u00c1S CARAS", "Pareto ejecutivo: identifica d\u00f3nde se concentra el costo");
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Item", "\u00cdTEM");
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

        var rows = GetExecutivePartidaCosts(cost).Take(10).ToList();
        decimal total = Math.Max(0m, rows.Sum(x => x.TotalUf));
        decimal acumulado = 0m;
        foreach (var row in rows)
        {
            acumulado += row.TotalUf;
            decimal pct = total > 0m ? row.TotalUf / total : 0m;
            decimal accPct = total > 0m ? acumulado / total : 0m;
            int idx = grid.Rows.Add(row.Item, row.Partida, FormatMoneyFromUf(row.TotalUf), pct.ToString("P1"), accPct.ToString("P1"));
            if (accPct <= 0.80m)
                grid.Rows[idx].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin partidas valorizadas todav\u00eda", "-", "-", "-");

        return card;
    }

    private Panel BuildTopMaterialesCriticosCard(CostBreakdown cost)
    {
        var card = Card("TOP 10 MATERIALES CR\u00cdTICOS", "Materiales que m\u00e1s mueven el precio y deben confirmarse con proveedor");
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Codigo", "C\u00d3DIGO");
        grid.Columns.Add("Descripcion", "DESCRIPCI\u00d3N");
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

        foreach (var m in GetExecutiveMaterialCosts(cost).Take(10))
            grid.Rows.Add(m.Codigo, m.Descripcion, m.Unidad, FormatQty(m.Cantidad), FormatMoneyFromUf(m.TotalUf));

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin materiales valorizados todav\u00eda", "-", "-", "-");

        return card;
    }

    private Panel BuildAreaDistributionEjecutivoCard(CostBreakdown cost)
    {
        var card = Card("DISTRIBUCI\u00d3N POR \u00c1REA", "Costo directo agrupado por \u00e1rea / sector del proyecto");
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Area", "\u00c1REA");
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
        var card = Card("ALERTAS CR\u00cdTICAS PARA OFERTAR", "Qu\u00e9 falta corregir antes de enviar al cliente");
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Nivel", "NIVEL");
        grid.Columns.Add("Problema", "PROBLEMA");
        grid.Columns.Add("Accion", "ACCI\u00d3N RECOMENDADA");
        grid.Columns[0].Width = 84;
        grid.Columns[1].Width = 260;
        grid.Columns[2].Width = 330;
        card.Controls.Add(grid);
        grid.BringToFront();

        foreach (var issue in review.Issues
                     .OrderBy(x => x.Severity == FinalReviewSeverity.Blocker ? 0 : x.Severity == FinalReviewSeverity.Critical ? 1 : x.Severity == FinalReviewSeverity.Warning ? 2 : 3)
                     .Take(8))
        {
            string nivel = issue.Severity == FinalReviewSeverity.Blocker ? "BLOQUEANTE" : issue.Severity == FinalReviewSeverity.Critical ? "CR\u00cdTICO" : issue.Severity == FinalReviewSeverity.Warning ? "REVISAR" : "INFO";
            int idx = grid.Rows.Add(nivel, issue.Problem, issue.Recommendation);
            grid.Rows[idx].Tag = issue;
            grid.Rows[idx].DefaultCellStyle.ForeColor = issue.Severity == FinalReviewSeverity.Blocker || issue.Severity == FinalReviewSeverity.Critical ? AppTheme.Red : issue.Severity == FinalReviewSeverity.Warning ? AppTheme.Orange : AppTheme.TextDark;
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("OK", "Sin hallazgos bloqueantes", "Puedes pasar a oferta PDF / Excel");

        if (correctIssue != null)
        {
            grid.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && grid.Rows[e.RowIndex].Tag is FinalReviewIssue issue)
                    correctIssue(issue);
            };
        }

        return card;
    }

    private Panel BuildSensitivityExecutiveCard(CostBreakdown cost)
    {
        var card = Card("CURVA DE SENSIBILIDAD", "Impacto en total venta si los materiales suben o bajan");
        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        var capturedCost = cost;
        panel.Paint += (_, e) => DrawExecutiveSensitivityCurve(panel, capturedCost, e);
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private void DrawExecutiveSensitivityCurve(Control c, CostBreakdown cost, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(AppTheme.Panel);
        decimal[] pcts = { -10m, -5m, 0m, 5m, 10m, 15m, 20m };
        var values = pcts.Select(p => new { Pct = p, Total = CalculateExecutiveSensitivityTotal(cost, p) }).ToList();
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
        g.DrawString("TOTAL VENTA SEG\u00daN VARIACI\u00d3N MATERIAL", titleFont, textBrush, 16, 12);

        var chart = new Rectangle(28, 58, Math.Max(120, c.Width - 56), Math.Max(80, c.Height - 116));
        using var axisPen = new Pen(AppTheme.Border, 1F);
        g.DrawLine(axisPen, chart.Left, chart.Bottom, chart.Right, chart.Bottom);
        g.DrawLine(axisPen, chart.Left, chart.Top, chart.Left, chart.Bottom);

        decimal min = values.Min(x => x.Total);
        decimal max = values.Max(x => x.Total);
        if (max == min) max = min + 1m;

        PointF[] points = values.Select((v, i) =>
        {
            float x = chart.Left + chart.Width * i / Math.Max(1, values.Count - 1);
            float y = chart.Bottom - (float)((v.Total - min) / (max - min)) * chart.Height;
            return new PointF(x, y);
        }).ToArray();

        using var linePen = new Pen(AppTheme.Blue, 2.4F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (points.Length >= 2) g.DrawLines(linePen, points);
        using var dot = new SolidBrush(AppTheme.Blue);
        for (int i = 0; i < points.Length; i++)
        {
            g.FillEllipse(dot, points[i].X - 3.5F, points[i].Y - 3.5F, 7, 7);
            g.DrawString(pcts[i].ToString("+0;-0;0") + "%", smallFont, mutedBrush, points[i].X - 14, chart.Bottom + 8);
        }

        decimal total10 = CalculateExecutiveSensitivityTotal(cost, 10m);
        decimal delta10 = total10 - cost.TotalVentaUf;
        string text = $"+10% materiales = {FormatMoneyFromUf(total10)}  ({(cost.TotalVentaUf > 0m ? delta10 / cost.TotalVentaUf : 0m):P1})";
        g.DrawString(text, smallFont, textBrush, 16, c.Height - 32);
    }

    private decimal CalculateExecutiveSensitivityTotal(CostBreakdown cost, decimal materialVariationPct)
    {
        var project = host.ProjectSession.ProjectInfo;
        decimal riesgoPct = project.RiesgoPct;
        decimal gastosGeneralesPct = project.GastosGeneralesPct;
        decimal utilidadPct = project.UtilidadPct;
        decimal descuentoPct = project.DescuentoPct;
        decimal ivaPct = project.IvaPct;
        bool incluirIvaEnTotal = project.IncluirIvaEnTotal;

        decimal materialAjustado = cost.MaterialesUf * (1m + materialVariationPct / 100m);
        decimal directo = Math.Max(0m, cost.CostoDirectoUf - cost.MaterialesUf + materialAjustado);
        decimal riesgo = directo * Math.Max(0m, riesgoPct) / 100m;
        decimal baseCosto = directo + riesgo;
        decimal gg = baseCosto * Math.Max(0m, gastosGeneralesPct) / 100m;
        decimal subtotal = baseCosto + gg;
        decimal utilidad = subtotal * Math.Max(0m, utilidadPct) / 100m;
        decimal bruto = subtotal + utilidad;
        decimal descuento = bruto * Math.Max(0m, descuentoPct) / 100m;
        decimal neto = Math.Max(0m, bruto - descuento);
        decimal iva = neto * (ivaPct <= 0m ? 19m : ivaPct) / 100m;
        return incluirIvaEnTotal ? neto + iva : neto;
    }

    private int CountPartidasListasEjecutivo(FinalReviewSummary review, int totalPartidas)
    {
        if (totalPartidas <= 0) return 0;
        int pendientes = review.EmptyPartidas + review.MissingApus;
        return Math.Max(0, totalPartidas - pendientes);
    }

    private string ExecutiveRiskLabel(FinalReviewSummary review, decimal impactoMaterial10Pct)
    {
        if (review.CriticalCount > 0 || impactoMaterial10Pct >= 5m) return "ALTO";
        if (review.WarningCount > 0 || impactoMaterial10Pct >= 2.5m) return "MEDIO";
        return "BAJO";
    }

    private Color RiskColor(string risk) => risk switch
    {
        "ALTO" => AppTheme.Red,
        "MEDIO" => AppTheme.Orange,
        _ => AppTheme.Green
    };

    private sealed class ExecutivePartidaCost
    {
        public string Item { get; set; } = "";
        public string Partida { get; set; } = "";
        public decimal TotalUf { get; set; }
    }

    private sealed class ExecutiveMaterialCost
    {
        public string Codigo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal Cantidad { get; set; }
        public decimal TotalUf { get; set; }
    }

    private List<ExecutivePartidaCost> GetExecutivePartidaCosts(CostBreakdown cost)
    {
        var itemizado = host.ProjectSession.Itemizado;
        var items = itemizado
            .Where(i => !i.EsTitulo)
            .ToDictionary(i => i.Id, i => i, StringComparer.OrdinalIgnoreCase);

        return cost.Origenes
            .Where(x => x.TotalUf > 0m)
            .GroupBy(x => string.IsNullOrWhiteSpace(x.ItemId) ? (x.Codigo + "|" + x.Descripcion) : x.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                string item = "-";
                string partida = ShortLabel(g.First().Descripcion, 80);
                if (!string.IsNullOrWhiteSpace(g.First().ItemId) && items.TryGetValue(g.First().ItemId, out var it))
                {
                    item = string.IsNullOrWhiteSpace(it.Item) ? "-" : it.Item;
                    partida = string.IsNullOrWhiteSpace(it.Descripcion) ? partida : it.Descripcion;
                }
                return new ExecutivePartidaCost
                {
                    Item = item,
                    Partida = partida,
                    TotalUf = g.Sum(x => x.TotalUf)
                };
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private List<ExecutiveMaterialCost> GetExecutiveMaterialCosts(CostBreakdown cost)
    {
        return (cost.MaterialesCriticos ?? new List<MaterialCostTotal>())
            .Where(x => x.TotalUf > 0m)
            .Select(x => new ExecutiveMaterialCost
            {
                Codigo = string.IsNullOrWhiteSpace(x.Codigo) ? "APU" : x.Codigo,
                Descripcion = string.IsNullOrWhiteSpace(x.Descripcion) ? "Material sin descripci\u00f3n" : x.Descripcion,
                Unidad = x.Unidad ?? "",
                Cantidad = x.Cantidad,
                TotalUf = x.TotalUf
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private List<decimal> BuildSeedSparkValues(decimal currentValue)
    {
        decimal seed = currentValue == 0m ? 1m : Math.Abs(currentValue);
        return new List<decimal>
        {
            seed * 0.92m,
            seed * 0.96m,
            seed * 0.94m,
            seed * 1.01m,
            seed * 0.98m,
            seed * 1.03m,
            currentValue
        };
    }

    private List<decimal> GetKpiHistoryValues(string metricKey, decimal currentValue)
    {
        return host.Services.BudgetKpi.GetHistoryValues(metricKey, currentValue, host.ProjectSession.Versiones);
    }

    private Panel Card(string title, string subtitle = "")
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoEllipsis = true
        };
        p.Controls.Add(lbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(320, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                AutoEllipsis = true
            };
            p.Controls.Add(sub);
            p.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
                sub.Width = Math.Max(80, p.ClientSize.Width - 36);
            };
        }
        else
        {
            p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        }
        return p;
    }

    private static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.BorderSoft,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowTemplate = { Height = 26 },
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32
        };
        AppTheme.ApplyProfessionalGridTheme(g);
        return g;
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

    private static GraphicsPath RoundedRect(Rectangle b, int radius)
        => AppTheme.RoundedRect(b, radius);

    private static void BindClickRecursive(Control root, EventHandler handler)
    {
        root.Click += handler;
        foreach (Control child in root.Controls)
            BindClickRecursive(child, handler);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        var project = host.ProjectSession.ProjectInfo;
        return host.Services.CurrencyConversion.FormatMoneyFromUf(uf, project.MonedaPresupuesto, project.ValorUfClp, project.TipoCambioUsdClp);
    }

    private string ProjectCurrencyLabel()
    {
        string label = (host.ProjectSession.ProjectInfo.MonedaPresupuesto ?? "").Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(label) ? "UF" : label;
    }

    private static string FormatQty(decimal v) => v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");

    private static string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "\u2026";
    }
}
