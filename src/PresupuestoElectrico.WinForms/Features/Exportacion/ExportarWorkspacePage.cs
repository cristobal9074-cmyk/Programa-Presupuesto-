using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ExportarWorkspacePage : WorkspacePageBase
{
    private readonly ExportarPageDeps _deps;
    private readonly TableLayoutPanel _left;
    private readonly Panel _banner;
    private readonly Label _bannerLbl;
    private readonly Label _header;
    private readonly DataGridView _grid;

    public override NavigationPage Page => NavigationPage.Exportar;

    public ExportarWorkspacePage(ExportarPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;

        var card = BuildCard("EXPORTAR", "Hoja de resumen para la constructora + acciones de exportación");
        Controls.Add(card);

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

        _left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceMD, 0)
        };
        _left.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        _left.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        _left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(_left, 0, 0);

        _banner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.State.Warning.Background,
            Padding = new Padding(10, 0, 6, 0),
            Margin = AppTheme.Pad(0, 0, 0, 4),
            Visible = false
        };
        _bannerLbl = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.State.Warning.Foreground,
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
            BackColor = AppTheme.State.Warning.Border,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 7, 4, 7)
        };
        btnVerDetalle.FlatAppearance.BorderSize = 0;
        btnVerDetalle.Click += (_, _) => _deps.Navigate(NavigationPage.AuditoriaPrecios);
        _banner.Controls.Add(_bannerLbl);
        _banner.Controls.Add(btnVerDetalle);
        _left.Controls.Add(_banner, 0, 0);

        _header = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        _left.Controls.Add(_header, 0, 1);

        _grid = MakeGrid();
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.Columns.Add("Item", "ÍTEM");
        _grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        _grid.Columns.Add("Unidad", "UNIDAD");
        _grid.Columns.Add("Cantidad", "CANTIDAD T.");
        _grid.Columns.Add("UfUnit", "UF UNIT");
        _grid.Columns.Add("TotalUf", "TOTAL UF");
        _grid.Columns.Add("Observaciones", "OBSERVACIONES");
        _grid.Columns["Item"].Width = 74;
        _grid.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.Columns["Descripcion"].FillWeight = 100;
        _grid.Columns["Descripcion"].MinimumWidth = 220;
        _grid.Columns["Unidad"].Width = 96;
        _grid.Columns["Cantidad"].Width = 138;
        _grid.Columns["UfUnit"].Width = 106;
        _grid.Columns["TotalUf"].Width = 116;
        _grid.Columns["Observaciones"].Width = 184;
        _grid.Columns["Unidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        foreach (var numeric in new[] { "Cantidad", "UfUnit", "TotalUf" })
            _grid.Columns[numeric].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        ProfessionalUiStyles.ApplyTableGrid(_grid);
        _left.Controls.Add(_grid, 0, 2);

        var actions = BuildActionsPanel();
        root.Controls.Add(actions, 1, 0);

        AppTheme.ApplyDesignSystem(card);
        RefreshContent();
    }

    public override void OnNavigatedTo() => RefreshContent();

    private void RefreshContent()
    {
        var project = _deps.Session.ProjectInfo;
        var materiales = _deps.Session.Materiales;
        int critDays = project.PriceExpiryCriticalDays <= 0 ? 180 : project.PriceExpiryCriticalDays;
        var staleMats = materiales.Where(m => m.PrecioAntiguedadDias >= critDays).ToList();

        bool showBanner = staleMats.Count > 0;
        _left.RowStyles[0].Height = showBanner ? 42 : 0;
        _banner.Visible = showBanner;
        if (showBanner)
        {
            _bannerLbl.Text = $"\u26a0  {staleMats.Count} material{(staleMats.Count > 1 ? "es" : "")} con precio > {critDays} días: {string.Join(", ", staleMats.Take(4).Select(m => m.Codigo))}{(staleMats.Count > 4 ? "\u2026" : "")}";
        }

        var cost = _deps.GetCostBreakdown();
        _header.Text = $"Resumen de oferta · {Safe(project.Nombre)} · {Safe(project.Cliente)} · Moneda {CurrencyLabel(project)}      Total venta: {FormatUfDisplay(cost.Venta)} UF";

        decimal markup = cost.Directo > 0m ? cost.Venta / cost.Directo : 1m;
        PopulateExportResumenGrid(_grid, markup);
    }

    private FlowLayoutPanel BuildActionsPanel()
    {
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };

        // ── Oferta para cliente ────────────────────────────────────────────
        actions.Controls.Add(SectionHeader("Oferta para cliente"));

        var pdf = ActionButton("Generar PDF", AppTheme.Navy, AppTheme.OnPrimary, 240);
        var oferta = ActionButton("Editar oferta PDF", AppTheme.Panel, AppTheme.Navy, 240);
        var carta = ActionButton("Carta de presentación", AppTheme.Panel, AppTheme.Navy, 240);
        var word = ActionButton("Exportar carta (Word)", AppTheme.Panel, AppTheme.Navy, 240);
        var review = ActionButton("Emitir versión", AppTheme.Orange, AppTheme.OnPrimary, 240);

        if (_deps.RequestExport != null)
            pdf.Click += (_, _) => _deps.RequestExport("PDF");
        if (_deps.ShowOfferPdfSettings != null)
            oferta.Click += (_, _) => _deps.ShowOfferPdfSettings();
        if (_deps.ShowPresentationLetter != null)
            carta.Click += (_, _) => _deps.ShowPresentationLetter();
        if (_deps.ExportPresentationLetterDocx != null)
            word.Click += (_, _) => _deps.ExportPresentationLetterDocx();
        review.Click += (_, _) => _deps.Navigate(NavigationPage.RevisionFinal);

        foreach (var b in new Control[] { pdf, oferta, carta, word, review })
            actions.Controls.Add(b);

        // ── Control interno ────────────────────────────────────────────────
        actions.Controls.Add(SectionSeparator());
        actions.Controls.Add(SectionHeader("Control interno"));

        var excel = ActionButton("Excel de presupuesto", AppTheme.Navy, AppTheme.OnPrimary, 240);
        var memExcel = ActionButton("Informe cubicación (Excel)", AppTheme.Blue, AppTheme.OnPrimary, 240);
        var memPdf = ActionButton("Informe cubicación (PDF)", AppTheme.Blue, AppTheme.OnPrimary, 240);

        if (_deps.RequestExport != null)
            excel.Click += (_, _) => _deps.RequestExport("Excel");
        if (_deps.ExportCubicacionReportExcel != null)
            memExcel.Click += (_, _) => _deps.ExportCubicacionReportExcel();
        if (_deps.ExportCubicacionReportPdf != null)
            memPdf.Click += (_, _) => _deps.ExportCubicacionReportPdf();

        foreach (var b in new Control[] { excel, memExcel, memPdf })
            actions.Controls.Add(b);

        // ── Opciones avanzadas (colapsable) ───────────────────────────────
        actions.Controls.Add(SectionSeparator());

        var toggleAdv = new Button
        {
            Text = "▶  Opciones avanzadas",
            Width = 240,
            Height = 28,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = AppTheme.Pad(0, 2, 0, 2)
        };
        actions.Controls.Add(toggleAdv);

        var bc3 = ActionButton("Exportar BC3 (FIEBDC-3)", AppTheme.Panel, AppTheme.Navy, 240);
        var exportJson = ActionButton("Exportación avanzada (.pepro)", AppTheme.Panel, AppTheme.Muted, 240);

        if (_deps.ExportBc3 != null)
            bc3.Click += (_, _) => _deps.ExportBc3();
        if (_deps.ExportToJson != null)
            exportJson.Click += async (_, _) => await _deps.ExportToJson();

        foreach (var b in new Control[] { bc3, exportJson })
        {
            b.Visible = false;
            actions.Controls.Add(b);
        }

        bool advExpanded = false;
        toggleAdv.Click += (_, _) =>
        {
            advExpanded = !advExpanded;
            toggleAdv.Text = (advExpanded ? "▼" : "▶") + "  Opciones avanzadas";
            bc3.Visible = advExpanded;
            exportJson.Visible = advExpanded;
        };

        return actions;
    }

    private static Label SectionHeader(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        AutoSize = true,
        ForeColor = AppTheme.Muted,
        Font = AppTheme.Fonts.Caption(FontStyle.Bold),
        Margin = AppTheme.Pad(2, 10, 2, 4)
    };

    private static Panel SectionSeparator() => new()
    {
        Width = 240,
        Height = 1,
        BackColor = AppTheme.BorderSoft,
        Margin = AppTheme.Pad(0, 6, 0, 2)
    };

    private void PopulateExportResumenGrid(DataGridView grid, decimal markup)
    {
        grid.Rows.Clear();
        var itemizado = _deps.Session.Itemizado;
        var cubicacion = _deps.Session.Cubicacion;

        var costByItem = cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId ?? "", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => _deps.BudgetCalculation.GetDirectCostTotals(g.ToList()).Total, StringComparer.OrdinalIgnoreCase);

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
