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

    private Panel BuildActionsPanel()
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0)
        };

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Top,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        scroll.Controls.Add(flow);

        flow.Controls.Add(SectionHeader("Oferta para cliente"));

        flow.Controls.Add(ExportCard(
            "Oferta PDF",
            "Resumen de partidas para el cliente",
            AppTheme.Red,
            "Generar PDF",
            AppTheme.Navy,
            AppTheme.OnPrimary,
            btn => { if (_deps.RequestExport != null) btn.Click += (_, _) => _deps.RequestExport("PDF"); }
        ));
        flow.Controls.Add(ExportCard(
            "Editar oferta",
            "Ajusta portada, notas y márgenes del PDF",
            AppTheme.Amber,
            "Editar",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ShowOfferPdfSettings != null) btn.Click += (_, _) => _deps.ShowOfferPdfSettings(); }
        ));
        flow.Controls.Add(ExportCard(
            "Carta (Word)",
            "Carta de presentación editable",
            AppTheme.Blue,
            "Exportar Word",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ExportPresentationLetterDocx != null) btn.Click += (_, _) => _deps.ExportPresentationLetterDocx(); }
        ));
        flow.Controls.Add(ExportCard(
            "Emitir versión",
            "Congela el presupuesto en revisión final",
            AppTheme.Orange,
            "Ir a revisión",
            AppTheme.Orange,
            AppTheme.OnPrimary,
            btn => btn.Click += (_, _) => _deps.Navigate(NavigationPage.RevisionFinal)
        ));

        flow.Controls.Add(SectionSeparator());
        flow.Controls.Add(SectionHeader("Control interno"));

        flow.Controls.Add(ExportCard(
            "Excel de presupuesto",
            "Hoja completa de cubicación y costos",
            AppTheme.Green,
            "Exportar Excel",
            AppTheme.Navy,
            AppTheme.OnPrimary,
            btn => { if (_deps.RequestExport != null) btn.Click += (_, _) => _deps.RequestExport("Excel"); }
        ));
        flow.Controls.Add(ExportCard(
            "Memoria cubicación (Excel)",
            "Detalle de cantidades por área",
            Color.FromArgb(0x00, 0x82, 0x99),
            "Exportar",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ExportCubicacionReportExcel != null) btn.Click += (_, _) => _deps.ExportCubicacionReportExcel(); }
        ));
        flow.Controls.Add(ExportCard(
            "Memoria cubicación (PDF)",
            "Versión imprimible de la memoria",
            Color.FromArgb(0x00, 0x82, 0x99),
            "Exportar PDF",
            AppTheme.Panel,
            AppTheme.Navy,
            btn => { if (_deps.ExportCubicacionReportPdf != null) btn.Click += (_, _) => _deps.ExportCubicacionReportPdf(); }
        ));

        flow.Controls.Add(SectionSeparator());

        var toggleAdv = new Button
        {
            Text = "▶  Opciones avanzadas",
            Width = 248,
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
        flow.Controls.Add(toggleAdv);

        var exportJson = ActionButton("Exportación avanzada (.pepro)", AppTheme.Panel, AppTheme.Muted, 248);
        if (_deps.ExportToJson != null)
            exportJson.Click += async (_, _) => await _deps.ExportToJson();
        exportJson.Visible = false;
        flow.Controls.Add(exportJson);

        bool advExpanded = false;
        toggleAdv.Click += (_, _) =>
        {
            advExpanded = !advExpanded;
            toggleAdv.Text = (advExpanded ? "▼" : "▶") + "  Opciones avanzadas";
            exportJson.Visible = advExpanded;
        };

        return scroll;
    }

    private static Panel ExportCard(string title, string sub, Color accent, string btnText, Color btnBg, Color btnFg, Action<Button> wireBtn)
    {
        var card = new SmoothPanel
        {
            Width = 248,
            Height = 76,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0, 0, 0, 6)
        };
        card.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), AppTheme.Radius.Md);
            using var bg = new SolidBrush(AppTheme.Panel);
            using var border = new Pen(AppTheme.Border);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
            using var accentBrush = new SolidBrush(accent);
            g.FillRectangle(accentBrush, 0, 0, 4, card.Height);
        };

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = AppTheme.Pad(12, 8, 8, 8),
            BackColor = Color.Transparent
        };
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        inner.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 0);

        inner.Controls.Add(new Label
        {
            Text = sub,
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.Muted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        }, 0, 1);

        var btn = new Button
        {
            Text = btnText,
            Dock = DockStyle.Fill,
            BackColor = btnBg,
            ForeColor = btnFg,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(4, 4, 0, 4)
        };
        wireBtn(btn);
        inner.SetRowSpan(btn, 2);
        inner.Controls.Add(btn, 1, 0);

        card.Controls.Add(inner);
        return card;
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
