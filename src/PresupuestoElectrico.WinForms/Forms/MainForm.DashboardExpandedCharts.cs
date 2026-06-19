using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowDashboardMetricHistoryPanel(string title, IReadOnlyList<decimal> values, Color accent)
    {
        try
        {
            if (workspace == null || workspace.IsDisposed) return;
            if (dashboardExpandedChartPanel != null && !dashboardExpandedChartPanel.IsDisposed)
                dashboardExpandedChartPanel.Dispose();

            var panel = new SmoothPanel
            {
                Dock = DockStyle.Right,
                Width = Math.Min(430, Math.Max(340, workspace.ClientSize.Width / 3)),
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(AppTheme.SpaceLG),
                Margin = AppTheme.Pad(0)
            };
            panel.Paint += (_, e) =>
            {
                using var pen = new Pen(AppTheme.BorderSoft);
                e.Graphics.DrawLine(pen, 0, 0, 0, panel.Height);
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            panel.Controls.Add(root);

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Panel };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = title,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Title(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel,
                AutoEllipsis = true
            }, 0, 0);
            var close = new Label
            {
                Dock = DockStyle.Fill,
                Text = "×",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = AppTheme.Panel,
                Cursor = Cursors.Hand
            };
            close.Click += (_, _) => { panel.Dispose(); dashboardExpandedChartPanel = null; };
            header.Controls.Add(close, 1, 0);
            root.Controls.Add(header, 0, 0);

            root.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "Evolución histórica · versiones + valor actual",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel
            }, 0, 1);

            var chart = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.PanelSoft, Margin = AppTheme.Pad(0, AppTheme.SpaceMD, 0, AppTheme.SpaceMD) };
            chart.Paint += (_, e) => DrawExpandedMetricChart(e.Graphics, chart.ClientRectangle, values, accent);
            root.Controls.Add(chart, 0, 2);

            var latest = values != null && values.Count > 0 ? values[^1] : 0m;
            var previous = values != null && values.Count > 1 ? values[^2] : latest;
            var delta = latest - previous;
            root.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = $"Actual: {latest:N3}\nVariación último punto: {(delta >= 0 ? "+" : "")}{delta:N3}",
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel
            }, 0, 3);

            var note = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Tip: guarda versiones del presupuesto para alimentar esta tendencia con datos reales.",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Table(),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel,
                AutoEllipsis = true
            };
            root.Controls.Add(note, 0, 4);

            dashboardExpandedChartPanel = panel;
            workspace.Controls.Add(panel);
            panel.BringToFront();
            ApplyCurrentVisualTheme(panel);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Panel expandido de KPI", showUser: false);
        }
    }

    private void DrawExpandedMetricChart(Graphics g, Rectangle bounds, IReadOnlyList<decimal> values, Color accent)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(AppTheme.PanelSoft);
        var data = values?.Where(v => v >= 0).ToList() ?? new List<decimal>();
        if (bounds.Width < 80 || bounds.Height < 80 || data.Count < 2)
        {
            TextRenderer.DrawText(g, "Sin historial suficiente", AppTheme.Fonts.Body(FontStyle.Bold), bounds, AppTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var plot = new Rectangle(bounds.Left + 30, bounds.Top + 22, bounds.Width - 58, bounds.Height - 56);
        if (plot.Width <= 10 || plot.Height <= 10) return;

        using var gridPen = new Pen(AppTheme.BorderSoft);
        for (int i = 0; i <= 4; i++)
        {
            int y = plot.Top + (int)Math.Round(plot.Height * i / 4.0);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
        }

        decimal min = data.Min();
        decimal max = data.Max();
        if (max <= min) max = min + 1m;
        var points = new List<PointF>();
        for (int i = 0; i < data.Count; i++)
        {
            float x = plot.Left + (float)(plot.Width * i / Math.Max(1, data.Count - 1));
            float ratio = (float)((data[i] - min) / (max - min));
            float y = plot.Bottom - ratio * plot.Height;
            points.Add(new PointF(x, y));
        }

        using var areaPath = new GraphicsPath();
        areaPath.AddLines(points.ToArray());
        areaPath.AddLine(points[^1].X, plot.Bottom, points[0].X, plot.Bottom);
        areaPath.CloseFigure();
        using var fill = new LinearGradientBrush(plot, AppTheme.WithAlpha(accent, 72), AppTheme.WithAlpha(accent, 8), LinearGradientMode.Vertical);
        g.FillPath(fill, areaPath);

        using var linePen = new Pen(accent, 2.4F) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLines(linePen, points.ToArray());
        using var dotBrush = new SolidBrush(accent);
        foreach (var p in points)
            g.FillEllipse(dotBrush, p.X - 3, p.Y - 3, 6, 6);
    }
}
