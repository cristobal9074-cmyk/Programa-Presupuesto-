using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowDashboard()
    {
        if (string.Equals(dashboardActivePanel, "Sensibilidad", StringComparison.OrdinalIgnoreCase))
        {
            ShowSensibilidad();
            return;
        }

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
        workspace.Controls.Add(page);

        // Hist.: carga diferida. La pantalla queda interactiva de inmediato y
        // los KPI pesados se pintan en el siguiente ciclo de UI usando cachés.
        page.Controls.Add(BuildDashboardSkeleton("Revisando alertas..."), 0, 0);
        page.Controls.Add(BuildDashboardSkeleton("Calculando KPIs..."), 0, 1);
        page.Controls.Add(BuildDashboardSkeleton("Preparando ranking de partidas y materiales..."), 0, 2);
        page.Controls.Add(BuildDashboardSkeleton("Preparando análisis ejecutivo..."), 0, 3);

        dashboardLoadCts?.Cancel();
        dashboardLoadCts?.Dispose();
        dashboardLoadCts = new CancellationTokenSource();
        _ = LoadDashboardAsync(page, projectSession.StateVersion, dashboardLoadCts.Token);
    }

    private async Task LoadDashboardAsync(TableLayoutPanel page, int requestedStateVersion, CancellationToken cancellationToken)
    {
        if (page.IsDisposed || !string.Equals(currentPage, "Dashboard", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var dashboardState = await Task.Run(
                () => dashboardPresenter.BuildPageState(projectSession.Data, projectSession.IsDirty, requestedStateVersion),
                cancellationToken);

            if (cancellationToken.IsCancellationRequested || page.IsDisposed || !string.Equals(currentPage, "Dashboard", StringComparison.OrdinalIgnoreCase))
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => ApplyDashboardContent(page, dashboardState, cancellationToken)));
                return;
            }

            ApplyDashboardContent(page, dashboardState, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Navegación del usuario: se canceló la carga diferida correctamente.
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Carga diferida del Dashboard", showUser: false);
        }
    }

    private void ApplyDashboardContent(TableLayoutPanel page, DashboardPageState dashboardState, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || page.IsDisposed || !string.Equals(currentPage, "Dashboard", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var dashboardCost = dashboardState.Cost;
            var dashboardReview = dashboardState.Alerts;

            page.SuspendLayout();
            ClearControls(page);

            page.Controls.Add(BuildPersistentAlertPanel(dashboardReview, dashboardCost.Inconsistencias), 0, 0);
            page.Controls.Add(BuildExecutiveKpiCards(dashboardCost, dashboardReview), 0, 1);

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

            top.Controls.Add(BuildTopPartidasEjecutivoCard(dashboardCost), 0, 0);
            top.Controls.Add(BuildTopMaterialesCriticosCard(dashboardCost), 1, 0);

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

            bottom.Controls.Add(BuildAreaDistributionEjecutivoCard(dashboardCost), 0, 0);
            bottom.Controls.Add(BuildAlertasCriticasEjecutivoCard(dashboardReview), 1, 0);
            bottom.Controls.Add(BuildSensitivityExecutiveCard(dashboardCost), 2, 0);
            bottom.Controls.Add(BuildRealtimeVarianceDashboardCard(), 3, 0);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Pintado del Dashboard", showUser: false);
        }
        finally
        {
            if (!page.IsDisposed) page.ResumeLayout(true);

            // Hist.: el contenido del dashboard se construye async tras la navegación, por lo
            // que el pase de tema por navegación no lo alcanza. Re-tematizar aquí en modo oscuro
            // evita paneles/tarjetas que quedaban blancos (varianza, etc.).
            if (AppTheme.IsDarkMode && !page.IsDisposed) ApplyCurrentVisualTheme(page);
        }
    }

    private Panel BuildDashboardSkeleton(string text)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(16)
        };
        panel.Paint += (_, e) => DrawCard(panel, e.Graphics);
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

    private Panel BuildDashboardKpiCards()
    {
        var fullCost = GetFullCostBreakdown();
        var totals = GetProjectTotals(fullCost);
        var cost = ToCostTuple(fullCost);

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
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var kpiModels = services.BudgetKpi.BuildDashboardKpis(cost.Venta, totals.Material, totals.ManoObra, cost.UfM2, metrosCuadrados > 0);
        Color[] backgrounds = { AppTheme.Navy, Color.White, Color.White, Color.White };
        Color[] accents = { AppTheme.Blue, AppTheme.Blue, AppTheme.Green, AppTheme.Orange };
        bool[] primary = { true, false, false, false };

        for (int i = 0; i < kpiModels.Count; i++)
        {
            var kpi = kpiModels[i];
            row.Controls.Add(DashboardKpiTrendCard(kpi.Title, kpi.MetricKey, kpi.CurrentValue, kpi.FormattedValue, kpi.Caption, backgrounds[i], accents[i], primary[i]), i, 0);
        }

        wrap.Controls.Add(row);
        return wrap;
    }


    private Panel BuildExecutiveKpiCards(CostBreakdown cost, FinalReviewSummary review)
    {
        int totalPartidas = Itemizado.Count(x => !x.EsTitulo);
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
            ($"{ProjectCurrencyLabel()} / m²", cost.UfM2 > 0m ? FormatMoneyFromUf(cost.UfM2) : "Configurar m²", "Costo comercial por superficie", AppTheme.Orange, false,
                "UF/m² = total venta / metros cuadrados del proyecto. Debes configurar m² en datos del proyecto.",
                GetKpiHistoryValues("UfM2", cost.UfM2)),
            ("PARTIDAS LISTAS", totalPartidas > 0 ? $"{listas:N0}/{totalPartidas:N0}" : "0/0", $"Confianza {review.ConfidencePct:N0}%", AppTheme.Blue, false,
                "Partidas listas según revisión final: sin vacíos críticos y con APU cuando corresponde.",
                BuildSeedSparkValues(listas)),
            ("RIESGO OFERTA", riesgo, $"+10% materiales: {impacto10:N1}%", RiskColor(riesgo), false,
                "Riesgo de oferta combina críticos del checklist, advertencias y sensibilidad ante alza de materiales.",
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
            DrawSparkline(e.Graphics, spark, sparkValues, accent, primary ? Color.FromArgb(32, Color.White) : Color.FromArgb(22, accent));
        };

        // VISUAL Hist.: las labels deben usar el mismo fondo real de la card.
        // Antes usaban AppTheme.Panel y dejaban parches blancos sobre las KPI primarias Navy.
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
        SetContextualToolTipRecursive(card, help);
        AddHelpGlyph(card, help, primary ? Color.White : AppTheme.Blue, Color.Transparent);
        BindClickRecursive(card, (_, _) => ShowDashboardMetricHistoryPanel(title, sparkValues, accent));
        return card;
    }

    // Hist.: algunos KPI muestran mensajes de acción en vez de montos, por ejemplo
    // "Configurar m²" cuando MetrosCuadrados todavía no está definido. Esos textos
    // deben reducir fuente y, en anchos muy pequeños/DPI alto, partirse en dos líneas
    // para no quedar truncados dentro de la card.
    private static bool IsKpiConfigurationMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return value.Contains("Configurar", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m²", StringComparison.OrdinalIgnoreCase)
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
        var card = Card("TOP 10 PARTIDAS MÁS CARAS", "Pareto ejecutivo: identifica dónde se concentra el costo");
        var grid = MakeGrid();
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
            grid.Rows.Add("-", "Sin partidas valorizadas todavía", "-", "-", "-");

        return card;
    }

    private Panel BuildTopMaterialesCriticosCard(CostBreakdown cost)
    {
        var card = Card("TOP 10 MATERIALES CRÍTICOS", "Materiales que más mueven el precio y deben confirmarse con proveedor");
        var grid = MakeGrid();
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

        foreach (var m in GetExecutiveMaterialCosts(cost).Take(10))
            grid.Rows.Add(m.Codigo, m.Descripcion, m.Unidad, FormatQty(m.Cantidad), FormatMoneyFromUf(m.TotalUf));

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin materiales valorizados todavía", "-", "-", "-");

        return card;
    }

    private Panel BuildAreaDistributionEjecutivoCard(CostBreakdown cost)
    {
        var card = Card("DISTRIBUCIÓN POR ÁREA", "Costo directo agrupado por área / sector del proyecto");
        var grid = MakeGrid();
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
        var card = Card("ALERTAS CRÍTICAS PARA OFERTAR", "Qué falta corregir antes de enviar al cliente");
        var grid = MakeGrid();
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
                CorrectFinalReviewIssue(issue);
        };

        return card;
    }

    private Panel BuildSensitivityExecutiveCard(CostBreakdown cost)
    {
        var card = Card("CURVA DE SENSIBILIDAD", "Impacto en total venta si los materiales suben o bajan");
        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        panel.Paint += (_, e) => DrawExecutiveSensitivityCurve(panel, cost, e);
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
        g.DrawString("TOTAL VENTA SEGÚN VARIACIÓN MATERIAL", titleFont, textBrush, 16, 12);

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
        var items = Itemizado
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
        // PERF Hist.: los materiales críticos vienen precomputados por BudgetEngine
        // en la misma pasada de GetFullCostBreakdown(). El Dashboard no vuelve a
        // recorrer Cubicación ni APUs para construir este top 10.
        return (cost.MaterialesCriticos ?? new List<MaterialCostTotal>())
            .Where(x => x.TotalUf > 0m)
            .Select(x => new ExecutiveMaterialCost
            {
                Codigo = string.IsNullOrWhiteSpace(x.Codigo) ? "APU" : x.Codigo,
                Descripcion = string.IsNullOrWhiteSpace(x.Descripcion) ? "Material sin descripción" : x.Descripcion,
                Unidad = x.Unidad ?? "",
                Cantidad = x.Cantidad,
                TotalUf = x.TotalUf
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private Panel DashboardKpiTrendCard(string title, string metricKey, decimal currentValue, string value, string caption, Color bg, Color accent, bool primary)
    {
        var history = GetKpiHistoryValues(metricKey, currentValue);
        var delta = GetKpiDelta(metricKey, currentValue);
        string deltaText = delta.HasValue ? FormatKpiDelta(delta.Value.Pct) : "Sin V anterior";
        string deltaCaption = delta.HasValue ? $"vs {delta.Value.Code}" : caption;

        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(16, 12, 16, 12),
            BackColor = bg
        };

        card.Paint += (_, e) =>
        {
            DrawKpiTrendCard(
                e.Graphics,
                card.ClientRectangle,
                title,
                value,
                deltaText,
                deltaCaption,
                history,
                bg,
                primary ? Color.White : AppTheme.TextDark,
                primary ? Color.FromArgb(160, 180, 210) : AppTheme.Muted,
                accent,
                delta?.Pct ?? 0m,
                primary);
        };

        string help = DashboardKpiHelpText(metricKey, title, currentValue);
        SetContextualToolTipRecursive(card, help);
        AddHelpGlyph(card, help, primary ? Color.White : AppTheme.Blue, primary ? AppTheme.Navy : Color.FromArgb(238, 245, 255));

        return card;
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

    private string FormatKpiUf(decimal uf) => services.BudgetKpi.FormatKpiUf(uf);

    private string FormatKpiDelta(decimal pct) => services.BudgetKpi.FormatKpiDelta(pct);

    private (decimal Pct, string Code)? GetKpiDelta(string metricKey, decimal currentValue)
    {
        return services.BudgetKpi.GetDelta(metricKey, currentValue, BudgetVersions);
    }

    private List<decimal> GetKpiHistoryValues(string metricKey, decimal currentValue)
    {
        return services.BudgetKpi.GetHistoryValues(metricKey, currentValue, BudgetVersions);
    }

    private decimal GetKpiMetricValue(string metricKey, BudgetVersionData snapshot)
    {
        return services.BudgetKpi.GetMetricValue(metricKey, snapshot);
    }

    private void DrawKpiTrendCard(Graphics g, Rectangle bounds, string title, string value, string deltaText, string deltaCaption, List<decimal> history, Color bg, Color mainText, Color mutedText, Color accent, decimal deltaPct, bool primary)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(AppTheme.Bg);

        Rectangle cardRect = new Rectangle(0, 0, Math.Max(1, bounds.Width - 1), Math.Max(1, bounds.Height - 1));
        using var path = RoundedRect(cardRect, 16);
        using var fill = new SolidBrush(bg);
        using var border = new Pen(primary ? AppTheme.Navy : AppTheme.Border, 1.2F);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        var titleFont = AppTheme.Fonts.BodySmall(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Display(FontStyle.Bold);
        var smallFont = AppTheme.Fonts.Caption(FontStyle.Bold);
        var captionFont = AppTheme.Fonts.Caption(FontStyle.Regular);
        using var titleBrush = new SolidBrush(mutedText);
        using var valueBrush = new SolidBrush(mainText);
        using var captionBrush = new SolidBrush(mutedText);

        g.DrawString(AppTheme.ToDisplaySentenceCase(title), titleFont, titleBrush, 18, 14);
        g.DrawString(value, valueFont, valueBrush, 18, 35);

        DrawDeltaPill(g, new Rectangle(18, bounds.Height - 34, 88, 22), deltaText, deltaPct);
        g.DrawString(deltaCaption, captionFont, captionBrush, 112, bounds.Height - 30);

        Rectangle spark = new Rectangle(bounds.Width - 120, 54, 92, 36);
        DrawSparkline(g, spark, history, accent, primary ? Color.FromArgb(25, 255, 255, 255) : Color.FromArgb(20, accent));
    }

    private void DrawDeltaPill(Graphics g, Rectangle rect, string text, decimal deltaPct)
    {
        bool positive = deltaPct >= 0m;
        Color fillColor = positive ? Color.FromArgb(230, 247, 237) : Color.FromArgb(255, 238, 238);
        Color textColor = positive ? Color.FromArgb(19, 115, 51) : Color.FromArgb(170, 40, 40);
        Color borderColor = positive ? Color.FromArgb(52, 168, 83) : Color.FromArgb(220, 90, 90);

        if (text.StartsWith("Sin", StringComparison.OrdinalIgnoreCase))
        {
            fillColor = Color.FromArgb(240, 244, 248);
            textColor = Color.FromArgb(100, 112, 130);
            borderColor = Color.FromArgb(205, 215, 228);
        }

        using var path = RoundedRect(rect, 11);
        using var fill = new SolidBrush(fillColor);
        using var pen = new Pen(borderColor, 1F);
        var font = AppTheme.Fonts.Micro(FontStyle.Bold);
        using var brush = new SolidBrush(textColor);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        g.DrawString(text, font, brush, rect, sf);
    }

    private void DrawSparkline(Graphics g, Rectangle rect, List<decimal> values, Color lineColor, Color fillColor)
    {
        AppTheme.DrawSparkline(g, rect, values, lineColor, fillColor);
    }

    private Panel BuildResumenCubicacionCard()
    {
        var card = Card("CUBICACIÓN DE PARTIDAS", "Resumen general de materiales cubicados");
        var g = MakeGrid();
        g.Dock = DockStyle.Fill;
        g.ReadOnly = true;
        card.Controls.Add(g);
        g.BringToFront();

        g.Columns.Add("Codigo", "CÓDIGO");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Unidad", "UN");
        g.Columns.Add("Cantidad", "CANTIDAD");
        g.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        g.Columns[0].Width = 110;
        g.Columns[1].Width = 380;
        g.Columns[2].Width = 55;
        g.Columns[3].Width = 90;
        g.Columns[4].Width = 110;
        var cubicacionVm = services.CubicacionViewModel.Build(Cubicacion);
        foreach (var x in cubicacionVm.Rows)
            g.Rows.Add(x.Codigo, x.Descripcion, x.Unidad, FormatQty(x.Cantidad), ConvertUfToProjectCurrency(x.TotalUf).ToString(ProjectCurrencyNumberFormat()));
        return card;
    }

    private Panel BuildHojaCostoCard()
    {
        var cubicacionVm = services.CubicacionViewModel.Build(Cubicacion, "", gastosGeneralesPct, utilidadPct, metrosCuadrados);
        var totals = GetProjectTotals();
        var cost = GetCostBreakdown();
        decimal matPct = cubicacionVm.Summary.CostoDirectoUf > 0 ? cubicacionVm.Summary.MaterialUf / cubicacionVm.Summary.CostoDirectoUf : 0;
        decimal moPct = cubicacionVm.Summary.CostoDirectoUf > 0 ? cubicacionVm.Summary.ManoObraUf / cubicacionVm.Summary.CostoDirectoUf : 0;
        decimal ggPct = cubicacionVm.Summary.SubtotalUf > 0 ? cubicacionVm.Summary.GastosGeneralesUf / cubicacionVm.Summary.SubtotalUf : 0;

        var card = Card("HOJA DE COSTO - RESUMEN REAL", "Totales calculados desde la cubicación actual");
        var layout = new TableLayoutPanel { Dock = DockStyle.Left, Width = 530, ColumnCount = 2, RowCount = 3, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        card.Controls.Add(layout);

        layout.Controls.Add(MiniKpi("MATERIALES", FormatMoneyFromUf(totals.Material), $"{matPct:P1} del costo directo"), 0, 0);
        layout.Controls.Add(MiniKpi("COSTO DIRECTO", FormatMoneyFromUf(totals.Total), $"{cubicacionVm.LineasValorizadas:N0} líneas cubicadas"), 1, 0);
        layout.Controls.Add(MiniKpi("MANO DE OBRA", FormatMoneyFromUf(totals.ManoObra), $"{moPct:P1} del costo directo"), 0, 1);
        layout.Controls.Add(MiniKpi("GASTOS GENERALES", FormatMoneyFromUf(cost.GastosGenerales), $"{ggPct:P1} del subtotal"), 1, 1);
        layout.Controls.Add(BigKpi("TOTAL VENTA", FormatMoneyFromUf(cost.Venta), AppTheme.Navy, Color.White), 0, 2);
        layout.Controls.Add(BigKpi($"{ProjectCurrencyLabel()} / m²", cost.UfM2 > 0 ? FormatMoneyFromUf(cost.UfM2) + "/m²" : "Configurar m²", Color.FromArgb(235, 243, 254), AppTheme.Navy), 1, 2);

        var chart = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        chart.Paint += DrawBarChart;
        card.Controls.Add(chart);
        chart.BringToFront();
        return card;
    }

    private void ShowHojaCosto() => workspace.Controls.Add(BuildApuProPage());

    private Panel BuildWorkflowCard()
    {
        var review = BuildCurrentFinalReviewSummary();
        var card = Card("CONTROL OPERATIVO", "Estado de presupuesto sin flujo tipo proceso");
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White,
            Padding = AppTheme.Pad(14, 52, 14, 14)
        };
        for (int i = 0; i < 4; i++)
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        panel.Controls.Add(ProjectSummaryLine("Partidas pendientes", review.EmptyPartidas.ToString("N0")), 0, 0);
        panel.Controls.Add(ProjectSummaryLine("APU pendientes", review.MissingApus.ToString("N0")), 0, 1);
        panel.Controls.Add(ProjectSummaryLine("Materiales sin precio", review.MaterialsWithoutPrice.ToString("N0")), 0, 2);
        panel.Controls.Add(ProjectSummaryLine("Bloqueantes de entrega", review.BlockingCount.ToString("N0")), 0, 3);
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private Panel MiniKpi(string title, string value, string sub)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), BackColor = Color.FromArgb(250, 252, 255) };
        p.Paint += (_, e) => DrawCard(p, e.Graphics);
        p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 24, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Caption(FontStyle.Bold), TextAlign = ContentAlignment.BottomCenter });
        p.Controls.Add(new Label { Text = value, Dock = DockStyle.Top, Height = 30, ForeColor = AppTheme.Navy, Font = AppTheme.Fonts.Title(FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter });
        p.Controls.Add(new Label { Text = sub, Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Micro(), TextAlign = ContentAlignment.TopCenter });
        return p;
    }

    private Panel BigKpi(string title, string value, Color bg, Color fg)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), BackColor = bg };
        p.Paint += (_, e) => DrawCard(p, e.Graphics);
        p.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 26, ForeColor = fg, Font = AppTheme.Fonts.Caption(FontStyle.Bold), TextAlign = ContentAlignment.BottomCenter });
        var valueLabel = new Label
        {
            Text = value,
            Tag = value,
            Dock = DockStyle.Fill,
            ForeColor = fg,
            Font = IsKpiConfigurationMessage(value) ? AppTheme.Fonts.Body(FontStyle.Bold) : AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = !IsKpiConfigurationMessage(value),
            UseMnemonic = false
        };
        valueLabel.SizeChanged += (_, _) => ApplyResponsiveKpiValueLabel(valueLabel, centerText: true);
        p.Controls.Add(valueLabel);
        return p;
    }

    private void ShowProyecto()
    {
        var proyectoVm = BuildProyectoViewModel();
        var totals = GetProjectTotals();
        var cost = GetCostBreakdown();
        var review = BuildCurrentFinalReviewSummary();
        int partidas = Itemizado.Count(x => !x.EsTitulo);
        int materiales = proyectoVm.Materiales;
        int partidasConAvance = Math.Max(0, partidas - review.EmptyPartidas);
        string avance = partidas == 0 ? "0%" : ((decimal)partidasConAvance / partidas).ToString("P0", CultureInfo.CurrentCulture);

        var page = BudgetPageShell(3);
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
        workspace.Controls.Add(page);

        var kpis = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = BudgetSurface,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 4; i++)
            kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kpis.Controls.Add(BudgetKpi("Estado del proyecto", currentBudgetStatus, projectSession.IsDirty ? "Cambios pendientes de guardar" : "Proyecto guardado", AppTheme.Green), 0, 0);
        kpis.Controls.Add(BudgetKpi("Avance operativo", avance, $"{partidasConAvance:N0} de {partidas:N0} partidas con avance", BudgetBlue), 1, 0);
        kpis.Controls.Add(BudgetKpi("Valor UF", valorUfClp > 0 ? valorUfClp.ToString("N2") : "Configurar", $"{ProjectCurrencyLabel()} / UF", AppTheme.Orange), 2, 0);
        kpis.Controls.Add(BudgetKpi("Alertas pendientes", review.TotalIssues.ToString("N0"), review.TotalIssues == 0 ? "Sin hallazgos activos" : "Revisar antes de exportar", review.TotalIssues == 0 ? AppTheme.Green : AppTheme.Red), 3, 0);
        page.Controls.Add(kpis, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BudgetSurface,
            Margin = AppTheme.Pad(0)
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66F));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
        page.Controls.Add(content, 0, 1);

        content.Controls.Add(BuildProjectDetailsProfessionalCard(totals, cost), 0, 0);
        content.Controls.Add(BuildProjectOperationalSummaryCard(partidas, materiales, review, cost), 1, 0);

        page.Controls.Add(BuildProjectQuickAccessPanel(partidas, materiales, review), 0, 2);

        page.SizeChanged += (_, _) => ApplyProjectResponsiveFonts(page);
        ApplyProjectResponsiveFonts(page);
    }

    private Control BuildProjectDetailsProfessionalCard((decimal Material, decimal ManoObra, decimal Total) totals, (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) cost)
    {
        var card = BudgetPanel("Datos principales del proyecto", "Informacion usada por itemizado, APU, resumen y exportacion.");
        card.Padding = AppTheme.Pad(16, 62, 16, 16);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 3; i++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        for (int i = 0; i < 4; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));

        grid.Controls.Add(BudgetInfoPair("Proyecto", ProjectTitle()), 0, 0);
        grid.Controls.Add(BudgetInfoPair("Cliente", currentClientName), 1, 0);
        grid.Controls.Add(BudgetInfoPair("Responsable", $"{UserDisplayName()} / {UserRole()}"), 2, 0);
        grid.Controls.Add(BudgetInfoPair("Ubicacion", currentLocation), 0, 1);
        grid.Controls.Add(BudgetInfoPair("Fecha", projectCreatedAt.ToString("dd/MM/yyyy")), 1, 1);
        grid.Controls.Add(BudgetInfoPair("Version de oferta", ProjectOfferVersionLabel()), 2, 1);
        grid.Controls.Add(BudgetInfoPair("Moneda", CurrencyInfoShort()), 0, 2);
        grid.Controls.Add(BudgetInfoPair("Valor UF", valorUfClp > 0 ? valorUfClp.ToString("N2") : "Sin configurar"), 1, 2);
        grid.Controls.Add(BudgetInfoPair("Estado del proyecto", currentBudgetStatus), 2, 2);
        grid.Controls.Add(BudgetInfoPair("Costo directo", FormatMoneyFromUf(totals.Total)), 0, 3);
        grid.Controls.Add(BudgetInfoPair("Gastos generales", $"{gastosGeneralesPct:N1}% / {FormatMoneyFromUf(cost.GastosGenerales)}"), 1, 3);
        grid.Controls.Add(BudgetInfoPair("Total oferta", FormatMoneyFromUf(cost.Venta)), 2, 3);
        card.Controls.Add(grid);
        grid.BringToFront();
        return card;
    }

    private Control BuildProjectOperationalSummaryCard(int partidas, int materiales, FinalReviewSummary review, (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) cost)
    {
        var card = BudgetPanel("Resumen operativo", "Indicadores de trabajo sin informacion repetida.");
        card.Padding = AppTheme.Pad(16, 58, 16, 12);

        var list = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 6; i++)
            list.RowStyles.Add(new RowStyle(SizeType.Percent, 11.5F));
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 15.5F));
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 15.5F));

        list.Controls.Add(ProjectSummaryLine("Partidas del itemizado", partidas.ToString("N0")), 0, 0);
        list.Controls.Add(ProjectSummaryLine("Partidas pendientes", review.EmptyPartidas.ToString("N0")), 0, 1);
        list.Controls.Add(ProjectSummaryLine("Materiales cargados", materiales.ToString("N0")), 0, 2);
        list.Controls.Add(ProjectSummaryLine("Materiales sin precio", review.MaterialsWithoutPrice.ToString("N0")), 0, 3);
        list.Controls.Add(ProjectSummaryLine("APU pendientes", review.MissingApus.ToString("N0")), 0, 4);
        list.Controls.Add(ProjectSummaryLine("Total oferta", FormatMoneyFromUf(cost.Venta)), 0, 5);

        var reviewButton = BudgetQuickButton("Revisar alertas", () => Navigate("RevisionFinal"), primary: review.TotalIssues > 0, width: 170);
        var exportButton = BudgetQuickButton("Preparar exportacion", () => Navigate("Exportar"), width: 170);
        reviewButton.Dock = DockStyle.Fill;
        exportButton.Dock = DockStyle.Fill;
        reviewButton.Margin = AppTheme.Pad(0, 4, 0, 3);
        exportButton.Margin = AppTheme.Pad(0, 3, 0, 0);
        list.Controls.Add(reviewButton, 0, 6);
        list.Controls.Add(exportButton, 0, 7);

        card.Controls.Add(list);
        list.BringToFront();
        return card;
    }

    private Control ProjectSummaryLine(string label, string value)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 0, 0, 2)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        row.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = label,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        row.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = value,
            ForeColor = BudgetInk,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        }, 1, 0);
        return row;
    }

    private Control BuildProjectQuickAccessPanel(int partidas, int materiales, FinalReviewSummary review)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = BudgetSurface,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 6; i++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));

        panel.Controls.Add(ProjectQuickAccessCard("Itemizado", $"{partidas:N0} partidas", "Importar y validar", () => Navigate("Itemizado")), 0, 0);
        panel.Controls.Add(ProjectQuickAccessCard("APU", $"{review.MissingApus:N0} pendientes", "Precio unitario", () => Navigate("HojaCosto")), 1, 0);
        panel.Controls.Add(ProjectQuickAccessCard("Materiales", $"{materiales:N0} cargados", "Lista de precios", () => Navigate("Buscador")), 2, 0);
        panel.Controls.Add(ProjectQuickAccessCard("Revision", $"{review.TotalIssues:N0} hallazgos", "Checklist final", () => Navigate("RevisionFinal")), 3, 0);
        panel.Controls.Add(ProjectQuickAccessCard("Resumen", "Vista cliente", "Totales y capitulos", () => Navigate("Dashboard")), 4, 0);
        panel.Controls.Add(ProjectQuickAccessCard("Exportacion", "Excel / PDF", "Entrega final", () => Navigate("Exportar")), 5, 0);
        return panel;
    }

    private Control ProjectQuickAccessCard(string title, string value, string subtitle, Action action)
    {
        var card = BudgetPanel("", "");
        card.Padding = AppTheme.Pad(12);
        card.Cursor = Cursors.Hand;
        void WireClick(Control control)
        {
            control.Click += (_, _) => action();
            foreach (Control child in control.Controls)
                WireClick(child);
        }

        card.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Text = title,
            ForeColor = BudgetInk,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        card.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 32,
            Text = value,
            ForeColor = BudgetBlue,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        card.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        WireClick(card);
        return card;
    }

    private string ProjectOfferVersionLabel()
    {
        var active = BudgetVersions.FirstOrDefault(v => string.Equals(v.Id, activeBudgetVersionId, StringComparison.OrdinalIgnoreCase));
        if (active != null)
            return $"{active.Codigo} / {active.Estado}";

        if (BudgetVersions.Count > 0)
            return $"{BudgetVersions.Count:N0} versiones guardadas";

        return "Oferta inicial";
    }


    private ProyectoViewModel BuildProyectoViewModel()
    {
        return services.ProyectoViewModel.Build(
            ProjectTitle(),
            currentClientName,
            currentLocation,
            UserDisplayName(),
            UserRole(),
            ProjectCurrencyLabel(),
            currentBudgetStatus,
            projectCreatedAt,
            projectModifiedAt,
            valorUfClp,
            tipoCambioUsdClp,
            gastosGeneralesPct,
            utilidadPct,
            metrosCuadrados,
            Itemizado,
            Materiales,
            Cubicacion);
    }


    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals()
    {
        return GetProjectTotals(GetFullCostBreakdown());
    }

    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals(CostBreakdown cost)
    {
        return (cost.MaterialesUf, cost.ManoObraUf, cost.CostoDirectoUf);
    }

    private (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) ToCostTuple(CostBreakdown cost)
    {
        return (cost.CostoDirectoUf, cost.GastosGeneralesUf, cost.SubtotalUf, cost.UtilidadUf, cost.TotalVentaUf, cost.UfM2);
    }


    private float ProjectFontScale(Control root)
    {
        int w = Math.Max(900, root.Width);
        if (w < 1200) return 0.90F;
        if (w < 1450) return 0.94F;
        if (w < 1700) return 0.96F;
        return 1.00F;
    }


    private void ApplyProjectResponsiveFonts(Control root)
    {
        try
        {
            float s = ProjectFontScale(root);

            foreach (Control c in GetAllChildControls(root))
            {
                if (c.Tag is string tag)
                {
                    if (tag == "proj-title") c.Font = AppTheme.Fonts.Title(FontStyle.Bold);
                    else if (tag == "proj-card-title") c.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                    else if (tag == "proj-small") c.Font = AppTheme.Fonts.Micro(FontStyle.Regular);
                    else if (tag == "proj-small-bold") c.Font = AppTheme.Fonts.Micro(FontStyle.Bold);
                    else if (tag == "proj-value") c.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                    else if (tag == "proj-total") c.Font = AppTheme.Fonts.Title(FontStyle.Bold);
                    else if (tag == "proj-icon") c.Font = AppTheme.Fonts.MutedText(FontStyle.Bold);
                }
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ajuste responsive de proyecto", showUser: false);
        }
    }


    private IEnumerable<Control> GetAllChildControls(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control grandChild in GetAllChildControls(child))
                yield return grandChild;
        }
    }


    private Panel BuildProyectoTabs()
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, AppTheme.SpaceSM),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 6, AppTheme.SpaceSM, 6)
        };
        panel.Paint += (_, e) => DrawBorder(panel, e.Graphics);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.Controls.Add(layout);

        var context = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"{ProjectTitle()}  |  {currentClientName}  |  {CurrencyInfoShort()}  |  {currentBudgetStatus}",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceSM, 0)
        };
        layout.Controls.Add(context, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        Button itemizado = ActionButton("Itemizado", Color.White, AppTheme.Navy, 100);
        Button cubicacion = ActionButton("Cubicacion", AppTheme.Navy, Color.White, 110);
        Button apu = ActionButton("APU", Color.White, AppTheme.Navy, 72);
        Button dashboard = ActionButton("Resumen", Color.White, AppTheme.Navy, 108);
        Button exportar = ActionButton("Exportar", Color.White, AppTheme.Navy, 96);

        itemizado.Click += (_, _) => Navigate("Itemizado");
        cubicacion.Click += (_, _) => Navigate("Cubicacion");
        apu.Click += (_, _) => Navigate("HojaCosto");
        dashboard.Click += (_, _) => Navigate("Dashboard");
        exportar.Click += (_, _) => Navigate("Exportar");

        actions.Controls.AddRange(new Control[] { itemizado, cubicacion, apu, dashboard, exportar });
        layout.Controls.Add(actions, 1, 0);

        return panel;
    }


    private Panel BuildProjectMainCardResponsive()
    {
        var card = CleanCard("PROYECTO ACTUAL", "Informacion ejecutiva del presupuesto");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var image = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 0, 14, 0),
            BackColor = Color.FromArgb(225, 238, 252)
        };
        image.Paint += DrawProjectBuildingCard;
        layout.Controls.Add(image, 0, 0);

        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        info.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(info, 1, 0);

        info.Controls.Add(new Label
        {
            Text = $"  Proyecto Actual    {ProjectTitle()}",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Tag = "proj-title"
        }, 0, 0);

        // V2.7.4:
        // Grilla real y estable para evitar que los textos desaparezcan al redimensionar.
        var dataGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        dataGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        dataGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (int i = 0; i < 4; i++)
            dataGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        info.Controls.Add(dataGrid, 0, 1);

        dataGrid.Controls.Add(ProjectInfoBlock("CL", "Cliente", currentClientName), 0, 0);
        dataGrid.Controls.Add(ProjectInfoBlock("FE", "Fecha creacion", projectCreatedAt.ToString("dd/MM/yyyy")), 1, 0);
        dataGrid.Controls.Add(ProjectInfoBlock("UB", "Ubicacion", currentLocation), 0, 1);
        dataGrid.Controls.Add(ProjectInfoBlock("UM", "Ultima modificacion", projectModifiedAt.ToString("dd/MM/yyyy HH:mm")), 1, 1);
        dataGrid.Controls.Add(ProjectInfoBlock("$", "Moneda", CurrencyInfoShort()), 0, 2);
        dataGrid.Controls.Add(ProjectInfoBlock("ES", "Estado formal", currentBudgetStatus), 1, 2);
        dataGrid.Controls.Add(ProjectInfoBlock("VE", "Version", "Hist. Motor Costos"), 0, 3);
        dataGrid.Controls.Add(ProjectInfoBlock("OK", "Ultimo cambio", BudgetStatusLastChangeText()), 1, 3);

        return card;
    }


    private TableLayoutPanel ProjectInfoLineResponsive(string icon1, string title1, string value1, string icon2, string title2, string value2)
    {
        // Se mantiene por compatibilidad, pero V2.7.4 usa ProjectInfoBlock directamente.
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White, Margin = AppTheme.Pad(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        row.Controls.Add(ProjectInfoBlock(icon1, title1, value1), 0, 0);
        row.Controls.Add(ProjectInfoBlock(icon2, title2, value2), 1, 0);
        return row;
    }


    private Panel ProjectInfoCell(string icon, string title, string value)
    {
        return ProjectInfoBlock(icon, title, value);
    }


    private Panel ProjectInfoBlock(string icon, string title, string value)
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 8, 6),
            Padding = AppTheme.Pad(0)
        };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var iconLabel = new Label
        {
            Text = icon,
            Dock = DockStyle.Left,
            Width = 26,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Tag = "proj-icon"
        };

        var valueLabel = new Label
        {
            Text = value,
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            Tag = "proj-small-bold"
        };

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            Tag = "proj-small"
        };

        var txtPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(0, 2, 8, 2)
        };

        txtPanel.Controls.Add(titleLabel);
        txtPanel.Controls.Add(valueLabel);

        p.Controls.Add(txtPanel);
        p.Controls.Add(iconLabel);

        return p;
    }

    private Panel BuildProjectSummaryCardResponsive((decimal Material, decimal ManoObra, decimal Total) totals)
    {
        var card = CleanCard("RESUMEN GENERAL DEL PROYECTO", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var donut = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = totals };
        donut.Paint += DrawProjectDonut;
        layout.Controls.Add(donut, 0, 0);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 18F));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.Controls.Add(right, 1, 0);

        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        decimal moPct = totals.Total > 0 ? totals.ManoObra / totals.Total : 0;

        right.Controls.Add(new Label { Text = "Distribucion de costos", Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleLeft, Tag = "proj-small-bold" }, 0, 0);
        right.Controls.Add(ProjectLegendLineResponsive("", "Materiales", FormatMoneyFromUf(totals.Material), $"{matPct:P2}", AppTheme.Blue), 0, 1);
        right.Controls.Add(ProjectLegendLineResponsive("", "Mano de obra", FormatMoneyFromUf(totals.ManoObra), $"{moPct:P2}", AppTheme.Green), 0, 2);
        right.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Border, Margin = AppTheme.Pad(0) }, 0, 3);
        right.Controls.Add(new Label
        {
            Text = $"TOTAL PROYECTO    {FormatMoneyFromUf(totals.Total)}",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Blue,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
            Tag = "proj-total"
        }, 0, 4);

        return card;
    }


    private TableLayoutPanel ProjectLegendLineResponsive(string bullet, string title, string value, string pct, Color color)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White, Margin = AppTheme.Pad(0) };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 24));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));

        p.Controls.Add(new Label { Text = bullet, Dock = DockStyle.Fill, ForeColor = color, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = $"{title}\n{value}", Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        p.Controls.Add(new Label { Text = pct, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        return p;
    }


    private Panel BuildProjectStatsCardResponsive(int partidas, int titulos, int materiales, decimal puntos, (decimal Material, decimal ManoObra, decimal Total) totals)
    {
        var card = CleanCard("ESTADISTICAS DEL PROYECTO", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = Color.White };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        for (int i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        card.Controls.Add(grid);
        grid.BringToFront();

        grid.Controls.Add(ProjectStatTileResponsive("PA", $"{partidas:N0}", "Partidas"), 0, 0);
        grid.Controls.Add(ProjectStatTileResponsive("MA", $"{materiales:N0}", "Materiales"), 1, 0);
        grid.Controls.Add(ProjectStatTileResponsive("TI", $"{titulos:N0}", "Titulos"), 0, 1);
        grid.Controls.Add(ProjectStatTileResponsive("CU", $"{puntos:N0}", "Cantidad cubicada"), 1, 1);
        grid.Controls.Add(ProjectStatTileResponsive("MO", FormatMoneyFromUf(totals.ManoObra), "Mano de obra"), 0, 2);
        grid.Controls.Add(ProjectStatTileResponsive("$", FormatMoneyFromUf(totals.Material), "Materiales"), 1, 2);

        return card;
    }


    private Panel ProjectStatTileResponsive(string icon, string value, string label)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceXS), BackColor = Color.FromArgb(251, 253, 255) };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8, 8, 8, 8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
        p.Controls.Add(layout);

        var ic = new Label { Text = icon, Dock = DockStyle.Fill, BackColor = Color.FromArgb(236, 244, 255), ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" };
        layout.Controls.Add(ic, 0, 0);
        layout.SetRowSpan(ic, 2);

        layout.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, Tag = "proj-value" }, 1, 0);
        layout.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 1);

        string help = ProjectStatHelpText(label);
        SetContextualToolTipRecursive(p, help);

        return p;
    }


    private Panel BuildAreaDistributionCardResponsive()
    {
        var card = CleanCard("DISTRIBUCION POR AREAS", "Calculada desde la columna Area de la cubicacion");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        card.Controls.Add(layout);
        layout.BringToFront();

        var pie = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        pie.Paint += DrawAreaPie;
        layout.Controls.Add(pie, 0, 0);

        var legend = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        for (int i = 0; i < 5; i++) legend.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        layout.Controls.Add(legend, 1, 0);

        var areas = GetAreaTotals().Where(x => x.Total > 0).Take(4).ToList();
        Color[] colors = { AppTheme.Blue, AppTheme.Green, Color.FromArgb(244, 175, 28), Color.FromArgb(98, 85, 180) };
        decimal total = areas.Sum(x => x.Total);

        if (areas.Count == 0 || total <= 0)
        {
            legend.Controls.Add(new Label { Text = "Sin cubicacion valorizada", Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-small-bold" }, 0, 0);
        }
        else
        {
            for (int i = 0; i < areas.Count; i++)
            {
                decimal pct = areas[i].Total / total;
                legend.Controls.Add(AreaLineResponsive(colors[i % colors.Length], ShortLabel(areas[i].Area, 22), $"{pct:P1}"), 0, i);
            }
        }

        legend.Controls.Add(new Label { Text = "Ver desglose completo", Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 0, 4);

        return card;
    }


    private TableLayoutPanel AreaLineResponsive(Color color, string name, string pct)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));

        p.Controls.Add(new Label { Text = "", Dock = DockStyle.Fill, ForeColor = color, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = name, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        p.Controls.Add(new Label { Text = pct, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        return p;
    }


    private Panel BuildKeyIndicatorsCardResponsive((decimal Material, decimal ManoObra, decimal Total) totals, decimal puntos)
    {
        var card = CleanCard("INDICADORES CLAVE", "");
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        decimal moPct = totals.Total > 0 ? totals.ManoObra / totals.Total : 0;
        decimal costoPunto = puntos > 0 ? totals.Total / puntos : 0;

        var list = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
        for (int i = 0; i < 5; i++) list.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));
        card.Controls.Add(list);
        list.BringToFront();

        var cost = GetCostBreakdown();
        list.Controls.Add(IndicatorLineResponsive("CP", "Costo por punto electrico", puntos > 0 ? FormatMoneyFromUf(costoPunto) : "Sin cubicacion"), 0, 0);
        list.Controls.Add(IndicatorLineResponsive("M2", "Costo por m2 construido", cost.UfM2 > 0 ? FormatMoneyFromUf(cost.UfM2) + "/m2" : "Configurar m2"), 0, 1);
        list.Controls.Add(IndicatorLineResponsive("MA", "Porcentaje de materiales", $"{matPct:P2}"), 0, 2);
        list.Controls.Add(IndicatorLineResponsive("MO", "Porcentaje de mano de obra", $"{moPct:P2}"), 0, 3);
        list.Controls.Add(IndicatorLineResponsive("UT", "Utilidad configurada", $"{utilidadPct:N2}%"), 0, 4);

        return card;
    }


    private TableLayoutPanel IndicatorLineResponsive(string icon, string label, string value)
    {
        var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = AppTheme.Pad(0, 4, 0, 4), BackColor = Color.FromArgb(251, 253, 255) };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 38));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));

        p.Controls.Add(new Label { Text = icon, Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" }, 0, 0);
        p.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 0);
        p.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true, Tag = "proj-small-bold" }, 2, 0);

        SetContextualToolTipRecursive(p, IndicatorLineHelpText(label));

        return p;
    }


    private Panel BuildQuickActionCardResponsive(string title, string value, string subtitle, string icon)
    {
        var p = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(7, 8, 7, 0), BackColor = Color.White };
        p.Paint += (_, e) => DrawProjectSoftCard(p, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = AppTheme.Pad(14, 14, 14, 14), BackColor = AppTheme.Panel };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
        p.Controls.Add(layout);

        var ic = new Label { Text = icon, Dock = DockStyle.Fill, ForeColor = Color.White, BackColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleCenter, Tag = "proj-icon" };
        layout.Controls.Add(ic, 0, 0);
        layout.SetRowSpan(ic, 3);

        layout.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, Tag = "proj-small-bold" }, 1, 0);
        layout.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, ForeColor = AppTheme.Blue, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Tag = "proj-value" }, 1, 1);
        layout.Controls.Add(new Label { Text = subtitle, Dock = DockStyle.Fill, ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.TopLeft, AutoEllipsis = true, Tag = "proj-small" }, 1, 2);

        return p;
    }


    private void DrawProjectBuildingCard(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
        using var bg = new LinearGradientBrush(r, Color.FromArgb(202, 225, 250), Color.FromArgb(238, 246, 255), 45F);
        e.Graphics.FillRectangle(bg, r);

        using var ground = new SolidBrush(Color.FromArgb(88, 125, 98));
        e.Graphics.FillRectangle(ground, 0, p.Height - 38, p.Width, 38);

        int bx = p.Width / 2 - 42;
        int by = 30;
        int bw = 84;
        int bh = Math.Max(60, p.Height - 72);
        using var body = new SolidBrush(Color.FromArgb(35, 88, 135));
        using var side = new SolidBrush(Color.FromArgb(20, 62, 105));
        using var glass = new SolidBrush(Color.FromArgb(155, 205, 235));
        using var pen = new Pen(Color.White, 1);

        e.Graphics.FillRectangle(body, bx, by, bw, bh);
        e.Graphics.FillPolygon(side, new[] { new Point(bx + bw, by), new Point(bx + bw + 24, by + 16), new Point(bx + bw + 24, by + bh + 6), new Point(bx + bw, by + bh) });

        for (int y = by + 12; y < by + bh - 8; y += 22)
        {
            for (int x = bx + 10; x < bx + bw - 10; x += 24)
                e.Graphics.FillRectangle(glass, x, y, 16, 12);
            e.Graphics.DrawLine(pen, bx, y + 18, bx + bw, y + 18);
        }

        using var borderPen = new Pen(Color.FromArgb(20, 60, 100), 2);
        e.Graphics.DrawRectangle(borderPen, bx, by, bw, bh);
    }


    private void DrawProjectDonut(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;

        var totals = p.Tag is ValueTuple<decimal, decimal, decimal> t
            ? (Material: t.Item1, ManoObra: t.Item2, Total: t.Item3)
            : GetProjectTotals();

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(p.Width, p.Height) - 42;
        if (size < 70) return;

        var rect = new Rectangle((p.Width - size) / 2, (p.Height - size) / 2, size, size);
        decimal matPct = totals.Total > 0 ? totals.Material / totals.Total : 0;
        float matSweep = (float)(matPct * 360m);
        float moSweep = 360f - matSweep;

        using var blue = new SolidBrush(AppTheme.Blue);
        using var green = new SolidBrush(AppTheme.Green);
        using var white = new SolidBrush(Color.White);
        e.Graphics.FillPie(blue, rect, -90, matSweep);
        e.Graphics.FillPie(green, rect, -90 + matSweep, moSweep);

        int inner = (int)(size * 0.60);
        var innerRect = new Rectangle((p.Width - inner) / 2, (p.Height - inner) / 2, inner, inner);
        e.Graphics.FillEllipse(white, innerRect);

        var titleFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Body(FontStyle.Bold);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(AppTheme.TextDark);

        string totalText = totals.Total >= 1000 ? $"{totals.Total:N0}" : $"{totals.Total:N3}";
        e.Graphics.DrawString("TOTAL", titleFont, brush, new RectangleF(innerRect.X, innerRect.Y + 12, innerRect.Width, 18), sf);
        e.Graphics.DrawString(totalText, valueFont, brush, new RectangleF(innerRect.X + 2, innerRect.Y + innerRect.Height / 2 - 11, innerRect.Width - 4, 24), sf);
        e.Graphics.DrawString(ProjectCurrencyLabel(), titleFont, brush, new RectangleF(innerRect.X, innerRect.Bottom - 30, innerRect.Width, 18), sf);
    }


    private void DrawAreaPie(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel p) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        int size = Math.Min(p.Width, p.Height) - 54;
        if (size < 66) return;

        var areas = GetAreaTotals().Where(x => x.Total > 0).Take(5).ToList();
        decimal total = areas.Sum(x => x.Total);
        var rect = new Rectangle((p.Width - size) / 2, (p.Height - size) / 2, size, size);
        Color[] colors = { AppTheme.Blue, AppTheme.Green, Color.FromArgb(244, 175, 28), Color.FromArgb(98, 85, 180), AppTheme.Orange };

        if (areas.Count == 0 || total <= 0)
        {
            using var emptyBrush = new SolidBrush(Color.FromArgb(235, 241, 249));
            e.Graphics.FillEllipse(emptyBrush, rect);
        }
        else
        {
            float startAngle = -90;
            for (int i = 0; i < areas.Count; i++)
            {
                float sweep = (float)(areas[i].Total / total * 360m);
                using var brush = new SolidBrush(colors[i % colors.Length]);
                e.Graphics.FillPie(brush, rect, startAngle, sweep);
                startAngle += sweep;
            }
        }

        int inner = (int)(size * 0.56);
        using var white = new SolidBrush(Color.White);
        e.Graphics.FillEllipse(white, new Rectangle((p.Width - inner) / 2, (p.Height - inner) / 2, inner, inner));
    }


    private void DrawProjectSoftCard(Control c, Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Math.Max(1, c.Width - 1), Math.Max(1, c.Height - 1));

        using var path = RoundedRectPath(r, 8);
        using var bg = new SolidBrush(Color.FromArgb(250, 252, 255));
        using var pen = new Pen(Color.FromArgb(222, 229, 240));

        g.FillPath(bg, path);
        g.DrawPath(pen, path);
    }


    private GraphicsPath RoundedRectPath(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);



    private void MarkTitleRow(DataGridViewRow row)
    {
        row.DefaultCellStyle.BackColor = Color.FromArgb(232, 241, 255);
        row.DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
    }

    private int SelectedRow(DataGridView g) => g.CurrentRow?.Index ?? -1;





    private decimal ParseDecimal(string value)
    {
        string text = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return 0m;

        // Hist.: acepta formato chileno/español e inglés sin romper miles:
        // 0.035 | 0,035 | 1.250,50 | 1,250.50 | 1.250 | 1,250 | $ 12.500 | 12 500,75
        text = text.Replace(" ", " ");
        bool negative = text.Contains("(") && text.Contains(")");
        text = Regex.Replace(text, @"[^0-9,\.\-]", "");
        if (string.IsNullOrWhiteSpace(text) || text == "-" || text == "." || text == ",") return 0m;

        if (text.Count(ch => ch == '-') > 0)
        {
            negative = true;
            text = text.Replace("-", "");
        }

        int lastComma = text.LastIndexOf(',');
        int lastDot = text.LastIndexOf('.');
        string normalized;

        if (lastComma >= 0 && lastDot >= 0)
        {
            // Si vienen ambos separadores, el último es decimal y el otro es miles.
            normalized = lastComma > lastDot
                ? text.Replace(".", "").Replace(",", ".")
                : text.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, ',');
        }
        else if (lastDot >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, '.');
        }
        else
        {
            normalized = text;
        }

        if (negative && !normalized.StartsWith("-", StringComparison.Ordinal))
            normalized = "-" + normalized;

        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
            return result;

        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out result))
            return result;

        return 0m;
    }


    private string NormalizeSingleSeparatorDecimal(string text, char separator)
    {
        int count = text.Count(ch => ch == separator);
        string otherRemoved = separator == ',' ? text.Replace(".", "") : text.Replace(",", "");

        if (count > 1)
            return otherRemoved.Replace(separator.ToString(), "");

        int pos = otherRemoved.LastIndexOf(separator);
        if (pos < 0) return otherRemoved;

        int decimals = otherRemoved.Length - pos - 1;
        int integers = pos;

        // 1.250 / 1,250 normalmente significa miles. 0.035 / 0,035 normalmente significa decimal.
        bool looksLikeThousands = decimals == 3 && integers > 1;
        if (looksLikeThousands)
            return otherRemoved.Replace(separator.ToString(), "");

        return separator == ',' ? otherRemoved.Replace(",", ".") : otherRemoved;
    }

    private string FormatQty(decimal v) => v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");

    private void DrawCleanCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private void DrawCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private void DrawBorder(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
    }

    private void DrawBottomLine(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawLine(p, 0, c.Height - 1, c.Width, c.Height - 1);
    }

    private GraphicsPath RoundedRect(Rectangle b, int radius)
        => AppTheme.RoundedRect(b, radius);

    private void DrawBarChart(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        var title = AppTheme.Fonts.Body(FontStyle.Bold);
        var small = AppTheme.Fonts.Micro();
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        e.Graphics.DrawString("ANÁLISIS MONETARIO POR ÁREA", title, textBrush, 18, 18);

        var values = GetAreaTotals()
            .Where(x => x.Total > 0)
            .OrderByDescending(x => x.Total)
            .Take(5)
            .ToList();

        if (values.Count == 0)
        {
            e.Graphics.DrawString("Sin cubicación valorizada para graficar.", small, textBrush, 18, 48);
            return;
        }

        int baseY = c.Height - 55;
        int maxH = Math.Max(80, c.Height - 130);
        int x0 = 72;
        int available = Math.Max(260, c.Width - 120);
        int gap = Math.Max(80, available / Math.Max(1, values.Count));
        int barW = Math.Min(72, Math.Max(42, gap - 28));
        decimal maxValue = values.Max(x => x.Total);
        Color[] colors = { AppTheme.Navy, AppTheme.Blue, AppTheme.Green, AppTheme.Orange, Color.FromArgb(140, 78, 180) };

        using var gridPen = new Pen(Color.FromArgb(230, 234, 242));
        for (int i = 0; i < 5; i++)
        {
            int y = baseY - i * maxH / 4;
            e.Graphics.DrawLine(gridPen, 60, y, c.Width - 30, y);
        }

        for (int i = 0; i < values.Count; i++)
        {
            int h = maxValue > 0 ? (int)(values[i].Total / maxValue * maxH) : 0;
            using var b = new SolidBrush(colors[i % colors.Length]);
            int x = x0 + i * gap;
            e.Graphics.FillRectangle(b, x, baseY - h, barW, h);
            e.Graphics.DrawString(FormatMoneyFromUfCompact(values[i].Total), small, textBrush, x - 6, baseY - h - 18);
            e.Graphics.DrawString(ShortLabel(values[i].Area, 15), small, Brushes.Black, x - 4, baseY + 6);
        }
    }

    private void DrawWorkflow(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Color.White);
        string[] icons = { "", "", "", "", "", "" };
        string[] titles = { "Cargar\nitemizado", "Buscar\ninsumos", "Cubicar\npartidas", "Calcular\ncostos", "Analizar", "Exportar\nExcel/PDF" };
        Color[] cols = { AppTheme.Navy, AppTheme.Blue, AppTheme.Green, AppTheme.Orange, Color.FromArgb(145, 75, 190), Color.FromArgb(90, 95, 210) };

        int gap = Math.Max(88, (c.Width - 110) / 6);
        int start = 36;
        int y = 62;
        for (int i = 0; i < 6; i++)
        {
            int x = start + i * gap;
            using var pen = new Pen(cols[i], 2);
            e.Graphics.DrawEllipse(pen, x, y, 48, 48);
            var f = AppTheme.Fonts.DisplaySmall(FontStyle.Bold);
            using var b = new SolidBrush(cols[i]);
            e.Graphics.DrawString(icons[i], f, b, x + 12, y + 8);
            if (i < 5)
            {
                using var ap = new Pen(Color.FromArgb(140, 150, 165), 1.4F);
                e.Graphics.DrawLine(ap, x + 55, y + 24, x + gap - 10, y + 24);
                e.Graphics.DrawString("→", AppTheme.Fonts.Subtitle(), Brushes.Gray, x + gap - 24, y + 15);
            }
            e.Graphics.DrawString(titles[i], AppTheme.Fonts.Caption(FontStyle.Bold), Brushes.Black, x - 8, y + 86);
        }
    }
}
