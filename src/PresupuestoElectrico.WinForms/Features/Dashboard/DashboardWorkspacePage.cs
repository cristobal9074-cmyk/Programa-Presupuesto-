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
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 144)); // KPI cards
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));  // Workflow stepper
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 38F));  // Chart + Alerts
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 62F));  // Tabla de partidas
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

            page.Controls.Add(BuildExecutiveKpiCards(executive), 0, 0);
            page.Controls.Add(BuildQubiWorkflowStepper(review), 0, 1);

            var middle = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppTheme.Bg,
                Margin = AppTheme.Pad(0)
            };
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            page.Controls.Add(middle, 0, 2);

            middle.Controls.Add(BuildQubiAlertasCard(review), 0, 0);
            middle.Controls.Add(BuildSensitivityExecutiveCard(cost, executive), 1, 0);

            page.Controls.Add(BuildQubiTopPartidasFullCard(executive.TopPartidas, cost), 0, 3);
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

    private Panel BuildQubiWorkflowStepper(FinalReviewSummary review)
    {
        var bar = new WorkflowTimelineBar
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        var session = _deps.Session;
        var items = session.Itemizado;
        int totalPartidas = items.Count(x => !x.EsTitulo);
        var proj = session.ProjectInfo;
        bool hasName = !string.IsNullOrWhiteSpace(proj?.Nombre) && proj?.Nombre != "Proyecto sin nombre";

        var steps = new List<WorkflowStepStatusRow>
        {
            new() { Step = "1 Proyecto", NavPage = "Proyecto", Status = hasName ? "OK" : "Pendiente", Detail = proj?.Nombre ?? "Sin nombre" },
            new() { Step = "2 Itemizado", NavPage = "Itemizado", Status = totalPartidas > 0 ? "OK" : "Pendiente", Detail = $"{totalPartidas:N0} partidas" },
            new() { Step = "3 Cubicación", NavPage = "Cubicacion", Status = review.EmptyPartidas == 0 && totalPartidas > 0 ? "OK" : "Revisar", Detail = $"{Math.Max(0, totalPartidas - review.EmptyPartidas):N0} cubiertas" },
            new() { Step = "4 Costos", NavPage = "HojaCosto", Status = review.MissingApus == 0 && totalPartidas > 0 ? "OK" : "Revisar", Detail = $"{Math.Max(0, totalPartidas - review.MissingApus):N0} APUs" },
            new() { Step = "5 Revisión", NavPage = "RevisionFinal", Status = review.ReadyToExport ? "OK" : "Bloqueado", Detail = $"{review.BlockingCount} bloqueantes", IsBlocked = !review.ReadyToExport },
            new() { Step = "6 Exportar", NavPage = "Exportar", Status = review.ReadyToExport ? "Disponible" : "Bloqueado", Detail = review.ReadyToExport ? "Listo" : "Corregir", IsBlocked = !review.ReadyToExport }
        };

        bar.SetSteps(steps);
        bar.StepClicked += step =>
        {
            if (!string.IsNullOrEmpty(step.NavPage)
                && NavigationPageCatalog.TryFromKey(step.NavPage, out NavigationPage target))
            {
                _deps.Host.NavigateTo(target);
            }
        };

        var wrapper = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(AppTheme.SpaceSM)
        };
        wrapper.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, wrapper.Width - 1, wrapper.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        };
        wrapper.Controls.Add(bar);
        return wrapper;
    }

    private Panel BuildExecutiveKpiCards(DashboardExecutiveViewModel executive)
        => DashboardKpiCardFactory.BuildRow(
            executive.Kpis,
            pageToolTip,
            kpi => DashboardKpiCardFactory.FormatKpiValue(kpi, FormatMoneyFromUf));

    private Panel BuildQubiAlertasCard(FinalReviewSummary review)
    {
        var card = DashboardSectionCardFactory.Create("ATENCIÓN REQUERIDA", "Corrige estos puntos antes de ofertar");
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(6, 6, 6, 6)
        };
        card.Controls.Add(flow);
        flow.BringToFront();
        card.Padding = AppTheme.Pad(14, 48, 14, 14);

        var issues = review.Issues
            .OrderBy(x => x.Severity == FinalReviewSeverity.Blocker ? 0 : x.Severity == FinalReviewSeverity.Critical ? 1 : x.Severity == FinalReviewSeverity.Warning ? 2 : 3)
            .Take(6)
            .ToList();

        if (issues.Count == 0)
        {
            var okPanel = CreateAlertCard(FinalReviewSeverity.Info, "Todo en orden", "Sin hallazgos bloqueantes. Puedes pasar a oferta PDF / Excel.", null, null);
            flow.Controls.Add(okPanel);
        }

        foreach (var issue in issues)
        {
            var pnl = CreateAlertCard(issue.Severity, issue.Problem, issue.Recommendation, issue, () => DashboardServices.CorrectIssue(issue));
            flow.Controls.Add(pnl);
        }

        return card;
    }

    private static Panel CreateAlertCard(FinalReviewSeverity severity, string problem, string recommendation, FinalReviewIssue? issue, Action? onCorrect)
    {
        Color accentColor = severity switch
        {
            FinalReviewSeverity.Blocker => AppTheme.Red,
            FinalReviewSeverity.Critical => AppTheme.Amber,
            FinalReviewSeverity.Warning => AppTheme.Qubi.WarningText,
            _ => AppTheme.Blue
        };

        var panel = new SmoothPanel
        {
            Width = 320,
            Height = 56,
            Margin = AppTheme.Pad(0, 0, 0, 6),
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0)
        };
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(AppTheme.Panel);
            using var border = new Pen(AppTheme.Border, 1F);
            var r = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            using var path = AppTheme.RoundedRect(r, 6);
            if (path != null)
            {
                g.FillPath(b, path);
                g.DrawPath(border, path);
            }

            using var accent = new SolidBrush(AppTheme.WithAlpha(accentColor, 220));
            g.FillRectangle(accent, 0, 0, 4, panel.Height);

            string icon = severity switch
            {
                FinalReviewSeverity.Blocker => "✕",
                FinalReviewSeverity.Critical => "!",
                FinalReviewSeverity.Warning => "▲",
                _ => "i"
            };
            TextRenderer.DrawText(g, icon, AppTheme.Fonts.Body(FontStyle.Bold), new Rectangle(14, 6, 20, 20), accentColor, TextFormatFlags.HorizontalCenter);

            var problemRect = new Rectangle(38, 5, panel.Width - 80, 20);
            TextRenderer.DrawText(g, problem, AppTheme.Fonts.Table(FontStyle.Bold), problemRect, AppTheme.TextDark, TextFormatFlags.EndEllipsis);
            var recRect = new Rectangle(38, 26, panel.Width - 80, 20);
            TextRenderer.DrawText(g, recommendation, AppTheme.Fonts.Caption(), recRect, AppTheme.Muted, TextFormatFlags.EndEllipsis);
        };

        if (onCorrect != null && issue != null)
        {
            var btn = new Button
            {
                Text = "Corregir",
                FlatStyle = FlatStyle.Flat,
                BackColor = AppTheme.Qubi.Blue,
                ForeColor = AppTheme.Qubi.OnPrimary,
                Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                Size = new Size(68, 22),
                Location = new Point(panel.Width - 76, 17),
                FlatAppearance = { BorderSize = 0 },
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter
            };
            btn.Click += (_, _) => onCorrect();
            panel.Controls.Add(btn);
            panel.Resize += (_, _) => btn.Location = new Point(panel.Width - 76, 17);
        }

        return panel;
    }

    private Panel BuildQubiTopPartidasCard(IReadOnlyList<DashboardExecutivePartidaRow> rows, CostBreakdown cost)
    {
        var card = DashboardSectionCardFactory.Create("PARTIDAS CON MAYOR IMPACTO", "Ítem, estado, avance y costo por partida");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;

        grid.Columns.Add("Item", "ÍTEM");
        grid.Columns.Add("Partida", "DESCRIPCIÓN");
        grid.Columns.Add("Avance", "% AVANCE");
        grid.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        grid.Columns[0].Width = 82;
        grid.Columns[1].Width = 250;
        grid.Columns[2].Width = 100;
        grid.Columns[3].Width = 120;

        grid.RowPrePaint += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            e.PaintParts &= ~DataGridViewPaintParts.Focus;
        };

        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 2) return;
            e.PaintBackground(e.ClipBounds, true);
            var rect = e.CellBounds;
            int barPad = 8;
            int barW = Math.Max(20, rect.Width - barPad * 2 - 40);
            int barH = 10;
            var barRect = new Rectangle(rect.X + barPad, rect.Y + (rect.Height - barH) / 2, barW, barH);

            var val = e.FormattedValue?.ToString();
            int pct = 0;
            if (decimal.TryParse(val?.Replace("%", "").Replace(",", "."), out decimal dv))
                pct = Math.Min(100, Math.Max(0, (int)(dv * 100m)));

            using var bgBrush = new SolidBrush(AppTheme.Qubi.ContextBorder);
            using var bgPath = AppTheme.RoundedRect(barRect, 3);
            if (bgPath != null)
                e.Graphics.FillPath(bgBrush, bgPath);

            if (pct > 0)
            {
                var fillRect = new Rectangle(barRect.X, barRect.Y, Math.Max(4, barRect.Width * pct / 100), barH);
                Color barColor = pct >= 80 ? AppTheme.Green : pct >= 50 ? AppTheme.Amber : AppTheme.Red;
                using var fillBrush = new SolidBrush(barColor);
                using var fillPath = AppTheme.RoundedRect(fillRect, 3);
                e.Graphics.FillPath(fillBrush, fillPath);
            }

            TextRenderer.DrawText(e.Graphics, val ?? "", AppTheme.Fonts.Micro(), new Rectangle(rect.X + barPad + barW + 4, rect.Y, 36, rect.Height), AppTheme.Muted, TextFormatFlags.VerticalCenter);
            e.Handled = true;
        };

        card.Controls.Add(grid);
        grid.BringToFront();

        var topRows = rows.Take(10).ToList();
        decimal total = Math.Max(0m, topRows.Sum(x => x.TotalUf));
        decimal acumulado = 0m;

        var itemIds = cost.Origenes
            .Where(o => !string.IsNullOrWhiteSpace(o.ItemId))
            .GroupBy(o => o.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.MaterialesUf + o.ManoObraUf), StringComparer.OrdinalIgnoreCase);

        foreach (var row in topRows)
        {
            acumulado += row.TotalUf;
            decimal pct = total > 0m ? row.TotalUf / total : 0m;

            string itemKey = string.IsNullOrWhiteSpace(row.Item) ? row.Partida : row.Item;
            decimal itemTotalCost = itemIds.TryGetValue(itemKey, out var ic) ? ic : row.TotalUf;
            decimal avance = itemTotalCost > 0m ? Math.Min(100m, row.TotalUf / itemTotalCost * 100m) : 0m;

            int idx = grid.Rows.Add(row.Item, row.Partida, (avance / 100m).ToString("P0"), FormatMoneyFromUf(row.TotalUf));
            if (pct >= 0.05m)
                grid.Rows[idx].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "Sin partidas valorizadas todavía", "-", "-");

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

    private Panel BuildQubiTopPartidasFullCard(IReadOnlyList<DashboardExecutivePartidaRow> rows, CostBreakdown cost)
    {
        var card = DashboardSectionCardFactory.Create("PARTIDAS CON MAYOR IMPACTO", "Ítem · descripción · estado · avance · costos por partida");
        var grid = DashboardSectionCardFactory.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;

        grid.Columns.Add("Num",        "#");
        grid.Columns.Add("Item",       "ÍTEM");
        grid.Columns.Add("Partida",    "DESCRIPCIÓN");
        grid.Columns.Add("Estado",     "ESTADO");
        grid.Columns.Add("Avance",     "% AVANCE");
        grid.Columns.Add("Materiales", $"MATERIALES {ProjectCurrencyLabel()}");
        grid.Columns.Add("ManoObra",   $"M. OBRA {ProjectCurrencyLabel()}");
        grid.Columns.Add("Total",      $"TOTAL {ProjectCurrencyLabel()}");

        grid.Columns[0].Width = 36;
        grid.Columns[1].Width = 72;
        grid.Columns[2].MinimumWidth = 180;
        grid.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns[3].Width = 88;
        grid.Columns[4].Width = 96;
        grid.Columns[5].Width = 120;
        grid.Columns[6].Width = 100;
        grid.Columns[7].Width = 120;

        grid.RowPrePaint += (_, e) =>
        {
            if (e.RowIndex >= 0) e.PaintParts &= ~DataGridViewPaintParts.Focus;
        };

        // Progress bar en columna Avance
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 4) return;
            e.PaintBackground(e.ClipBounds, true);
            var rect = e.CellBounds;
            int pad = 6;
            int barW = Math.Max(20, rect.Width - pad * 2 - 36);
            int barH = 8;
            var barRect = new Rectangle(rect.X + pad, rect.Y + (rect.Height - barH) / 2, barW, barH);

            var val = e.FormattedValue?.ToString() ?? "";
            int pct = 0;
            if (decimal.TryParse(val.Replace("%", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal dv))
                pct = Math.Min(100, Math.Max(0, (int)(dv * 100m)));

            using var bgBrush = new SolidBrush(AppTheme.Qubi.ContextBorder);
            using var bgPath = AppTheme.RoundedRect(barRect, 3);
            if (bgPath != null) e.Graphics.FillPath(bgBrush, bgPath);
            if (pct > 0)
            {
                var fillRect = new Rectangle(barRect.X, barRect.Y, Math.Max(4, barRect.Width * pct / 100), barH);
                Color barColor = pct >= 80 ? AppTheme.Green : pct >= 50 ? AppTheme.Amber : AppTheme.Red;
                using var fillBrush = new SolidBrush(barColor);
                using var fillPath = AppTheme.RoundedRect(fillRect, 3);
                if (fillPath != null) e.Graphics.FillPath(fillBrush, fillPath);
            }
            TextRenderer.DrawText(e.Graphics, val, AppTheme.Fonts.Micro(), new Rectangle(rect.X + pad + barW + 2, rect.Y, 34, rect.Height), AppTheme.Muted, TextFormatFlags.VerticalCenter);
            e.Handled = true;
        };

        // Status badge en columna Estado
        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
            e.PaintBackground(e.ClipBounds, true);
            string status = e.FormattedValue?.ToString() ?? "";
            (Color bg, Color fg) = status switch
            {
                "Completo"   => (AppTheme.Qubi.SuccessBg, AppTheme.Qubi.SuccessText),
                "En revisión"=> (AppTheme.Qubi.WarningBg, AppTheme.Qubi.WarningText),
                "Sin precio" => (AppTheme.Qubi.ErrorBg,   AppTheme.Qubi.ErrorText),
                _            => (AppTheme.Qubi.InfoBg,    AppTheme.Qubi.InfoText),
            };
            var rect = e.CellBounds;
            int bw = Math.Min(80, rect.Width - 8), bh = 18;
            var badgeRect = new Rectangle(rect.X + (rect.Width - bw) / 2, rect.Y + (rect.Height - bh) / 2, bw, bh);
            using var bgBrush = new SolidBrush(bg);
            using var badgePath = AppTheme.RoundedRect(badgeRect, 4);
            if (badgePath != null) e.Graphics.FillPath(bgBrush, badgePath);
            TextRenderer.DrawText(e.Graphics, status, AppTheme.Fonts.Micro(FontStyle.Bold), badgeRect, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            e.Handled = true;
        };

        card.Controls.Add(grid);
        grid.BringToFront();

        var topRows = rows.Take(12).ToList();
        decimal total = Math.Max(0m, topRows.Sum(x => x.TotalUf));

        var itemTotals = cost.Origenes
            .Where(o => !string.IsNullOrWhiteSpace(o.ItemId))
            .GroupBy(o => o.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (Mat: g.Sum(o => o.MaterialesUf), Mo: g.Sum(o => o.ManoObraUf)), StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < topRows.Count; i++)
        {
            var row = topRows[i];
            string itemKey = string.IsNullOrWhiteSpace(row.Item) ? row.Partida : row.Item;
            var (matUf, moUf) = itemTotals.TryGetValue(itemKey, out var t) ? t : (row.TotalUf * 0.6m, row.TotalUf * 0.4m);

            decimal itemCost = matUf + moUf;
            decimal avance = itemCost > 0m ? Math.Min(100m, row.TotalUf / itemCost) : 0m;

            string estado = avance >= 0.8m ? "Completo"
                : avance >= 0.1m ? "En revisión"
                : matUf == 0m ? "Sin precio"
                : "Cubicando";

            int idx = grid.Rows.Add(
                i + 1,
                row.Item,
                row.Partida,
                estado,
                (avance).ToString("P0"),
                FormatMoneyFromUf(matUf),
                FormatMoneyFromUf(moUf),
                FormatMoneyFromUf(row.TotalUf));

            if (row.TotalUf / Math.Max(1m, total) >= 0.05m)
                grid.Rows[idx].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("-", "-", "Sin partidas valorizadas", "-", "-", "-", "-", "-");

        return card;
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
