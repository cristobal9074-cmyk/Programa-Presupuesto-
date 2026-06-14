using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;

namespace PresupuestoElectrico;

public partial class MainForm
{
    private void ShowAnalisisLiveCharts()
    {
        workspace.Controls.Add(BuildLiveChartsAnalyticsPage());
    }

    private Control BuildLiveChartsAnalyticsPage()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(AppTheme.Spacing.Xl),
            BackColor = AppTheme.Bg
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 98));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            Font = AppTheme.Fonts.Title(),
            ForeColor = AppTheme.TextDark,
            Text = "Dashboard visual · LiveCharts2",
            TextAlign = ContentAlignment.MiddleLeft
        };

        var kpis = BuildLiveChartsKpiStrip();
        var charts = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = AppTheme.Bg,
            Padding = new Padding(0, AppTheme.Spacing.Md, 0, 0)
        };
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 44));

        charts.Controls.Add(BuildLiveChartCard("Distribución UF por área", BuildAreaCostChart()), 0, 0);
        charts.Controls.Add(BuildLiveChartCard("Composición Material / M.O.", BuildCostCompositionChart()), 1, 0);
        charts.Controls.Add(BuildLiveChartCard("Top partidas por costo", BuildTopPartidasChart()), 0, 1);
        charts.Controls.Add(BuildLiveChartCard("Antigüedad de precios", BuildPriceAgeChart()), 1, 1);

        root.Controls.Add(title, 0, 0);
        root.Controls.Add(kpis, 0, 1);
        root.Controls.Add(charts, 0, 2);
        return root;
    }

    private Control BuildLiveChartsKpiStrip()
    {
        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = new Padding(0)
        };
        for (int i = 0; i < 4; i++) strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        decimal mat = Cubicacion.Sum(c => c.Cantidad * c.MatUf);
        decimal mo = Cubicacion.Sum(c => c.Cantidad * c.MoUf);
        decimal total = mat + mo;
        int aged = Materiales.Count(m => m.PrecioAntiguedadDias >= 90);

        strip.Controls.Add(BuildMiniKpiCard("Total estimado", $"{total:N2} UF", "Costo directo desde cubicación"), 0, 0);
        strip.Controls.Add(BuildMiniKpiCard("Materiales", $"{mat:N2} UF", $"{(total > 0 ? mat / total * 100m : 0m):N0}% del costo"), 1, 0);
        strip.Controls.Add(BuildMiniKpiCard("Mano de obra", $"{mo:N2} UF", $"{(total > 0 ? mo / total * 100m : 0m):N0}% del costo"), 2, 0);
        strip.Controls.Add(BuildMiniKpiCard("Precios por revisar", aged.ToString("N0"), "Materiales con +90 días"), 3, 0);
        return strip;
    }

    private Control BuildMiniKpiCard(string title, string value, string subtitle)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Margin = new Padding(0, 0, AppTheme.Spacing.Md, 0), Padding = AppTheme.Pad(AppTheme.SpaceMD) };
        card.Paint += (s, e) => AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, card.Width - 1, card.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        var label = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(),
            Text = $"{title}\n{value}\n{subtitle}",
            TextAlign = ContentAlignment.MiddleLeft
        };
        card.Controls.Add(label);
        return card;
    }

    private Control BuildLiveChartCard(string title, Control chart)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Margin = new Padding(0, 0, AppTheme.Spacing.Md, AppTheme.Spacing.Md), Padding = new Padding(14, 12, 14, 14) };
        card.Paint += (s, e) => AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, card.Width - 1, card.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        var label = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Text = title,
            TextAlign = ContentAlignment.MiddleLeft
        };
        chart.Dock = DockStyle.Fill;
        card.Controls.Add(chart);
        card.Controls.Add(label);
        return card;
    }

    private CartesianChart BuildAreaCostChart()
    {
        var data = Cubicacion
            .GroupBy(c => string.IsNullOrWhiteSpace(c.Area) ? "General" : c.Area.Trim())
            .Select(g => new { Area = g.Key, Total = (double)g.Sum(x => x.UfTotal) })
            .OrderByDescending(x => x.Total)
            .Take(8)
            .ToList();
        if (data.Count == 0)
            data = new() { new { Area = "General", Total = 0d } };

        return new CartesianChart
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Series = new ISeries[]
            {
                new ColumnSeries<double>
                {
                    Name = "UF",
                    Values = data.Select(x => x.Total).ToArray(),
                    Fill = ChartPaint(AppTheme.Blue),
                    Stroke = null
                }
            },
            XAxes = new[] { new Axis { Labels = data.Select(x => x.Area).ToArray(), LabelsRotation = 15, TextSize = 11 } },
            YAxes = new[] { new Axis { Labeler = value => $"{value:N0} UF", TextSize = 11 } },
            LegendPosition = LegendPosition.Bottom,
            TooltipPosition = TooltipPosition.Top
        };
    }

    private PieChart BuildCostCompositionChart()
    {
        double mat = (double)Cubicacion.Sum(c => c.Cantidad * c.MatUf);
        double mo = (double)Cubicacion.Sum(c => c.Cantidad * c.MoUf);
        if (mat <= 0 && mo <= 0) { mat = 1; mo = 1; }

        return new PieChart
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Series = new ISeries[]
            {
                new PieSeries<double> { Name = "Material", Values = new[] { mat }, Fill = ChartPaint(AppTheme.Blue) },
                new PieSeries<double> { Name = "M.O.", Values = new[] { mo }, Fill = ChartPaint(AppTheme.Green) }
            },
            LegendPosition = LegendPosition.Bottom,
            TooltipPosition = TooltipPosition.Top
        };
    }

    private CartesianChart BuildTopPartidasChart()
    {
        var data = Cubicacion
            .GroupBy(c => c.ItemId)
            .Select(g => new { ItemId = g.Key, Total = (double)g.Sum(x => x.UfTotal) })
            .OrderByDescending(x => x.Total)
            .Take(6)
            .ToList();
        if (data.Count == 0)
            data = new() { new { ItemId = "Sin datos", Total = 0d } };

        string LabelFor(string itemId)
        {
            var item = Itemizado.FirstOrDefault(i => i.Id == itemId || i.Item == itemId);
            string text = item?.Item ?? itemId;
            return string.IsNullOrWhiteSpace(text) ? "Partida" : text;
        }

        return new CartesianChart
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Series = new ISeries[]
            {
                new RowSeries<double>
                {
                    Name = "UF",
                    Values = data.Select(x => x.Total).ToArray(),
                    Fill = ChartPaint(AppTheme.Navy),
                    Stroke = null
                }
            },
            YAxes = new[] { new Axis { Labels = data.Select(x => LabelFor(x.ItemId)).ToArray(), TextSize = 11 } },
            XAxes = new[] { new Axis { Labeler = value => $"{value:N0}", TextSize = 11 } },
            LegendPosition = LegendPosition.Hidden,
            TooltipPosition = TooltipPosition.Top
        };
    }

    private CartesianChart BuildPriceAgeChart()
    {
        double ok = Materiales.Count(m => m.PrecioAntiguedadDias < 90);
        double warn = Materiales.Count(m => m.PrecioAntiguedadDias >= 90 && m.PrecioAntiguedadDias < 180);
        double old = Materiales.Count(m => m.PrecioAntiguedadDias >= 180);
        if (ok + warn + old <= 0) ok = 1;

        return new CartesianChart
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Series = new ISeries[]
            {
                new ColumnSeries<double> { Name = "OK", Values = new[] { ok }, Fill = ChartPaint(AppTheme.Green), Stroke = null },
                new ColumnSeries<double> { Name = "+90 días", Values = new[] { warn }, Fill = ChartPaint(AppTheme.Orange), Stroke = null },
                new ColumnSeries<double> { Name = "+180 días", Values = new[] { old }, Fill = ChartPaint(AppTheme.Red), Stroke = null }
            },
            XAxes = new[] { new Axis { Labels = new[] { "Catálogo" }, TextSize = 11 } },
            YAxes = new[] { new Axis { MinLimit = 0, TextSize = 11 } },
            LegendPosition = LegendPosition.Bottom,
            TooltipPosition = TooltipPosition.Top
        };
    }

    private static SolidColorPaint ChartPaint(Color color, byte alpha = 230)
        => new(new SKColor(color.R, color.G, color.B, alpha));
}
