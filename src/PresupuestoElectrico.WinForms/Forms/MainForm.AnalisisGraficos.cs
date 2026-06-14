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
    private Panel BuildCategoryPieCard()
    {
        var card = Card("TORTA POR CATEGORÍA", "Distribución del costo directo por categoría de material");
        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White };
        panel.Paint += DrawMaterialCategoryPie;
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private Panel BuildSCurveCard()
    {
        var card = Card("CURVA S DE COSTOS ACUMULADOS", "Avance acumulado por orden de itemizado");
        var panel = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White };
        panel.Paint += DrawSCurveCost;
        card.Controls.Add(panel);
        panel.BringToFront();
        return card;
    }

    private List<(string Categoria, decimal Total)> GetMaterialCategoryTotals()
    {
        int cubicacionVersion = projectSession.GetScopeVersion("cubicacion");
        int materialesVersion = projectSession.GetScopeVersion("materiales");
        if (categoryTotalsCache != null &&
            categoryTotalsCacheCubicacionVersion == cubicacionVersion &&
            categoryTotalsCacheMaterialesVersion == materialesVersion)
            return categoryTotalsCache;

        var materialByCode = Materiales
            .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
            .GroupBy(m => m.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        categoryTotalsCache = Cubicacion
            .Where(c => !string.IsNullOrWhiteSpace(c.Codigo) && c.UfTotal > 0)
            .GroupBy(c =>
            {
                string code = c.Codigo.Trim();
                if (materialByCode.TryGetValue(code, out var material) && !string.IsNullOrWhiteSpace(material.Categoria))
                    return material.Categoria.Trim();
                if (!string.IsNullOrWhiteSpace(c.Tipo))
                    return c.Tipo.Trim();
                return "Sin categoría";
            }, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Categoria: g.Key, Total: g.Sum(x => x.UfTotal)))
            .OrderByDescending(x => x.Total)
            .ToList();

        categoryTotalsCacheCubicacionVersion = cubicacionVersion;
        categoryTotalsCacheMaterialesVersion = materialesVersion;
        return categoryTotalsCache;
    }

    private List<(string Label, decimal Total, decimal Acumulado)> GetSCurveData()
    {
        int cubicacionVersion = projectSession.GetScopeVersion("cubicacion");
        int itemizadoVersion = projectSession.GetScopeVersion("itemizado");
        if (sCurveCache != null &&
            sCurveCacheCubicacionVersion == cubicacionVersion &&
            sCurveCacheItemizadoVersion == itemizadoVersion)
            return sCurveCache;

        var result = new List<(string Label, decimal Total, decimal Acumulado)>();
        decimal acc = 0m;

        var itemOrder = Itemizado
            .Where(i => !i.EsTitulo)
            .Select(i => new
            {
                i.Id,
                Label = string.IsNullOrWhiteSpace(i.Item)
                    ? ShortLabel(i.Descripcion, 24)
                    : ShortLabel(i.Item + " " + i.Descripcion, 24)
            })
            .ToList();

        if (itemOrder.Count > 0)
        {
            var totalsByItem = Cubicacion
                .Where(c => !string.IsNullOrWhiteSpace(c.ItemId) && c.UfTotal > 0)
                .GroupBy(c => c.ItemId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);

            foreach (var item in itemOrder)
            {
                totalsByItem.TryGetValue(item.Id ?? "", out decimal total);
                if (total <= 0) continue;
                acc += total;
                result.Add((item.Label, total, acc));
            }
        }
        else
        {
            foreach (var group in Cubicacion
                         .Where(c => !string.IsNullOrWhiteSpace(c.Codigo) && c.UfTotal > 0)
                         .GroupBy(c => string.IsNullOrWhiteSpace(c.Area) ? "General" : c.Area.Trim())
                         .OrderByDescending(g => g.Sum(x => x.UfTotal)))
            {
                decimal total = group.Sum(x => x.UfTotal);
                acc += total;
                result.Add((ShortLabel(group.Key, 24), total, acc));
            }
        }

        sCurveCache = result;
        sCurveCacheCubicacionVersion = cubicacionVersion;
        sCurveCacheItemizadoVersion = itemizadoVersion;
        return sCurveCache;
    }

    private void DrawMaterialCategoryPie(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);

        var titleFont = AppTheme.Fonts.Body(FontStyle.Bold);
        var smallFont = AppTheme.Fonts.Caption();
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        using var mutedBrush = new SolidBrush(AppTheme.Muted);
        g.DrawString("COSTO POR CATEGORÍA", titleFont, textBrush, 16, 14);

        var values = GetMaterialCategoryTotals().Where(x => x.Total > 0).Take(7).ToList();
        decimal total = values.Sum(x => x.Total);
        if (values.Count == 0 || total <= 0)
        {
            g.DrawString("Sin datos valorizados para graficar.", smallFont, mutedBrush, 16, 44);
            return;
        }

        Color[] palette =
        {
            AppTheme.Navy,
            AppTheme.Blue,
            AppTheme.Green,
            AppTheme.Orange,
            Color.FromArgb(145, 75, 190),
            Color.FromArgb(90, 95, 210),
            Color.FromArgb(45, 132, 150)
        };

        int diameter = Math.Min(Math.Max(120, c.Height - 88), Math.Max(120, c.Width / 2 - 36));
        var pieRect = new Rectangle(20, 50, diameter, diameter);
        float start = -90f;

        for (int i = 0; i < values.Count; i++)
        {
            float sweep = total > 0 ? (float)(values[i].Total / total * 360m) : 0f;
            using var brush = new SolidBrush(palette[i % palette.Length]);
            g.FillPie(brush, pieRect, start, sweep);
            start += sweep;
        }

        using (var pen = new Pen(Color.White, 2))
            g.DrawEllipse(pen, pieRect);

        int legendX = pieRect.Right + 22;
        int legendY = 52;
        int rowH = 25;
        for (int i = 0; i < values.Count; i++)
        {
            decimal pct = total > 0 ? values[i].Total / total : 0;
            int y = legendY + i * rowH;
            using var b = new SolidBrush(palette[i % palette.Length]);
            g.FillRectangle(b, legendX, y + 4, 13, 13);
            g.DrawString(ShortLabel(values[i].Categoria, 24), smallFont, textBrush, legendX + 20, y);
            g.DrawString($"{pct:P1} · {FormatMoneyFromUfCompact(values[i].Total)}", smallFont, mutedBrush, legendX + 20, y + 11);
        }

        var centerFont = AppTheme.Fonts.Caption(FontStyle.Bold);
        string totalText = FormatMoneyFromUfCompact(total);
        var measure = g.MeasureString(totalText, centerFont);
        g.DrawString(totalText, centerFont, textBrush,
            pieRect.X + (pieRect.Width - measure.Width) / 2,
            pieRect.Y + (pieRect.Height - measure.Height) / 2);
    }

    private void DrawSCurveCost(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);

        var titleFont = AppTheme.Fonts.Body(FontStyle.Bold);
        var smallFont = AppTheme.Fonts.Micro();
        var axisFont = AppTheme.Fonts.Micro();
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        using var mutedBrush = new SolidBrush(AppTheme.Muted);
        g.DrawString("CURVA S — REAL VS PLANIFICADA", titleFont, textBrush, 18, 15);

        var data = GetSCurveData();
        decimal total = data.LastOrDefault().Acumulado;
        if (data.Count == 0 || total <= 0)
        {
            g.DrawString("Sin itemizado/cubicación valorizada para graficar.", smallFont, mutedBrush, 18, 45);
            return;
        }

        Rectangle plot = new Rectangle(60, 52, Math.Max(260, c.Width - 100), Math.Max(120, c.Height - 116));
        using var gridPen = new Pen(Color.FromArgb(228, 234, 242));
        using var axisPen = new Pen(Color.FromArgb(160, 172, 190));
        using var plannedPen = new Pen(Color.FromArgb(145, 152, 165), 2.1F) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round };
        using var linePen = new Pen(AppTheme.Blue, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fillBrush = new SolidBrush(Color.FromArgb(35, AppTheme.Blue));

        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Bottom - i * plot.Height / 4;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            string label = (i * 25).ToString(CultureInfo.InvariantCulture) + "%";
            g.DrawString(label, axisFont, mutedBrush, 20, y - 8);
        }

        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

        var points = new List<PointF>();
        var planned = new List<PointF>();
        for (int i = 0; i < data.Count; i++)
        {
            float x = data.Count == 1 ? plot.Left + plot.Width : plot.Left + (float)i / (data.Count - 1) * plot.Width;
            float y = plot.Bottom - (float)(data[i].Acumulado / total) * plot.Height;
            float plannedY = plot.Bottom - (float)PlannedSCurveRatio(i, data.Count) * plot.Height;
            points.Add(new PointF(x, y));
            planned.Add(new PointF(x, plannedY));
        }

        if (points.Count >= 2)
        {
            var fill = new List<PointF> { new PointF(plot.Left, plot.Bottom) };
            fill.AddRange(points);
            fill.Add(new PointF(points[^1].X, plot.Bottom));
            g.FillPolygon(fillBrush, fill.ToArray());
            g.DrawLines(plannedPen, planned.ToArray());
            g.DrawLines(linePen, points.ToArray());
        }
        else
        {
            using var b = new SolidBrush(AppTheme.Blue);
            g.FillEllipse(b, points[0].X - 4, points[0].Y - 4, 8, 8);
            if (planned.Count >= 2) g.DrawLines(plannedPen, planned.ToArray());
        }

        using var pointBrush = new SolidBrush(AppTheme.Blue);
        int step = Math.Max(1, data.Count / 8);
        for (int i = 0; i < points.Count; i++)
        {
            g.FillEllipse(pointBrush, points[i].X - 3.5f, points[i].Y - 3.5f, 7, 7);
            if (i % step == 0 || i == points.Count - 1)
            {
                string pct = (data[i].Acumulado / total).ToString("P0", CultureInfo.CurrentCulture);
                g.DrawString(pct, axisFont, textBrush, points[i].X - 12, points[i].Y - 20);
            }
        }

        int labelStep = Math.Max(1, data.Count / 5);
        for (int i = 0; i < data.Count; i += labelStep)
        {
            if (i >= points.Count) break;
            g.DrawString(ShortLabel(data[i].Label, 14), axisFont, mutedBrush, points[i].X - 18, plot.Bottom + 8);
        }
        if ((data.Count - 1) % labelStep != 0)
            g.DrawString(ShortLabel(data[^1].Label, 14), axisFont, mutedBrush, points[^1].X - 40, plot.Bottom + 8);

        using var legendReal = new Pen(AppTheme.Blue, 2.4F);
        using var legendPlan = new Pen(Color.FromArgb(145, 152, 165), 2F) { DashStyle = DashStyle.Dash };
        int ly = c.Height - 36;
        g.DrawLine(legendReal, plot.Left, ly, plot.Left + 24, ly);
        g.DrawString("Real", axisFont, textBrush, plot.Left + 30, ly - 8);
        g.DrawLine(legendPlan, plot.Left + 78, ly, plot.Left + 102, ly);
        g.DrawString("Planificada", axisFont, mutedBrush, plot.Left + 108, ly - 8);

        string info = $"Total acumulado: {FormatMoneyFromUf(total)} · Puntos: {data.Count:N0}";
        g.DrawString(info, smallFont, textBrush, plot.Left, c.Height - 20);
    }

    private decimal PlannedSCurveRatio(int index, int count)
    {
        if (count <= 1) return 1m;
        decimal t = Math.Max(0m, Math.Min(1m, (index + 1m) / count));
        // SmoothStep: curva planificada tipo S sin librerías externas.
        return t * t * (3m - 2m * t);
    }
}
