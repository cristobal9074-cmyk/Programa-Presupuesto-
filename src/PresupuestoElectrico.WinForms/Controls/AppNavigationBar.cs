using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppNavigationBar : UserControl
{
    public const int CommandBarHeight = 50;
    public const int TotalHeight = CommandBarHeight + AppTheme.Metrics.NavigationBarHeight;

    // Qubi header palette — delegado a AppTheme.Qubi
    private static Color HeaderTop    => AppTheme.Qubi.HeaderTop;
    private static Color HeaderBot    => AppTheme.Qubi.HeaderBot;
    private static Color NavBg        => AppTheme.Qubi.NavBg;
    private static Color QubiBlue     => AppTheme.Qubi.Blue;
    private static Color QubiBlueHov  => AppTheme.Qubi.BlueHover;
    private static Color NavText      => AppTheme.Qubi.NavText;
    private static Color SaveGreen    => AppTheme.Qubi.SaveGreen;

    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? NewProjectRequested;
    public event EventHandler? OpenProjectRequested;
    public event EventHandler? RecentProjectsRequested;
    public event EventHandler? ExportRequested;
    public event EventHandler? RecalculateRequested;
    public event EventHandler? SearchRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? AutoSaveToggleRequested;
    public event EventHandler? UndoRequested;
    public event EventHandler? RedoRequested;

    private string _activeGroup = "";
    private readonly Dictionary<string, Panel> _navBtns = new(StringComparer.OrdinalIgnoreCase);
    private Label? _projectSwitcherLabel;
    private Label? _saveStateDot;
    private Label? _saveStateText;
    private Label? _totalLabel;
    private readonly ToolTip _tip = new();

    public AppNavigationBar()
    {
        Dock = DockStyle.Fill;
        BackColor = HeaderTop;
        Height = TotalHeight;
        MinimumSize = new Size(0, TotalHeight);
        BuildBar();
    }

    public void SetActivePage(string page)
    {
        _activeGroup = PageToGroup(page ?? "");
        foreach (var kv in _navBtns)
            kv.Value.Invalidate();
    }

    private static string PageToGroup(string page) => page.ToLowerInvariant() switch
    {
        "inicio" or "dashboard" => "Resumen",
        "proyecto" => "Proyecto",
        "itemizado" or "cubicacion" or "cubicacionsc" or "hojacosto" or "plantillas" or "conjuntoselectricos" => "Presupuesto",
        "buscador" or "listacompra" or "auditoriaprecios" or "monedas" or "cotizaciones" => "Precios",
        "revisionfinal" or "versiones" or "ordenescambio" => "Cierre",
        "exportar" or "ofertacomercial" or "paqueteFinal" => "Entrega",
        _ => page
    };

    public void UpdateTotal(decimal ventaUf)
    {
        if (_totalLabel == null || _totalLabel.IsDisposed) return;
        _totalLabel.Text = ventaUf == 0 ? "—" : ventaUf.ToString("#,0.##", CultureInfo.CurrentCulture) + " UF";
    }

    public void UpdateKpis(decimal venta, decimal costo, decimal margen) => UpdateTotal(venta);

    public void UpdateSaveState(bool unsaved, string? detail = null)
    {
        if (_saveStateDot == null || _saveStateText == null) return;
        if (unsaved)
        {
            _saveStateDot.BackColor = AppTheme.Amber;
            _saveStateText.Text = "Sin guardar";
        }
        else
        {
            _saveStateDot.BackColor = SaveGreen;
            _saveStateText.Text = string.IsNullOrWhiteSpace(detail) ? "Guardado" : detail;
        }
    }

    public void UpdateAutoSaveState(bool enabled, string? detail = null) { }

    public void SetTabBadge(string pageKey, bool visible, Color color) { }

    public void SetProjectTitle(string title)
    {
        if (_projectSwitcherLabel != null && !_projectSwitcherLabel.IsDisposed)
            _projectSwitcherLabel.Text = string.IsNullOrWhiteSpace(title) ? "Sin proyecto" : title;
    }

    private void BuildBar()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, CommandBarHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppTheme.Metrics.NavigationBarHeight));
        root.Controls.Add(BuildTopBar(), 0, 0);
        root.Controls.Add(BuildNavBar(), 0, 1);
        Controls.Add(root);
    }

    // ── TOP BAR (50px) ────────────────────────────────────────────────────────

    private Control BuildTopBar()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        panel.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, panel.Width, panel.Height);
            using var brush = new LinearGradientBrush(rect, HeaderTop, HeaderBot, 175F);
            e.Graphics.FillRectangle(brush, rect);
        };

        // LEFT: logo + brand + project switcher
        var left = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Left,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        left.Controls.Add(BuildLogoMark());
        left.Controls.Add(BuildBrandText());
        left.Controls.Add(BuildProjectSwitcher());

        // RIGHT: save + icons + CTA + avatar
        var right = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Right,
            Padding = new Padding(0, 0, 10, 0),
            Margin = Padding.Empty
        };
        right.Controls.Add(BuildAvatar());
        right.Controls.Add(BuildCtaButton());
        right.Controls.Add(BuildTopIconBtn("", "Ayuda", () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        right.Controls.Add(BuildTopIconBtn("", "Notificaciones", () => RecentProjectsRequested?.Invoke(this, EventArgs.Empty)));
        right.Controls.Add(BuildSaveStateControl());

        // CENTER: search
        var center = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 0, 12, 0)
        };
        var search = new SearchBox
        {
            ChromeStyle = true,
            CommandPaletteMode = true,
            PlaceholderText = "Buscar partida, material, documento…",
            Width = 340,
            Height = 34,
            MinimumSize = new Size(200, 34),
            MaximumSize = new Size(500, 34)
        };
        search.SearchRequested += (_, _) => SearchRequested?.Invoke(search, EventArgs.Empty);
        center.Controls.Add(search);
        void RelayoutSearch()
        {
            if (center.ClientSize.Width <= 0) return;
            int w = Math.Min(search.MaximumSize.Width, Math.Max(search.MinimumSize.Width, center.ClientSize.Width - 24));
            search.Width = w;
            search.Left = Math.Max(0, (center.ClientSize.Width - w) / 2);
            search.Top = Math.Max(0, (center.ClientSize.Height - search.Height) / 2);
        }
        center.Layout  += (_, _) => RelayoutSearch();
        center.Resize  += (_, _) => RelayoutSearch();
        center.HandleCreated += (_, _) => RelayoutSearch();

        panel.Controls.Add(center);
        panel.Controls.Add(right);
        panel.Controls.Add(left);
        return panel;
    }

    private Control BuildLogoMark()
    {
        var box = new Panel
        {
            Width = 52,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Cursor = Cursors.Hand
        };
        box.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(10, 7, 32, 32);
            using var path = AppTheme.RoundedRect(rect, 9);
            using var brush = new LinearGradientBrush(rect, QubiBlue, QubiBlueHov, 135F);
            e.Graphics.FillPath(brush, path);
            using var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0));
            e.Graphics.FillPath(shadow, path);
            using var grad2 = new LinearGradientBrush(rect, QubiBlue, QubiBlueHov, 135F);
            e.Graphics.FillPath(grad2, path);
            TextRenderer.DrawText(e.Graphics, "Q",
                AppTheme.Fonts.Body(FontStyle.Bold),
                rect, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        box.Click += (_, _) => NavigationRequested?.Invoke(this, "Dashboard");
        _tip.SetToolTip(box, "Qubi Cost Electrical");
        return box;
    }

    private Control BuildBrandText()
    {
        var brand = new Panel
        {
            Width = 145,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 8, 0),
            Padding = Padding.Empty
        };
        brand.Paint += (_, e) =>
        {
            int cy = brand.Height / 2;
            TextRenderer.DrawText(e.Graphics, "QUBI COST",
                AppTheme.Fonts.Table(FontStyle.Bold),
                new Rectangle(0, cy - 16, brand.Width, 15),
                AppTheme.OnPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, "ELECTRICAL ESTIMATING",
                AppTheme.Fonts.Micro(FontStyle.Regular),
                new Rectangle(0, cy, brand.Width, 13),
                NavText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        brand.Click += (_, _) => NavigationRequested?.Invoke(this, "Dashboard");
        return brand;
    }

    private Control BuildProjectSwitcher()
    {
        var btn = new Panel
        {
            Width = 240,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 0),
            Padding = Padding.Empty,
            Cursor = Cursors.Hand
        };
        bool hov = false;

        _projectSwitcherLabel = new Label
        {
            Left = 10,
            Width = 200,
            Height = CommandBarHeight,
            Text = "Sin proyecto",
            ForeColor = Color.FromArgb(200, 220, 230),
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = 9;
            var rect = new Rectangle(0, pad, btn.Width - 4, btn.Height - pad * 2);
            using var path = AppTheme.RoundedRect(rect, 6);
            int alpha = hov ? 20 : 13;
            using var fill   = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
            using var border = new Pen(Color.FromArgb(hov ? 40 : 26, 255, 255, 255));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            // chevron ▾
            TextRenderer.DrawText(e.Graphics, "",
                AppTheme.Fonts.Icon(9F, FontStyle.Regular),
                new Rectangle(btn.Width - 22, pad, 16, btn.Height - pad * 2),
                NavText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };

        btn.MouseEnter += (_, _) => { hov = true;  btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };

        void ShowMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Nuevo proyecto",       null, (_, _) => NewProjectRequested?.Invoke(this, EventArgs.Empty));
            menu.Items.Add("Abrir proyecto",        null, (_, _) => OpenProjectRequested?.Invoke(this, EventArgs.Empty));
            menu.Items.Add("Proyectos recientes",   null, (_, _) => RecentProjectsRequested?.Invoke(this, EventArgs.Empty));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Guardar",               null, (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty));
            menu.Items.Add("Deshacer",              null, (_, _) => UndoRequested?.Invoke(this, EventArgs.Empty));
            menu.Items.Add("Rehacer",               null, (_, _) => RedoRequested?.Invoke(this, EventArgs.Empty));
            menu.Show(btn, new Point(0, CommandBarHeight - 8));
        }
        btn.Click += (_, _) => ShowMenu();
        _projectSwitcherLabel.Click += (_, _) => ShowMenu();

        btn.Controls.Add(_projectSwitcherLabel);
        return btn;
    }

    private Control BuildSaveStateControl()
    {
        var panel = new Panel
        {
            Width = 130,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 8, 0)
        };

        _saveStateDot = new Label
        {
            Width = 8, Height = 8,
            BackColor = SaveGreen,
            Text = "",
            Visible = true
        };
        _saveStateText = new Label
        {
            Text = "Guardado",
            ForeColor = NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            BackColor = Color.Transparent,
            AutoSize = true
        };

        void Relayout()
        {
            if (panel.ClientSize.Height <= 0) return;
            int cy = panel.ClientSize.Height / 2;
            _saveStateDot.Location = new Point(6, cy - 4);
            _saveStateText.Location = new Point(18, cy - (_saveStateText.Height > 0 ? _saveStateText.Height / 2 : 7));
        }

        panel.Controls.Add(_saveStateDot);
        panel.Controls.Add(_saveStateText);
        panel.Layout += (_, _) => Relayout();
        panel.Resize += (_, _) => Relayout();
        panel.HandleCreated += (_, _) => Relayout();
        return panel;
    }

    private Control BuildTopIconBtn(string glyph, string tooltip, Action onClick)
    {
        var btn = new Panel
        {
            Width = 34,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        bool hov = false;
        btn.Paint += (_, e) =>
        {
            if (hov)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(3, 9, 28, 32);
                using var path = AppTheme.RoundedRect(r, 6);
                using var fill = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                e.Graphics.FillPath(fill, path);
            }
            TextRenderer.DrawText(e.Graphics, glyph,
                AppTheme.Fonts.Icon(15F, FontStyle.Regular),
                btn.ClientRectangle,
                hov ? AppTheme.OnPrimary : NavText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.MouseEnter += (_, _) => { hov = true;  btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => onClick();
        _tip.SetToolTip(btn, tooltip);
        return btn;
    }

    private Control BuildCtaButton()
    {
        var btn = new Panel
        {
            Width = 160,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0)
        };
        bool hov = false;
        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 9, btn.Width, btn.Height - 18);
            using var path = AppTheme.RoundedRect(r, 6);
            using var fill = new SolidBrush(hov ? QubiBlueHov : QubiBlue);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "Revisar presupuesto",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                r, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.MouseEnter += (_, _) => { hov = true;  btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => NavigationRequested?.Invoke(this, "RevisionFinal");
        _tip.SetToolTip(btn, "Ir a Revisión Final del presupuesto");
        return btn;
    }

    private Control BuildAvatar()
    {
        var btn = new Panel
        {
            Width = 42,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 4, 0)
        };
        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(6, 10, 30, 30);
            using var path = AppTheme.RoundedRect(r, 15);
            using var fill = new LinearGradientBrush(r, QubiBlue, QubiBlueHov, 135F);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "QC",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                r, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.Click += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(btn, "Qubi Cost Electrical");
        return btn;
    }

    // ── NAV BAR (30px) ────────────────────────────────────────────────────────

    private Control BuildNavBar()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = NavBg,
            Margin = Padding.Empty,
            Padding = new Padding(8, 0, 8, 0)
        };

        var sep = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Color.FromArgb(30, 255, 255, 255)
        };

        // Main nav groups (left)
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };

        AddNavGroup(flow, "Resumen",           null,     "Resumen",   new (string, string)[] { ("Resumen del presupuesto", "Dashboard") });
        AddNavGroup(flow, "Proyecto",          "", "Proyecto",  new (string, string)[] {
            ("Datos del proyecto",        "Proyecto"),
            ("Antecedentes",              "Proyecto"),
            ("Alcances",                  "Proyecto"),
            ("Exclusiones",               "Proyecto"),
            ("Condiciones comerciales",   "Proyecto")
        });
        AddNavGroup(flow, "Presupuesto",       "", "Presupuesto", new (string, string)[] {
            ("Itemizado",               "Itemizado"),
            ("Cubicación",             "Cubicacion"),
            ("APU",                     "HojaCosto"),
            ("Plantillas",              "Plantillas"),
            ("Conjuntos eléctricos",   "ConjuntosElectricos"),
            ("Servicios comunes",       "CubicacionSC")
        });
        AddNavGroup(flow, "Precios y compras", "", "Precios",    new (string, string)[] {
            ("Banco de precios",        "Buscador"),
            ("Buscador de materiales",  "Buscador"),
            ("Cotizaciones",            "Cotizaciones"),
            ("Comparación proveedores", "ComparacionProveedores"),
            ("Lista de compra",         "ListaCompra"),
            ("Monedas",                 "Monedas")
        });
        AddNavGroup(flow, "Cierre",            "", "Cierre",     new (string, string)[] {
            ("Revisión final",          "RevisionFinal"),
            ("Hallazgos",               "Hallazgos"),
            ("Congelamiento de precios","Congelamiento"),
            ("Versiones",               "Versiones"),
            ("Órdenes de cambio",       "OrdenesCambio")
        });
        AddNavGroup(flow, "Entrega",           "", "Entrega",    new (string, string)[] {
            ("Oferta comercial",        "OfertaComercial"),
            ("Exportar PDF",            "ExportarPDF"),
            ("Exportar Excel",          "ExportarExcel"),
            ("Exportar Word",           "ExportarWord"),
            ("Paquete final",           "PaqueteFinal")
        });

        // Right side: total + recalculate + settings
        var rightFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Dock = DockStyle.Right,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        rightFlow.Controls.Add(BuildNavIconBtn("", "Configuración",      () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        rightFlow.Controls.Add(BuildNavIconBtn("", "Recalcular",         () => RecalculateRequested?.Invoke(this, EventArgs.Empty)));
        rightFlow.Controls.Add(BuildNavIconBtn("", "Exportar",           () => ExportRequested?.Invoke(this, EventArgs.Empty)));
        rightFlow.Controls.Add(BuildTotalChip());

        panel.Controls.Add(rightFlow);
        panel.Controls.Add(flow);
        panel.Controls.Add(sep);
        return panel;
    }

    private void AddNavGroup(FlowLayoutPanel host, string label, string? chevron, string groupKey, (string label, string page)[] items)
    {
        bool hasDropdown = chevron != null;
        int textW = TextRenderer.MeasureText(label, AppTheme.Fonts.Micro(FontStyle.Bold)).Width;
        int btnW = textW + (hasDropdown ? 30 : 20);

        var btn = new Panel
        {
            Width = btnW,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
            Tag = groupKey
        };
        bool hov = false;

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool active = string.Equals(_activeGroup, groupKey, StringComparison.OrdinalIgnoreCase);
            Color fg = (active || hov) ? AppTheme.OnPrimary : NavText;

            if (hov && !active)
            {
                var r = new Rectangle(2, 3, btn.Width - 4, btn.Height - 6);
                using var path = AppTheme.RoundedRect(r, 4);
                using var fill = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                e.Graphics.FillPath(fill, path);
            }

            int labelW = btn.Width - (hasDropdown ? 18 : 8);
            TextRenderer.DrawText(e.Graphics, label,
                AppTheme.Fonts.Micro(FontStyle.Bold),
                new Rectangle(8, 0, labelW, btn.Height),
                fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            if (hasDropdown)
            {
                TextRenderer.DrawText(e.Graphics, "",
                    AppTheme.Fonts.Icon(7F, FontStyle.Regular),
                    new Rectangle(btn.Width - 16, 0, 12, btn.Height),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }

            if (active)
            {
                using var underline = new SolidBrush(QubiBlue);
                e.Graphics.FillRectangle(underline, 8, btn.Height - 2, btn.Width - 16, 2);
            }
        };

        btn.MouseEnter += (_, _) => { hov = true;  btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };

        if (!hasDropdown)
        {
            string page = items[0].page;
            btn.Click += (_, _) => NavigationRequested?.Invoke(this, page);
        }
        else
        {
            btn.Click += (_, _) =>
            {
                var menu = new ContextMenuStrip();
                foreach (var (itemLabel, itemPage) in items)
                {
                    string pg = itemPage;
                    bool cur = string.Equals(PageToGroup(pg), _activeGroup, StringComparison.OrdinalIgnoreCase);
                    var mi = (ToolStripMenuItem)menu.Items.Add(itemLabel, null, (_, _) => NavigationRequested?.Invoke(this, pg));
                    if (cur) mi.Checked = true;
                }
                menu.Show(btn, new Point(0, btn.Height));
            };
        }

        _navBtns[groupKey] = btn;
        host.Controls.Add(btn);
    }

    private Control BuildNavIconBtn(string glyph, string tooltip, Action onClick)
    {
        var btn = new Panel
        {
            Width = 28,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        bool hov = false;
        btn.Paint += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, glyph,
                AppTheme.Fonts.Icon(12F, FontStyle.Regular),
                btn.ClientRectangle,
                hov ? AppTheme.OnPrimary : NavText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.MouseEnter += (_, _) => { hov = true;  btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => onClick();
        _tip.SetToolTip(btn, tooltip);
        return btn;
    }

    private Control BuildTotalChip()
    {
        var panel = new Panel
        {
            Width = 100,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 4, 0)
        };
        _totalLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "—",
            ForeColor = NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            BackColor = Color.Transparent
        };
        panel.Controls.Add(_totalLabel);
        return panel;
    }
}
