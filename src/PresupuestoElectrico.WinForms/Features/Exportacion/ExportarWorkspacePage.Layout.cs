using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ExportarWorkspacePage
{
    private Panel BuildExportOverviewPanel()
    {
        var project = _deps.Session.ProjectInfo;
        var cost = _deps.GetCostBreakdown();

        var card = new SmoothPanel
        {
            Width = 300,
            Height = 112,
            Margin = AppTheme.Pad(0, 0, 0, 6),
            BackColor = AppTheme.Panel
        };
        card.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), AppTheme.Radius.Lg);
            using var bg = new SolidBrush(AppTheme.Navy);
            using var border = new Pen(AppTheme.Navy);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
            using var accent = new SolidBrush(AppTheme.Blue);
            g.FillRectangle(accent, 0, 0, 5, card.Height);
        };

        var title = new Label
        {
            Text = "Entrega final",
            Location = new Point(16, 12),
            Size = new Size(180, 20),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.OnPrimary,
            BackColor = Color.Transparent
        };
        var subtitle = new Label
        {
            Text = $"{Safe(project.Nombre)}  ·  {Safe(project.Cliente)}",
            Location = new Point(16, 34),
            Size = new Size(260, 32),
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.OnPrimary,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        var footer = new Label
        {
            Text = $"Total venta {FormatUfDisplay(cost.Venta)} UF  ·  {CurrencyLabel(project)}",
            Location = new Point(16, 74),
            Size = new Size(250, 18),
            Font = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.State.Info.Foreground,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        card.Controls.Add(title);
        card.Controls.Add(subtitle);
        card.Controls.Add(footer);
        return card;
    }

    private Panel BuildDeliveryPackagePanel()
    {
        var panel = new SmoothPanel
        {
            Width = 300,
            Height = 198,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), AppTheme.Radius.Lg);
            using var bg = new SolidBrush(AppTheme.Bg);
            using var border = new Pen(AppTheme.Border);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        };

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(12, 10, 12, 10),
            BackColor = Color.Transparent
        };
        for (int i = 0; i < 4; i++)
            inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        inner.Controls.Add(BuildPackageRow("PDF oferta", "Portada, totales, condiciones", "Cliente", AppTheme.Red), 0, 0);
        inner.Controls.Add(BuildPackageRow("Excel interno", "Libro de control y trazabilidad", "Interno", AppTheme.Green), 0, 1);
        inner.Controls.Add(BuildPackageRow("Carta DOCX", "Carta editable para envio", "Word", AppTheme.Blue), 0, 2);
        inner.Controls.Add(BuildPackageRow("Respaldo JSON", "Snapshot del proyecto para reabrir", ".pepro", AppTheme.Amber), 0, 3);
        panel.Controls.Add(inner);
        return panel;
    }

    private static Panel BuildPackageRow(string title, string description, string badge, Color accent)
    {
        var row = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };

        var titleLbl = new Label
        {
            Text = title,
            Location = new Point(0, 0),
            Size = new Size(170, 18),
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        var descLbl = new Label
        {
            Text = description,
            Location = new Point(0, 18),
            Size = new Size(195, 16),
            Font = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.Muted,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        var badgeLbl = new Label
        {
            Text = badge,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(220, 6),
            Size = new Size(52, 22),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = accent,
            BackColor = AppTheme.State.Info.Background
        };

        row.Controls.Add(titleLbl);
        row.Controls.Add(descLbl);
        row.Controls.Add(badgeLbl);
        return row;
    }

    private Panel BuildExportCardsPanel()
    {
        var flow = new FlowLayoutPanel
        {
            Width = 300,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };

        flow.Controls.Add(ExportCard(
            "Oferta PDF",
            "Documento principal para cliente",
            AppTheme.Red,
            "Generar PDF",
            AppTheme.Navy,
            AppTheme.OnPrimary,
            btn => { if (_deps.RequestExport != null) btn.Click += (_, _) => _deps.RequestExport("PDF"); }
        ));
        flow.Controls.Add(ExportCard(
            "Excel interno",
            "Libro de control y trazabilidad",
            AppTheme.Green,
            "Exportar Excel",
            AppTheme.Navy,
            AppTheme.OnPrimary,
            btn => { if (_deps.RequestExport != null) btn.Click += (_, _) => _deps.RequestExport("Excel"); }
        ));
        flow.Controls.Add(ExportCard(
            "Carta DOCX",
            "Carta de presentacion editable",
            AppTheme.Blue,
            "Exportar Word",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ExportPresentationLetterDocx != null) btn.Click += (_, _) => _deps.ExportPresentationLetterDocx(); }
        ));
        flow.Controls.Add(ExportCard(
            "Respaldo JSON",
            "Snapshot del proyecto para reabrir",
            AppTheme.Amber,
            "Exportar JSON",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ExportToJson != null) btn.Click += async (_, _) => await _deps.ExportToJson(); }
        ));

        return flow;
    }

    private Panel BuildInternalToolsPanel()
    {
        var panel = new SmoothPanel
        {
            Width = 300,
            Height = 154,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 6)
        };
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), AppTheme.Radius.Lg);
            using var bg = new SolidBrush(AppTheme.Panel);
            using var border = new Pen(AppTheme.BorderSoft);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = AppTheme.Pad(12, 12, 12, 10),
            BackColor = Color.Transparent
        };

        var memoriaExcel = ActionButton("Memoria Excel", AppTheme.Panel, AppTheme.Navy, 126);
        if (_deps.ExportCubicacionReportExcel != null)
            memoriaExcel.Click += (_, _) => _deps.ExportCubicacionReportExcel();
        flow.Controls.Add(memoriaExcel);

        var memoriaPdf = ActionButton("Memoria PDF", AppTheme.Panel, AppTheme.Navy, 126);
        if (_deps.ExportCubicacionReportPdf != null)
            memoriaPdf.Click += (_, _) => _deps.ExportCubicacionReportPdf();
        flow.Controls.Add(memoriaPdf);

        var editarOferta = ActionButton("Editar oferta", AppTheme.Amber, AppTheme.Navy, 126);
        if (_deps.ShowOfferPdfSettings != null)
            editarOferta.Click += (_, _) => _deps.ShowOfferPdfSettings();
        flow.Controls.Add(editarOferta);

        var revisar = ActionButton("Ir a revision", AppTheme.Orange, AppTheme.OnPrimary, 126);
        revisar.Click += (_, _) => _deps.Navigate(NavigationPage.RevisionFinal);
        flow.Controls.Add(revisar);

        panel.Controls.Add(flow);
        return panel;
    }
}
