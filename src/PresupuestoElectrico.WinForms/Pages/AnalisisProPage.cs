using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PresupuestoElectrico;

// ── Control animado de gauge (antes en MainForm.AnalisisPro.cs) ──────────────
public sealed class AnimatedGaugeRing : Control
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private float animatedPct = 0F;
    private float targetPct = 0F;

    public string Title { get; set; } = "Indicador";
    public string ValueText { get; set; } = "0%";
    public string Subtitle { get; set; } = "";
    public Color AccentColor { get; set; } = AppTheme.Blue;
    public Color TrackColor { get; set; } = Color.FromArgb(226, 232, 242);
    public Color TextColor { get; set; } = Color.FromArgb(15, 28, 50);
    public Color MutedColor { get; set; } = Color.FromArgb(90, 102, 120);

    public float TargetPct
    {
        get => targetPct;
        set
        {
            targetPct = Math.Max(0F, Math.Min(1F, value));
            if (!timer.Enabled) timer.Start();
        }
    }

    public AnimatedGaugeRing()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        DoubleBuffered = true;
        timer.Tick += (_, _) => AnimateStep();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Stop(); timer.Dispose(); }
        base.Dispose(disposing);
    }

    private void AnimateStep()
    {
        float diff = targetPct - animatedPct;
        if (Math.Abs(diff) < 0.006F) { animatedPct = targetPct; timer.Stop(); }
        else animatedPct += diff * 0.14F;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        int size = Math.Min(Width - 24, Height - 60);
        size = Math.Max(60, size);
        var rect = new Rectangle((Width - size) / 2, 28, size, size);

        using var track = new Pen(TrackColor, 14) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new Pen(AccentColor, 14) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(track, rect, -220F, 260F);
        g.DrawArc(fill, rect, -220F, 260F * animatedPct);

        using var titleB = new SolidBrush(MutedColor);
        using var valueB = new SolidBrush(TextColor);
        using var subB = new SolidBrush(MutedColor);
        var titleFont = AppTheme.Fonts.Caption(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Body(FontStyle.Bold);
        var subFont = AppTheme.Fonts.Micro();

        var ms = g.MeasureString(Title, titleFont);
        g.DrawString(Title, titleFont, titleB, (Width - ms.Width) / 2F, 6F);
        var ms2 = g.MeasureString(ValueText, valueFont);
        g.DrawString(ValueText, valueFont, valueB, (Width - ms2.Width) / 2F, rect.Top + (rect.Height - ms2.Height) / 2F - 8F);
        var ms3 = g.MeasureString(Subtitle, subFont);
        g.DrawString(Subtitle, subFont, subB, (Width - ms3.Width) / 2F, rect.Bottom + 4F);
    }
}

// ── Página análisis PRO ───────────────────────────────────────────────────────
public sealed class AnalisisProPage : UserControl
{
    private readonly CostBreakdown cost;
    private readonly int lineasCubicadas;
    private readonly decimal gastosGeneralesPct;
    private readonly decimal utilidadPct;
    private readonly List<CubicacionRow> cubicacion;
    private readonly List<ItemizadoRow> itemizado;
    private readonly List<(string Categoria, decimal Total)> categoryTotals;
    private readonly List<(string Label, decimal Total, decimal Acumulado)> sCurveData;
    private readonly List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> materialTotals;
    private readonly Func<decimal, string> formatMoney;
    private readonly Func<decimal, string> formatMoneyCompact;
    private readonly IBudgetCalculationService budgetCalc;

    private readonly ToolTip chartTooltip = new() { AutomaticDelay = 120, AutoPopDelay = 9000, InitialDelay = 120, ReshowDelay = 80, ShowAlways = true };
    private readonly Dictionary<Control, List<ChartHit>> chartHits = new();

    private sealed class ChartHit
    {
        public RectangleF Bounds { get; init; }
        public string Text { get; init; } = "";
        public bool IsPie { get; init; }
        public float StartAngle { get; init; }
        public float SweepAngle { get; init; }
    }

    public AnalisisProPage(
        CostBreakdown cost,
        int lineasCubicadas,
        decimal gastosGeneralesPct,
        decimal utilidadPct,
        List<CubicacionRow> cubicacion,
        List<ItemizadoRow> itemizado,
        List<(string Categoria, decimal Total)> categoryTotals,
        List<(string Label, decimal Total, decimal Acumulado)> sCurveData,
        List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> materialTotals,
        Func<decimal, string> formatMoney,
        Func<decimal, string> formatMoneyCompact,
        IBudgetCalculationService budgetCalc)
    {
        this.cost = cost;
        this.lineasCubicadas = lineasCubicadas;
        this.gastosGeneralesPct = gastosGeneralesPct;
        this.utilidadPct = utilidadPct;
        this.cubicacion = cubicacion;
        this.itemizado = itemizado;
        this.categoryTotals = categoryTotals;
        this.sCurveData = sCurveData;
        this.materialTotals = materialTotals;
        this.formatMoney = formatMoney;
        this.formatMoneyCompact = formatMoneyCompact;
        this.budgetCalc = budgetCalc;

        BackColor = AppTheme.Bg;
        Dock = DockStyle.Fill;
        Build();
    }

    private void Build()
    {
        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0)
        };
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(shell);

        shell.Controls.Add(BuildHeader(), 0, 0);

        var scroll = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        shell.Controls.Add(scroll, 0, 1);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 860,
            ColumnCount = 4,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 330));
        scroll.Controls.Add(grid);

        grid.Controls.Add(ChartCard("DONUT POR CATEGORÍA", "Costo directo por categoría", DrawDonut), 0, 0);
        grid.Controls.Add(ChartCard("CURVA S", "Real vs línea planificada", DrawSCurve), 1, 0);
        grid.Controls.Add(ChartCard("COMPARATIVA POR ÁREA", "Materiales vs M.O.", DrawAreaComparison), 2, 0);
        grid.Controls.Add(ChartCard("PARETO TOP MATERIALES", "Ranking 80/20", DrawPareto), 3, 0);
        grid.Controls.Add(ChartCard("WATERFALL DE VENTA", "Cascada acumulada con conectores", DrawWaterfall), 0, 1);
        grid.Controls.Add(ChartCard("TREEMAP CATEGORÍAS", "Peso relativo visual", DrawTreemap), 1, 1);
        grid.Controls.Add(BuildGaugesCard(), 2, 1);
        grid.Controls.Add(ChartCard("HEATMAP COSTO/TIPO", "Ítem vs tipo de costo", DrawHeatmapItemType), 3, 1);

        var matrix = BuildAreaHeatmapGrid();
        grid.Controls.Add(matrix, 0, 2);
        grid.SetColumnSpan(matrix, 4);
    }

    // ── Header ────────────────────────────────────────────────────────────────
    private Control BuildHeader()
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(18, 10, 18, 10)
        };
        card.Paint += (_, e) => AppTheme.DrawElevatedCard(e.Graphics,
            new Rectangle(0, 0, card.Width - 1, card.Height - 1),
            AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.White
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        card.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Dashboard Analítico PRO",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        layout.Controls.Add(HeaderKpi("Costo directo", formatMoney(cost.CostoDirectoUf)), 1, 0);
        layout.Controls.Add(HeaderKpi("Total venta", formatMoney(cost.TotalVentaUf)), 2, 0);
        layout.Controls.Add(HeaderKpi("Líneas cubicadas", lineasCubicadas.ToString("N0")), 3, 0);
        return card;
    }

    private static Control HeaderKpi(string label, string value)
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = AppTheme.Pad(6, 2, 0, 2),
            Padding = AppTheme.Pad(10, 4, 10, 4)
        };
        p.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, p.Width - 1, p.Height - 1), 12);
            using var bg = new SolidBrush(Color.FromArgb(247, 250, 255));
            using var pen = new Pen(Color.FromArgb(221, 230, 242));
            e.Graphics.FillPath(bg, path);
            e.Graphics.DrawPath(pen, path);
        };
        p.Controls.Add(new Label { Dock = DockStyle.Top, Height = 22, Text = label, ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Caption(FontStyle.Bold), TextAlign = ContentAlignment.BottomLeft, BackColor = Color.Transparent });
        p.Controls.Add(new Label { Dock = DockStyle.Fill, Text = value, ForeColor = AppTheme.Navy, Font = AppTheme.Fonts.Subtitle(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = Color.Transparent });
        return p;
    }

    // ── Chart card ────────────────────────────────────────────────────────────
    private Panel ChartCard(string title, string subtitle, Action<Control, Graphics, Point?> draw)
    {
        var card = MakeCard(title, subtitle);
        card.Padding = AppTheme.Pad(10, 48, 10, 10);

        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White, Cursor = Cursors.Cross };
        panel.Paint += (_, e) => draw(panel, e.Graphics, panel.PointToClient(Cursor.Position));
        panel.MouseMove += (s, e) =>
        {
            if (s is not Control c) return;
            if (!chartHits.TryGetValue(c, out var hits) || hits.Count == 0) { chartTooltip.Hide(c); return; }
            var hit = hits.FirstOrDefault(h => HitTest(h, e.Location));
            if (hit == null) chartTooltip.Hide(c);
            else chartTooltip.SetToolTip(c, hit.Text);
        };
        panel.MouseLeave += (_, _) => chartTooltip.Hide(panel);
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private static bool HitTest(ChartHit hit, Point point)
    {
        if (!hit.Bounds.Contains(point)) return false;
        if (!hit.IsPie) return true;
        float cx = hit.Bounds.Left + hit.Bounds.Width / 2F;
        float cy = hit.Bounds.Top + hit.Bounds.Height / 2F;
        float dx = point.X - cx, dy = point.Y - cy;
        double angle = (Math.Atan2(dy, dx) * 180.0 / Math.PI + 360.0) % 360.0;
        double start = (hit.StartAngle + 360.0) % 360.0;
        double end = (start + hit.SweepAngle) % 360.0;
        if (hit.SweepAngle >= 360F) return true;
        return start <= end ? angle >= start && angle <= end : angle >= start || angle <= end;
    }

    private void SetHits(Control c, List<ChartHit> hits) => chartHits[c] = hits;

    // ── Palette & helpers ─────────────────────────────────────────────────────
    private static Color[] Palette() => new[]
    {
        AppTheme.Navy, AppTheme.Blue, AppTheme.Green, AppTheme.Orange,
        Color.FromArgb(145, 75, 190), Color.FromArgb(90, 95, 210),
        Color.FromArgb(40, 135, 155), Color.FromArgb(210, 82, 95)
    };

    private static void DrawTitle(Graphics g, string text, Rectangle area)
    {
        using var brush = new SolidBrush(AppTheme.TextDark);
        g.DrawString(text, AppTheme.Fonts.Caption(FontStyle.Bold), brush, area.Left, area.Top);
    }

    private void DrawEmpty(Graphics g, Control c, string msg)
    {
        using var brush = new SolidBrush(AppTheme.Muted);
        g.DrawString(msg, AppTheme.Fonts.Caption(), brush, 18, 28);
        SetHits(c, new List<ChartHit>());
    }

    private static string Short(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    private static decimal Planned(int index, int count)
    {
        if (count <= 1) return 1m;
        decimal t = Math.Max(0m, Math.Min(1m, (index + 1m) / count));
        return t * t * (3m - 2m * t);
    }

    // ── DONUT ─────────────────────────────────────────────────────────────────
    private void DrawDonut(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Distribución de costo directo", new Rectangle(14, 10, c.Width, 20));

        var values = categoryTotals.Where(x => x.Total > 0).Take(8).ToList();
        decimal total = values.Sum(x => x.Total);
        if (values.Count == 0 || total <= 0) { DrawEmpty(g, c, "Sin datos por categoría."); return; }

        var hits = new List<ChartHit>();
        var colors = Palette();
        int size = Math.Min(Math.Max(112, c.Height - 78), Math.Max(112, c.Width / 2 - 28));
        var rect = new Rectangle(16, 40, size, size);
        float start = -90F;

        for (int i = 0; i < values.Count; i++)
        {
            float sweep = (float)(values[i].Total / total * 360m);
            using var brush = new SolidBrush(colors[i % colors.Length]);
            g.FillPie(brush, rect, start, sweep);
            hits.Add(new ChartHit { Bounds = rect, IsPie = true, StartAngle = start, SweepAngle = sweep, Text = $"{values[i].Categoria}\n{values[i].Total / total:P1}\n{formatMoney(values[i].Total)}" });
            start += sweep;
        }

        using var white = new SolidBrush(Color.White);
        int inner = (int)(size * 0.58);
        g.FillEllipse(white, rect.Left + (size - inner) / 2, rect.Top + (size - inner) / 2, inner, inner);
        using var pen = new Pen(Color.White, 2F);
        g.DrawEllipse(pen, rect);

        var centerFont = AppTheme.Fonts.BodySmall(FontStyle.Bold);
        using var centerBrush = new SolidBrush(AppTheme.Navy);
        string totalText = formatMoneyCompact(total);
        var ms = g.MeasureString(totalText, centerFont);
        g.DrawString(totalText, centerFont, centerBrush, rect.Left + (rect.Width - ms.Width) / 2, rect.Top + (rect.Height - ms.Height) / 2);

        var small = AppTheme.Fonts.Micro();
        using var dark = new SolidBrush(AppTheme.TextDark);
        using var muted = new SolidBrush(AppTheme.Muted);
        int legendX = rect.Right + 18, y = 42;
        for (int i = 0; i < values.Count; i++)
        {
            using var b = new SolidBrush(colors[i % colors.Length]);
            g.FillEllipse(b, legendX, y + 4, 10, 10);
            g.DrawString(Short(values[i].Categoria, 22), small, dark, legendX + 16, y);
            g.DrawString($"{values[i].Total / total:P1}", small, muted, legendX + 16, y + 12);
            y += 26;
        }
        SetHits(c, hits);
    }

    // ── CURVA S ───────────────────────────────────────────────────────────────
    private void DrawSCurve(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Curva S real vs planificada", new Rectangle(14, 10, c.Width, 20));

        var data = sCurveData;
        decimal total = data.LastOrDefault().Acumulado;
        if (data.Count == 0 || total <= 0) { DrawEmpty(g, c, "Sin datos para curva S."); return; }

        var plot = new Rectangle(46, 42, Math.Max(160, c.Width - 72), Math.Max(120, c.Height - 86));
        using var gridPen = new Pen(Color.FromArgb(229, 235, 244));
        using var axisPen = new Pen(Color.FromArgb(160, 172, 190));
        using var plannedPen = new Pen(Color.FromArgb(145, 152, 165), 2.1F) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round };
        using var linePen = new Pen(AppTheme.Blue, 2.7F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fillBrush = new SolidBrush(Color.FromArgb(32, AppTheme.Blue));
        var small = AppTheme.Fonts.Micro();
        using var muted = new SolidBrush(AppTheme.Muted);
        using var dark = new SolidBrush(AppTheme.TextDark);

        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Bottom - i * plot.Height / 4;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            g.DrawString($"{i * 25}%", small, muted, 10, y - 7);
        }
        g.DrawRectangle(axisPen, plot);

        var points = new List<PointF>();
        var plannedPts = new List<PointF>();
        var hits = new List<ChartHit>();

        for (int i = 0; i < data.Count; i++)
        {
            float x = data.Count == 1 ? plot.Right : plot.Left + (float)i / (data.Count - 1) * plot.Width;
            decimal realRatio = data[i].Acumulado / total;
            decimal plannedRatio = Planned(i, data.Count);
            float y = plot.Bottom - (float)realRatio * plot.Height;
            float plannedY = plot.Bottom - (float)plannedRatio * plot.Height;
            points.Add(new PointF(x, y));
            plannedPts.Add(new PointF(x, plannedY));
            decimal plannedValue = total * plannedRatio;
            decimal delta = data[i].Acumulado - plannedValue;
            hits.Add(new ChartHit { Bounds = new RectangleF(x - 9, y - 9, 18, 18), Text = $"{data[i].Label}\nReal: {realRatio:P1} · {formatMoney(data[i].Acumulado)}\nPlan: {plannedRatio:P1} · {formatMoney(plannedValue)}\nDelta: {formatMoney(delta)}" });
        }

        if (points.Count >= 2)
        {
            var fill = new List<PointF> { new(plot.Left, plot.Bottom) };
            fill.AddRange(points);
            fill.Add(new PointF(points[^1].X, plot.Bottom));
            g.FillPolygon(fillBrush, fill.ToArray());
            g.DrawLines(plannedPen, plannedPts.ToArray());
            g.DrawLines(linePen, points.ToArray());
        }
        else if (plannedPts.Count >= 2)
            g.DrawLines(plannedPen, plannedPts.ToArray());

        using var pointBrush = new SolidBrush(AppTheme.Blue);
        int step = Math.Max(1, points.Count / 7);
        for (int i = 0; i < points.Count; i++)
        {
            g.FillEllipse(pointBrush, points[i].X - 3, points[i].Y - 3, 6, 6);
            if (i % step == 0 || i == points.Count - 1)
                g.DrawString((data[i].Acumulado / total).ToString("P0"), small, dark, points[i].X - 12, points[i].Y - 18);
        }

        using var legendReal = new Pen(AppTheme.Blue, 2.4F);
        using var legendPlan = new Pen(Color.FromArgb(145, 152, 165), 2F) { DashStyle = DashStyle.Dash };
        int ly = c.Height - 22;
        g.DrawLine(legendReal, plot.Left, ly, plot.Left + 24, ly);
        g.DrawString("Real", small, dark, plot.Left + 30, ly - 8);
        g.DrawLine(legendPlan, plot.Left + 78, ly, plot.Left + 102, ly);
        g.DrawString("Planificada", small, muted, plot.Left + 108, ly - 8);

        SetHits(c, hits);
    }

    // ── AREA COMPARISON ───────────────────────────────────────────────────────
    private void DrawAreaComparison(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Comparativa por área", new Rectangle(14, 10, c.Width, 20));

        var values = budgetCalc.GetAreaCostBreakdown(cubicacion).Where(x => x.Total > 0).Take(6).ToList();
        if (values.Count == 0) { DrawEmpty(g, c, "Sin áreas valorizadas."); return; }

        var plot = new Rectangle(96, 42, Math.Max(160, c.Width - 128), Math.Max(110, c.Height - 74));
        decimal max = values.Max(x => x.Total);
        int rowH = Math.Max(20, plot.Height / Math.Max(1, values.Count));
        using var dark = new SolidBrush(AppTheme.TextDark);
        using var muted = new SolidBrush(AppTheme.Muted);
        var hits = new List<ChartHit>();

        for (int i = 0; i < values.Count; i++)
        {
            int y = plot.Top + i * rowH + 3;
            int wMat = max > 0 ? (int)(values[i].Material / max * plot.Width) : 0;
            int wMo = max > 0 ? (int)(values[i].ManoObra / max * plot.Width) : 0;
            g.DrawString(Short(values[i].Area, 14), AppTheme.Fonts.Micro(), dark, 8, y + 4);
            var r1 = new Rectangle(plot.Left, y, Math.Max(1, wMat), Math.Max(8, rowH / 2 - 2));
            var r2 = new Rectangle(plot.Left, y + rowH / 2, Math.Max(1, wMo), Math.Max(8, rowH / 2 - 2));
            using var b1 = new SolidBrush(AppTheme.Blue);
            using var b2 = new SolidBrush(AppTheme.Green);
            g.FillRectangle(b1, r1);
            g.FillRectangle(b2, r2);
            g.DrawString(formatMoneyCompact(values[i].Total), AppTheme.Fonts.Micro(), muted, plot.Left + Math.Max(wMat, wMo) + 6, y + 3);
            hits.Add(new ChartHit { Bounds = r1, Text = $"{values[i].Area}\nMateriales: {formatMoney(values[i].Material)}" });
            hits.Add(new ChartHit { Bounds = r2, Text = $"{values[i].Area}\nM.O.: {formatMoney(values[i].ManoObra)}" });
        }
        g.DrawString("Azul: Materiales · Verde: M.O.", AppTheme.Fonts.Micro(FontStyle.Bold), muted, plot.Left, c.Height - 20);
        SetHits(c, hits);
    }

    // ── PARETO ────────────────────────────────────────────────────────────────
    private void DrawPareto(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Pareto de materiales", new Rectangle(14, 10, c.Width, 20));

        var values = materialTotals.Where(x => x.Total > 0).Take(8).ToList();
        decimal total = materialTotals.Where(x => x.Total > 0).Sum(x => x.Total);
        if (values.Count == 0 || total <= 0) { DrawEmpty(g, c, "Sin materiales valorizados."); return; }

        var plot = new Rectangle(42, 42, Math.Max(160, c.Width - 72), Math.Max(110, c.Height - 82));
        decimal max = values.Max(x => x.Total);
        int gap = Math.Max(26, plot.Width / Math.Max(1, values.Count));
        int barW = Math.Min(34, Math.Max(18, gap - 8));
        decimal acc = 0m;
        var points = new List<PointF>();
        var hits = new List<ChartHit>();
        using var gridPen = new Pen(Color.FromArgb(229, 235, 244));
        using var barBrush = new SolidBrush(AppTheme.Navy);
        using var linePen = new Pen(AppTheme.Orange, 2.2F) { LineJoin = LineJoin.Round };
        using var muted = new SolidBrush(AppTheme.Muted);

        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Bottom - i * plot.Height / 4;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
        }
        for (int i = 0; i < values.Count; i++)
        {
            int h = max > 0 ? (int)(values[i].Total / max * plot.Height) : 0;
            int x = plot.Left + i * gap + (gap - barW) / 2;
            var rect = new Rectangle(x, plot.Bottom - h, barW, h);
            g.FillRectangle(barBrush, rect);
            acc += values[i].Total;
            float px = x + barW / 2F, py = plot.Bottom - (float)(acc / total) * plot.Height;
            points.Add(new PointF(px, py));
            g.DrawString(Short(values[i].Codigo, 7), AppTheme.Fonts.Micro(), muted, x - 4, plot.Bottom + 4);
            hits.Add(new ChartHit { Bounds = rect, Text = $"{values[i].Codigo}\n{Short(values[i].Descripcion, 45)}\n{formatMoney(values[i].Total)}" });
        }
        if (points.Count >= 2) g.DrawLines(linePen, points.ToArray());
        using var dot = new SolidBrush(AppTheme.Orange);
        foreach (var p in points) g.FillEllipse(dot, p.X - 3, p.Y - 3, 6, 6);
        g.DrawString("Línea naranja: acumulado %", AppTheme.Fonts.Micro(), muted, plot.Left, c.Height - 18);
        SetHits(c, hits);
    }

    // ── WATERFALL ─────────────────────────────────────────────────────────────
    private void DrawWaterfall(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Waterfall acumulado de venta", new Rectangle(14, 10, c.Width, 20));

        var steps = new List<(string Label, decimal Value, bool IsTotal, Color Color)>
        {
            ("Material", cost.MaterialesUf, false, AppTheme.Blue),
            ("M.O.", cost.ManoObraUf, false, AppTheme.Green),
            ("GG", cost.GastosGeneralesUf, false, AppTheme.Orange),
            ("Utilidad", cost.UtilidadUf, false, Color.FromArgb(145, 75, 190)),
            ("Venta", cost.TotalVentaUf, true, AppTheme.Navy)
        };
        if (cost.TotalVentaUf <= 0) { DrawEmpty(g, c, "Sin costos para waterfall."); return; }

        var bars = new List<(string Label, decimal From, decimal To, decimal Value, bool IsTotal, Color Color)>();
        decimal running = 0m;
        foreach (var step in steps)
        {
            if (step.IsTotal) bars.Add((step.Label, 0m, step.Value, step.Value, true, step.Color));
            else { decimal from = running; running += step.Value; bars.Add((step.Label, from, running, step.Value, false, step.Color)); }
        }

        decimal min = Math.Min(0m, bars.Min(x => Math.Min(x.From, x.To)));
        decimal max = Math.Max(cost.TotalVentaUf, bars.Max(x => Math.Max(x.From, x.To)));
        decimal padding = Math.Max(0.01m, (max - min) * 0.10m);
        min -= padding; max += padding;
        decimal range = Math.Max(0.01m, max - min);
        var plot = new Rectangle(42, 46, Math.Max(180, c.Width - 74), Math.Max(110, c.Height - 84));
        int gap = plot.Width / bars.Count, barW = Math.Min(46, Math.Max(24, gap - 18));
        var hits = new List<ChartHit>();
        using var dark = new SolidBrush(AppTheme.TextDark);
        using var muted = new SolidBrush(AppTheme.Muted);
        using var gridPen = new Pen(Color.FromArgb(229, 235, 244));
        using var axisPen = new Pen(Color.FromArgb(160, 172, 190));
        using var connector = new Pen(Color.FromArgb(155, 164, 180), 1.2F) { DashStyle = DashStyle.Dash };

        int Y(decimal value) => plot.Bottom - (int)((value - min) / range * plot.Height);

        for (int i = 0; i <= 4; i++)
        {
            decimal v = min + range * i / 4m;
            int y = Y(v);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            g.DrawString(formatMoneyCompact(v), AppTheme.Fonts.Micro(), muted, 2, y - 7);
        }
        g.DrawRectangle(axisPen, plot);

        for (int i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            int x = plot.Left + i * gap + (gap - barW) / 2;
            int yFrom = Y(bar.From), yTo = Y(bar.To);
            int top = Math.Min(yFrom, yTo), height = Math.Max(2, Math.Abs(yFrom - yTo));
            var rect = new Rectangle(x, top, barW, height);
            using var fill = new SolidBrush(bar.Color);
            using var outline = new Pen(Color.FromArgb(70, 0, 0, 0));
            g.FillRectangle(fill, rect);
            g.DrawRectangle(outline, rect);
            if (i < bars.Count - 1)
            {
                int nextX = plot.Left + (i + 1) * gap + (gap - barW) / 2;
                g.DrawLine(connector, x + barW, yTo, nextX, yTo);
            }
            g.DrawString(bar.Label, AppTheme.Fonts.Micro(), muted, x - 4, plot.Bottom + 5);
            g.DrawString(formatMoneyCompact(bar.Value), AppTheme.Fonts.Micro(), dark, x - 10, Math.Max(plot.Top + 2, top - 16));
            hits.Add(new ChartHit { Bounds = rect, Text = $"{bar.Label}\nInicio: {formatMoney(bar.From)}\nFin: {formatMoney(bar.To)}\nValor: {formatMoney(bar.Value)}" });
        }
        SetHits(c, hits);
    }

    // ── TREEMAP ───────────────────────────────────────────────────────────────
    private void DrawTreemap(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Treemap por categoría", new Rectangle(14, 10, c.Width, 20));

        var values = categoryTotals.Where(x => x.Total > 0).Take(8).ToList();
        decimal total = values.Sum(x => x.Total);
        if (values.Count == 0 || total <= 0) { DrawEmpty(g, c, "Sin categorías para treemap."); return; }

        var area = new Rectangle(14, 42, Math.Max(140, c.Width - 28), Math.Max(110, c.Height - 56));
        var colors = Palette();
        var hits = new List<ChartHit>();
        int x = area.Left, y = area.Top, remainingW = area.Width, remainingH = area.Height;
        bool horizontal = true;
        decimal remaining = total;
        using var white = new SolidBrush(Color.White);
        var font = AppTheme.Fonts.Micro(FontStyle.Bold);

        for (int i = 0; i < values.Count; i++)
        {
            bool last = i == values.Count - 1;
            decimal frac = remaining > 0 ? values[i].Total / remaining : 0;
            Rectangle rect;
            if (horizontal) { int w = last ? remainingW : Math.Max(18, (int)(remainingW * frac)); rect = new Rectangle(x, y, w, remainingH); x += w; remainingW -= w; }
            else { int h = last ? remainingH : Math.Max(18, (int)(remainingH * frac)); rect = new Rectangle(x, y, remainingW, h); y += h; remainingH -= h; }
            horizontal = !horizontal;
            remaining -= values[i].Total;
            using var b = new SolidBrush(colors[i % colors.Length]);
            g.FillRectangle(b, rect);
            g.DrawRectangle(Pens.White, rect);
            if (rect.Width > 48 && rect.Height > 34)
            {
                g.DrawString(Short(values[i].Categoria, Math.Max(8, rect.Width / 9)), font, white, rect.Left + 6, rect.Top + 6);
                g.DrawString((values[i].Total / total).ToString("P1"), font, white, rect.Left + 6, rect.Top + 20);
            }
            hits.Add(new ChartHit { Bounds = rect, Text = $"{values[i].Categoria}\n{values[i].Total / total:P1}\n{formatMoney(values[i].Total)}" });
        }
        SetHits(c, hits);
    }

    // ── GAUGES ────────────────────────────────────────────────────────────────
    private Panel BuildGaugesCard()
    {
        var card = MakeCard("GAUGES ANIMADOS", "Margen, riesgo y avance con anillo animado");
        card.Padding = AppTheme.Pad(10, 48, 10, 10);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White, Margin = AppTheme.Pad(0) };
        for (int i = 0; i < 3; i++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        card.Controls.Add(layout);
        layout.BringToFront();

        decimal marginPct = cost.TotalVentaUf > 0 ? (cost.TotalVentaUf - cost.CostoDirectoUf) / cost.TotalVentaUf * 100m : 0m;
        decimal riskPct = Math.Min(100m, Math.Max(0m, gastosGeneralesPct + utilidadPct));
        decimal density = cost.UfM2 > 0 ? Math.Min(100m, cost.UfM2 / 8m * 100m) : 0m;

        layout.Controls.Add(Gauge("Margen", marginPct, 35m, $"{marginPct:N1}%", "Venta - directo", AppTheme.Green), 0, 0);
        layout.Controls.Add(Gauge("Riesgo", riskPct, 60m, $"{riskPct:N1}%", "GG + utilidad", AppTheme.Orange), 1, 0);
        layout.Controls.Add(Gauge("UF/m²", density, 100m, cost.UfM2 > 0 ? cost.UfM2.ToString("N2") : "0.00", "densidad costo", AppTheme.Blue), 2, 0);
        return card;
    }

    private static AnimatedGaugeRing Gauge(string title, decimal value, decimal max, string valueText, string subtitle, Color accent)
    {
        decimal safeMax = max <= 0 ? 1m : max;
        return new AnimatedGaugeRing
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceXS),
            Title = title,
            ValueText = valueText,
            Subtitle = subtitle,
            AccentColor = accent,
            TextColor = AppTheme.Navy,
            MutedColor = AppTheme.Muted,
            TrackColor = Color.FromArgb(226, 232, 242),
            TargetPct = (float)Math.Max(0m, Math.Min(1m, value / safeMax))
        };
    }

    // ── HEATMAP ÍTEM/TIPO ─────────────────────────────────────────────────────
    private void DrawHeatmapItemType(Control c, Graphics g, Point? hover)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        DrawTitle(g, "Heatmap ítem / tipo", new Rectangle(14, 10, c.Width, 20));

        var rows = GetItemTypeRows().Take(6).ToList();
        if (rows.Count == 0) { DrawEmpty(g, c, "Sin matriz ítem/tipo."); return; }

        string[] cols = { "MAT", "MO", "OTRO" };
        var plot = new Rectangle(74, 44, Math.Max(140, c.Width - 92), Math.Max(110, c.Height - 64));
        int cellW = Math.Max(32, plot.Width / cols.Length), cellH = Math.Max(18, plot.Height / rows.Count);
        decimal max = rows.SelectMany(r => new[] { r.Mat, r.Mo, r.Otro }).DefaultIfEmpty(0).Max();
        using var dark = new SolidBrush(AppTheme.TextDark);
        using var muted = new SolidBrush(AppTheme.Muted);
        var hits = new List<ChartHit>();

        for (int j = 0; j < cols.Length; j++) g.DrawString(cols[j], AppTheme.Fonts.Micro(), dark, plot.Left + j * cellW + 4, 26);

        for (int i = 0; i < rows.Count; i++)
        {
            g.DrawString(Short(rows[i].Item, 10), AppTheme.Fonts.Micro(), muted, 6, plot.Top + i * cellH + 4);
            decimal[] vals = { rows[i].Mat, rows[i].Mo, rows[i].Otro };
            for (int j = 0; j < cols.Length; j++)
            {
                int alpha = max > 0 ? 32 + (int)(180m * vals[j] / max) : 32;
                var rect = new Rectangle(plot.Left + j * cellW, plot.Top + i * cellH, cellW - 2, cellH - 2);
                using var b = new SolidBrush(Color.FromArgb(alpha, AppTheme.Blue));
                g.FillRectangle(b, rect);
                g.DrawRectangle(Pens.White, rect);
                if (vals[j] > 0 && cellW > 48) g.DrawString(formatMoneyCompact(vals[j]), AppTheme.Fonts.Micro(), dark, rect.Left + 3, rect.Top + 3);
                hits.Add(new ChartHit { Bounds = rect, Text = $"{rows[i].Item}\n{cols[j]}: {formatMoney(vals[j])}" });
            }
        }
        SetHits(c, hits);
    }

    private List<(string Item, decimal Mat, decimal Mo, decimal Otro)> GetItemTypeRows()
    {
        var itemNames = itemizado.ToDictionary(
            x => x.Id,
            x => string.IsNullOrWhiteSpace(x.Item) ? Short(x.Descripcion, 18) : Short(x.Item + " " + x.Descripcion, 18),
            StringComparer.OrdinalIgnoreCase);

        return cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.UfTotal > 0)
            .GroupBy(x => x.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(grp =>
            {
                string item = itemNames.TryGetValue(grp.Key, out var name) ? name : grp.Key;
                decimal mat = grp.Where(x => string.Equals(x.Tipo, "MAT", StringComparison.OrdinalIgnoreCase)).Sum(x => x.UfTotal);
                decimal mo = grp.Where(x => string.Equals(x.Tipo, "MO", StringComparison.OrdinalIgnoreCase)).Sum(x => x.UfTotal);
                decimal otro = grp.Where(x => !string.Equals(x.Tipo, "MAT", StringComparison.OrdinalIgnoreCase) && !string.Equals(x.Tipo, "MO", StringComparison.OrdinalIgnoreCase)).Sum(x => x.UfTotal);
                return (Item: item, Mat: mat, Mo: mo, Otro: otro);
            })
            .Where(x => x.Mat + x.Mo + x.Otro > 0)
            .OrderByDescending(x => x.Mat + x.Mo + x.Otro)
            .ToList();
    }

    // ── AREA HEATMAP GRID ─────────────────────────────────────────────────────
    private Control BuildAreaHeatmapGrid()
    {
        var card = MakeCleanCard("MAPA DE CALOR PARTIDA × ÁREA", "DataGridView readonly con rampa blanco → #0F1C32 por columna");
        card.Padding = AppTheme.Pad(10, 48, 10, 10);

        var (areas, rows, maxByColumn) = GetHeatmapData();

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.BorderSoft,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            Font = AppTheme.Fonts.Table(),
            Tag = maxByColumn
        };
        AppTheme.ApplyProfessionalGridTheme(grid);
        EnableDoubleBuffer(grid);

        grid.Columns.Add("Partida", "PARTIDA");
        grid.Columns[0].Width = 260;
        grid.Columns[0].Frozen = true;
        grid.Columns[0].DefaultCellStyle.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        grid.Columns.Add("Total", "TOTAL UF");
        grid.Columns[1].Width = 105;
        grid.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        for (int i = 0; i < areas.Count; i++)
        {
            string colName = "Area" + i.ToString(CultureInfo.InvariantCulture);
            grid.Columns.Add(colName, Short(areas[i], 18));
            grid.Columns[colName].Width = 112;
            grid.Columns[colName].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        foreach (var row in rows)
        {
            int idx = grid.Rows.Add();
            grid.Rows[idx].Cells[0].Value = row.Item;
            grid.Rows[idx].Cells[1].Value = row.Total;
            for (int i = 0; i < areas.Count; i++)
            {
                decimal value = row.Values.TryGetValue(areas[i], out var v) ? v : 0m;
                grid.Rows[idx].Cells[i + 2].Value = value;
                grid.Rows[idx].Cells[i + 2].Tag = areas[i];
            }
        }

        if (rows.Count == 0)
        {
            grid.Columns.Clear();
            grid.Columns.Add("Info", "SIN DATOS");
            grid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Rows.Add("Sin partidas valorizadas por área para construir el mapa de calor.");
        }

        grid.CellFormatting += (s, e) =>
        {
            if (s is not DataGridView dg || e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle == null) return;
            var style = e.CellStyle;
            if (e.ColumnIndex == 0) { style.BackColor = Color.White; style.ForeColor = AppTheme.TextDark; return; }
            if (!TryCellDecimal(e.Value, out decimal val)) return;
            if (e.ColumnIndex == 1) { style.BackColor = Color.FromArgb(247, 250, 255); style.ForeColor = AppTheme.Navy; style.Font = AppTheme.Fonts.Caption(FontStyle.Bold); e.Value = val <= 0 ? "" : val.ToString("N3", CultureInfo.CurrentCulture); e.FormattingApplied = true; return; }
            var mbc = dg.Tag as Dictionary<int, decimal>;
            decimal colMax = mbc != null && mbc.TryGetValue(e.ColumnIndex, out var m) ? m : 0m;
            double ratio = Math.Max(0.0, Math.Min(1.0, colMax > 0 ? (double)(val / colMax) : 0.0));
            Color bg = HeatColor(ratio);
            style.BackColor = bg; style.ForeColor = ratio > 0.58 ? Color.White : AppTheme.TextDark;
            style.SelectionBackColor = bg; style.SelectionForeColor = style.ForeColor;
            e.Value = val <= 0 ? "" : val.ToString("N3", CultureInfo.CurrentCulture);
            e.FormattingApplied = true;
        };

        grid.CellToolTipTextNeeded += (s, e) =>
        {
            if (s is not DataGridView dg || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string item = Convert.ToString(dg.Rows[e.RowIndex].Cells[0].Value) ?? "Partida";
            if (e.ColumnIndex == 0) { e.ToolTipText = item; return; }
            string col = dg.Columns[e.ColumnIndex].HeaderText;
            if (TryCellDecimal(dg.Rows[e.RowIndex].Cells[e.ColumnIndex].Value, out decimal v))
                e.ToolTipText = $"{item}\n{col}: {formatMoney(v)}";
        };

        card.Controls.Add(grid);
        grid.BringToFront();
        return card;
    }

    private (List<string> Areas, List<(string Item, decimal Total, Dictionary<string, decimal> Values)> Rows, Dictionary<int, decimal> MaxByColumn) GetHeatmapData()
    {
        var areas = cubicacion
            .Where(x => x.UfTotal > 0)
            .Select(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .Take(14).ToList();

        var itemNames = itemizado.Where(x => !x.EsTitulo)
            .ToDictionary(x => x.Id, x => string.IsNullOrWhiteSpace(x.Item) ? Short(x.Descripcion, 48) : Short(x.Item + " " + x.Descripcion, 48), StringComparer.OrdinalIgnoreCase);

        var rows = cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.UfTotal > 0)
            .GroupBy(x => x.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(grp =>
            {
                string item = itemNames.TryGetValue(grp.Key, out var name) ? name : Short(grp.Key, 48);
                var values = areas.ToDictionary(a => a, _ => 0m, StringComparer.OrdinalIgnoreCase);
                foreach (var byArea in grp.GroupBy(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim(), StringComparer.OrdinalIgnoreCase))
                    if (values.ContainsKey(byArea.Key)) values[byArea.Key] = byArea.Sum(x => x.UfTotal);
                decimal total = values.Values.Sum();
                return (Item: item, Total: total, Values: values);
            })
            .Where(x => x.Total > 0)
            .OrderByDescending(x => x.Total)
            .Take(60).ToList();

        if (areas.Count == 0 && rows.Count == 0) return (areas, rows, new Dictionary<int, decimal>());

        var maxByColumn = new Dictionary<int, decimal>();
        for (int i = 0; i < areas.Count; i++)
        {
            string area = areas[i];
            maxByColumn[i + 2] = rows.Select(r => r.Values.TryGetValue(area, out var v) ? v : 0m).DefaultIfEmpty(0m).Max();
        }
        return (areas, rows, maxByColumn);
    }

    private static Color HeatColor(double ratio)
    {
        ratio = Math.Max(0.0, Math.Min(1.0, ratio));
        Color from = Color.White, to = Color.FromArgb(0x0F, 0x1C, 0x32);
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * ratio),
            (int)(from.G + (to.G - from.G) * ratio),
            (int)(from.B + (to.B - from.B) * ratio));
    }

    private static bool TryCellDecimal(object? value, out decimal result)
    {
        if (value is decimal d) { result = d; return true; }
        if (value == null) { result = 0m; return false; }
        return decimal.TryParse(Convert.ToString(value), NumberStyles.Any, CultureInfo.CurrentCulture, out result)
            || decimal.TryParse(Convert.ToString(value), NumberStyles.Any, CultureInfo.InvariantCulture, out result);
    }

    // ── UI helpers locales ────────────────────────────────────────────────────
    private static Panel MakeCard(string title, string subtitle)
    {
        var p = new SmoothPanel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), Padding = AppTheme.Pad(14, 56, 14, 14), BackColor = AppTheme.Panel };
        p.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };
        var lbl = new Label { Text = title, Location = new Point(18, 14), AutoSize = false, Size = new Size(320, 22), Font = AppTheme.Fonts.Subtitle(FontStyle.Bold), ForeColor = AppTheme.TextDark, AutoEllipsis = true };
        p.Controls.Add(lbl);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label { Text = subtitle, Location = new Point(18, 36), AutoSize = false, Size = new Size(320, 18), Font = AppTheme.Fonts.BodySmall(), ForeColor = AppTheme.Muted, AutoEllipsis = true };
            p.Controls.Add(sub);
            p.Resize += (_, _) => { lbl.Width = Math.Max(80, p.ClientSize.Width - 36); sub.Width = lbl.Width; };
        }
        else p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        return p;
    }

    private static Panel MakeCleanCard(string title, string subtitle)
    {
        var p = new SmoothPanel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceSM), Padding = AppTheme.Pad(14, 56, 14, 14), BackColor = AppTheme.Panel };
        p.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };
        var lbl = new Label { Text = title, Location = new Point(18, 14), AutoSize = false, Size = new Size(320, 22), Font = AppTheme.Fonts.Subtitle(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel, AutoEllipsis = true };
        p.Controls.Add(lbl);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label { Text = subtitle, Location = new Point(18, 36), AutoSize = false, Size = new Size(320, 18), Font = AppTheme.Fonts.BodySmall(), ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, AutoEllipsis = true };
            p.Controls.Add(sub);
            p.Resize += (_, _) => { lbl.Width = Math.Max(80, p.ClientSize.Width - 36); sub.Width = lbl.Width; };
        }
        else p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        return p;
    }

    private static void EnableDoubleBuffer(Control control)
    {
        try { typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(control, true, null); }
        catch { }
    }
}
