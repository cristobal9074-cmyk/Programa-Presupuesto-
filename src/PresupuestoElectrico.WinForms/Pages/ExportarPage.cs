using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ExportarPage : IAppPageRenderer
{
    private readonly IShellHost host;
    private readonly Action<string>? onRequestExport;
    private readonly Action? onExportBc3;
    private readonly Action? onImportBc3;
    private readonly Action? onShowOfferPdfSettings;
    private readonly Action? onShowPresentationLetter;
    private readonly Action? onExportPresentationLetterDocx;
    private readonly Action? onExportCubicacionReportExcel;
    private readonly Action? onExportCubicacionReportPdf;
    private readonly Action? onShowLetterhead;
    private readonly Action? onSaveProject;
    private readonly Action? onLoadProject;
    private readonly Func<Task>? onExportToJson;

    public NavigationPage Page => NavigationPage.Exportar;

    public ExportarPage(
        IShellHost host,
        Action<string>? onRequestExport = null,
        Action? onExportBc3 = null,
        Action? onImportBc3 = null,
        Action? onShowOfferPdfSettings = null,
        Action? onShowPresentationLetter = null,
        Action? onExportPresentationLetterDocx = null,
        Action? onExportCubicacionReportExcel = null,
        Action? onExportCubicacionReportPdf = null,
        Action? onShowLetterhead = null,
        Action? onSaveProject = null,
        Action? onLoadProject = null,
        Func<Task>? onExportToJson = null)
    {
        this.host = host;
        this.onRequestExport = onRequestExport;
        this.onExportBc3 = onExportBc3;
        this.onImportBc3 = onImportBc3;
        this.onShowOfferPdfSettings = onShowOfferPdfSettings;
        this.onShowPresentationLetter = onShowPresentationLetter;
        this.onExportPresentationLetterDocx = onExportPresentationLetterDocx;
        this.onExportCubicacionReportExcel = onExportCubicacionReportExcel;
        this.onExportCubicacionReportPdf = onExportCubicacionReportPdf;
        this.onShowLetterhead = onShowLetterhead;
        this.onSaveProject = onSaveProject;
        this.onLoadProject = onLoadProject;
        this.onExportToJson = onExportToJson;
    }

    public void Render()
    {
        var cost = host.GetCostBreakdown();
        decimal markup = cost.Directo > 0m ? cost.Venta / cost.Directo : 1m;

        var card = BuildCard("EXPORTAR", "Hoja de resumen para la constructora + acciones de exportación");
        host.Workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        card.Controls.Add(root);
        root.BringToFront();

        var project = host.ProjectSession.ProjectInfo;
        var materiales = host.ProjectSession.Materiales;

        int critDays = project.PriceExpiryCriticalDays <= 0 ? 180 : project.PriceExpiryCriticalDays;
        var staleMats = materiales.Where(m => m.PrecioAntiguedadDias >= critDays).ToList();

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceMD, 0)
        };
        int bannerH = staleMats.Count > 0 ? 42 : 0;
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, bannerH));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(left, 0, 0);

        if (staleMats.Count > 0)
        {
            var banner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(10, 0, 6, 0),
                Margin = AppTheme.Pad(0, 0, 0, 4)
            };
            var bannerLbl = new Label
            {
                Dock = DockStyle.Fill,
                Text = $"\u26a0  {staleMats.Count} material{(staleMats.Count > 1 ? "es" : "")} con precio > {critDays} d\u00edas: {string.Join(", ", staleMats.Take(4).Select(m => m.Codigo))}{(staleMats.Count > 4 ? "\u2026" : "")}",
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 60, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            var btnVerDetalle = new Button
            {
                Text = "Ver detalle",
                Dock = DockStyle.Right,
                Width = 88,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(251, 191, 36),
                ForeColor = Color.FromArgb(60, 30, 0),
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 7, 4, 7)
            };
            btnVerDetalle.FlatAppearance.BorderSize = 0;
            btnVerDetalle.Click += (_, _) => host.Navigate(NavigationPage.AuditoriaPrecios);
            banner.Controls.Add(bannerLbl);
            banner.Controls.Add(btnVerDetalle);
            left.Controls.Add(banner, 0, 0);
        }

        var header = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Resumen de oferta \u00b7 {Safe(project.Nombre)} \u00b7 {Safe(project.Cliente)} \u00b7 Moneda {CurrencyLabel(project)}      Total venta: {FormatUfDisplay(cost.Venta)} UF",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        left.Controls.Add(header, 0, 1);

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.Columns.Add("Item", "\u00cdTEM");
        grid.Columns.Add("Descripcion", "DESCRIPCI\u00d3N");
        grid.Columns.Add("Unidad", "UNIDAD");
        grid.Columns.Add("Cantidad", "CANTIDAD T.");
        grid.Columns.Add("UfUnit", "UF UNIT");
        grid.Columns.Add("TotalUf", "TOTAL UF");
        grid.Columns.Add("Observaciones", "OBSERVACIONES");
        grid.Columns["Item"].Width = 74;
        grid.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns["Descripcion"].FillWeight = 100;
        grid.Columns["Descripcion"].MinimumWidth = 220;
        grid.Columns["Unidad"].Width = 96;
        grid.Columns["Cantidad"].Width = 138;
        grid.Columns["UfUnit"].Width = 106;
        grid.Columns["TotalUf"].Width = 116;
        grid.Columns["Observaciones"].Width = 184;
        grid.Columns["Unidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        foreach (var numeric in new[] { "Cantidad", "UfUnit", "TotalUf" })
            grid.Columns[numeric].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        PopulateExportResumenGrid(grid, markup);
        ProfessionalUiStyles.ApplyTableGrid(grid);
        left.Controls.Add(grid, 0, 2);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        actions.Controls.Add(new Label
        {
            Text = "Acciones de exportaci\u00f3n",
            AutoSize = true,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Margin = AppTheme.Pad(2, 2, 2, 8)
        });

        var review = ActionButton("Revisi\u00f3n final", AppTheme.Orange, Color.White, 240);
        var excel = ActionButton("Exportar Excel interno", AppTheme.Navy, Color.White, 240);
        var pdf = ActionButton("Exportar PDF oferta", AppTheme.Navy, Color.White, 240);
        var bc3 = ActionButton("Exportar BC3 (FIEBDC-3)", Color.White, AppTheme.Navy, 240);
        var importBc3 = ActionButton("Importar BC3 (FIEBDC-3)", Color.White, AppTheme.Navy, 240);
        var sensibilidad = ActionButton("An\u00e1lisis sensibilidad", Color.White, AppTheme.Navy, 240);
        var oferta = ActionButton("Editar oferta PDF", Color.White, AppTheme.Navy, 240);
        var carta = ActionButton("Carta presentaci\u00f3n", Color.White, AppTheme.Navy, 240);
        var word = ActionButton("Exportar Word carta", AppTheme.Green, Color.White, 240);
        var memExcel = ActionButton("Memoria cubicaci\u00f3n Excel", AppTheme.Blue, Color.White, 240);
        var memPdf = ActionButton("Memoria cubicaci\u00f3n PDF", AppTheme.Blue, Color.White, 240);
        var membrete = ActionButton("Membrete empresa", Color.White, AppTheme.Navy, 240);
        var save = ActionButton("Guardar proyecto", Color.White, AppTheme.Navy, 240);
        var load = ActionButton("Cargar proyecto", Color.White, AppTheme.Navy, 240);
        var exportJson = ActionButton("Exportar como .pepro (JSON)", Color.White, AppTheme.Muted, 240);

        review.Click += (_, _) => host.Navigate(NavigationPage.RevisionFinal);
        if (onRequestExport != null)
        {
            excel.Click += (_, _) => onRequestExport("Excel");
            pdf.Click += (_, _) => onRequestExport("PDF");
        }
        if (onExportBc3 != null) bc3.Click += (_, _) => onExportBc3();
        if (onImportBc3 != null) importBc3.Click += (_, _) => onImportBc3();
        sensibilidad.Click += (_, _) => host.Navigate(NavigationPage.Sensibilidad);
        if (onShowOfferPdfSettings != null) oferta.Click += (_, _) => onShowOfferPdfSettings();
        if (onShowPresentationLetter != null) carta.Click += (_, _) => onShowPresentationLetter();
        if (onExportPresentationLetterDocx != null) word.Click += (_, _) => onExportPresentationLetterDocx();
        if (onExportCubicacionReportExcel != null) memExcel.Click += (_, _) => onExportCubicacionReportExcel();
        if (onExportCubicacionReportPdf != null) memPdf.Click += (_, _) => onExportCubicacionReportPdf();
        if (onShowLetterhead != null) membrete.Click += (_, _) => onShowLetterhead();
        if (onSaveProject != null) save.Click += (_, _) => onSaveProject();
        if (onLoadProject != null) load.Click += (_, _) => onLoadProject();
        if (onExportToJson != null) exportJson.Click += async (_, _) => await onExportToJson();

        foreach (var b in new[] { review, excel, pdf, bc3, importBc3, sensibilidad, oferta, carta, word, memExcel, memPdf, membrete, save, load, exportJson })
            actions.Controls.Add(b);
        root.Controls.Add(actions, 1, 0);
    }

    private void PopulateExportResumenGrid(DataGridView grid, decimal markup)
    {
        grid.Rows.Clear();
        var itemizado = host.ProjectSession.Itemizado;
        var cubicacion = host.ProjectSession.Cubicacion;

        var costByItem = cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId ?? "", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => host.Services.BudgetCalculation.GetDirectCostTotals(g.ToList()).Total, StringComparer.OrdinalIgnoreCase);

        decimal VentaOf(string itemId) => costByItem.TryGetValue(itemId ?? "", out var c) ? c * markup : 0m;

        decimal totalVenta = 0m;
        foreach (var item in itemizado)
        {
            if (item.EsTitulo)
            {
                string prefix = (item.Item ?? "") + ".";
                decimal subtotal = itemizado
                    .Where(x => !x.EsTitulo && !string.IsNullOrEmpty(prefix) && (x.Item ?? "").StartsWith(prefix, StringComparison.Ordinal))
                    .Sum(x => VentaOf(x.Id));
                int rt = grid.Rows.Add(item.Item, item.Descripcion, "", "", "", FormatUfDisplay(subtotal), (item.Observaciones ?? "").Trim());
                var titleRow = grid.Rows[rt];
                titleRow.DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                titleRow.DefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
                titleRow.DefaultCellStyle.ForeColor = AppTheme.Navy;
            }
            else
            {
                decimal venta = VentaOf(item.Id);
                decimal unit = item.Cantidad != 0m ? venta / item.Cantidad : venta;
                totalVenta += venta;
                string manualObs = (item.Observaciones ?? "").Trim();
                bool autoFlag = manualObs.Length == 0 && venta == 0m;
                string obs = manualObs.Length > 0 ? manualObs : (autoFlag ? "Sin valorizar" : "");
                int r = grid.Rows.Add(item.Item, item.Descripcion, item.Unidad, FormatQty(item.Cantidad), FormatUfDisplay(unit), FormatUfDisplay(venta), obs);
                if (autoFlag)
                    grid.Rows[r].Cells["Observaciones"].Style.ForeColor = AppTheme.Orange;
            }
        }

        int tr = grid.Rows.Add("", "TOTAL VENTA", "", "", "", FormatUfDisplay(totalVenta), "");
        var totalRow = grid.Rows[tr];
        totalRow.DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        totalRow.DefaultCellStyle.BackColor = AppTheme.InfoSoft;
        totalRow.DefaultCellStyle.ForeColor = AppTheme.Navy;
    }

    private static string FormatUfDisplay(decimal value) => value.ToString("0.###", CultureInfo.CurrentCulture);

    private static string FormatQty(decimal v) => v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");

    private static Panel BuildCard(string title, string subtitle = "")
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
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, p.Width - 1, p.Height - 1), AppTheme.Radius.Lg);
            using var bg = new SolidBrush(AppTheme.Panel);
            using var border = new Pen(AppTheme.Border);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(bg, path);
            e.Graphics.DrawPath(border, path);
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
            BackColor = AppTheme.Panel,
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
                BackColor = AppTheme.Panel,
                AutoEllipsis = true
            };
            p.Controls.Add(sub);
            p.Resize += (_, _) => { lbl.Width = Math.Max(80, p.ClientSize.Width - 36); sub.Width = lbl.Width; };
        }
        else p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        return p;
    }

    private static DataGridView MakeGrid()
    {
        var grid = new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.BorderSoft,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowTemplate = { Height = 26 },
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32
        };
        AppTheme.ApplyProfessionalGridTheme(grid);
        return grid;
    }

    private static Button ActionButton(string text, Color bg, Color fg, int width) =>
        new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };

    private static string Safe(string? text) => string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();

    private static string CurrencyLabel(ProjectInfoRow project)
    {
        string label = (project.MonedaPresupuesto ?? "").Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(label) ? "UF" : label;
    }
}
