using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppNavigationBar : UserControl
{
    public const int CommandBarHeight = 64;
    public const int TotalHeight = CommandBarHeight + AppTheme.Metrics.NavigationBarHeight;

    private readonly ToolTip _tip = new();
    private readonly Dictionary<string, Panel> _groupButtons = new(StringComparer.OrdinalIgnoreCase);

    private string _activeGroup = "";
    private Label? _projectTitleLabel;
    private Label? _saveStateDot;
    private Label? _saveStateText;
    private SearchBox? _searchBox;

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
    public event EventHandler? ReviewClicked;
    public event EventHandler? NotificationsClicked;
    public event EventHandler? MoreClicked;

    public AppNavigationBar()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Qubi.HeaderTop;
        Height = TotalHeight;
        MinimumSize = new Size(0, TotalHeight);
        BuildBar();
    }

    public void SetActivePage(string page)
    {
        _activeGroup = PageToGroup(page);
        foreach (var button in _groupButtons.Values)
            button.Invalidate();
    }

    public void UpdateTotal(decimal ventaUf)
    {
        // El HTML de referencia muestra el total dentro del área de trabajo,
        // no en esta barra. Se deja como no-op para no introducir ruido visual.
    }

    public void UpdateKpis(decimal venta, decimal costo, decimal margen) => UpdateTotal(venta);

    public void UpdateSaveState(bool unsaved, string? detail = null)
    {
        if (_saveStateDot == null || _saveStateText == null)
            return;

        if (unsaved)
        {
            _saveStateDot.BackColor = AppTheme.Amber;
            _saveStateText.Text = "Sin guardar";
            _saveStateText.ForeColor = AppTheme.Amber;
        }
        else
        {
            _saveStateDot.BackColor = AppTheme.Qubi.SaveGreen;
            _saveStateText.Text = string.IsNullOrWhiteSpace(detail) ? "Guardado" : detail;
            _saveStateText.ForeColor = AppTheme.Qubi.NavText;
        }
    }

    public void UpdateAutoSaveState(bool enabled, string? detail = null)
    {
        if (_saveStateDot == null || _saveStateText == null)
            return;

        if (!string.IsNullOrWhiteSpace(detail))
        {
            _saveStateText.Text = detail;
            _saveStateText.ForeColor = AppTheme.Qubi.NavText;
        }
        else if (enabled)
        {
            _saveStateDot.BackColor = AppTheme.Qubi.SaveGreen;
            _saveStateText.Text = "Autoguardado activo";
            _saveStateText.ForeColor = AppTheme.Qubi.NavText;
        }
    }

    public void SetTabBadge(string pageKey, bool visible, Color color)
    {
        // Reservado para futuras insignias en la barra superior.
    }

    public void SetProjectTitle(string title)
    {
        if (_projectTitleLabel != null)
            _projectTitleLabel.Text = string.IsNullOrWhiteSpace(title) ? "Proyecto sin nombre" : title.Trim();
    }

    private void BuildBar()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = AppTheme.Qubi.HeaderTop,
            ColumnCount = 1,
            RowCount = 2
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, CommandBarHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppTheme.Metrics.NavigationBarHeight));
        root.Controls.Add(BuildTopBar(), 0, 0);
        root.Controls.Add(BuildNavBar(), 0, 1);
        Controls.Add(root);
    }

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
            using var brush = new LinearGradientBrush(rect, AppTheme.Qubi.HeaderTop, AppTheme.Qubi.HeaderBot, 180F);
            e.Graphics.FillRectangle(brush, rect);
        };

        var left = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = new Padding(14, 12, 8, 12)
        };
        left.Controls.Add(BuildLogoBadge());
        left.Controls.Add(BuildBrandText());
        left.Controls.Add(BuildProjectSwitcher());

        var searchHost = BuildSearchHost();
        var actions = BuildActionHost();

        panel.Controls.Add(actions);
        panel.Controls.Add(searchHost);
        panel.Controls.Add(left);
        return panel;
    }

    private Control BuildLogoBadge()
    {
        var box = new Panel
        {
            Width = 34,
            Height = 34,
            Margin = new Padding(0, 3, 10, 0),
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };

        box.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, 34, 34);
            using var path = AppTheme.RoundedRect(rect, 9);
            using var fill = new LinearGradientBrush(rect, AppTheme.Qubi.Blue, AppTheme.Qubi.BlueHover, 135F);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "PE",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                rect, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        box.Click += (_, _) => NavigationRequested?.Invoke(this, "Dashboard");
        _tip.SetToolTip(box, "Inicio");
        return box;
    }

    private Control BuildBrandText()
    {
        var brand = new Panel
        {
            Width = 182,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 8, 0)
        };

        brand.Paint += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, "Presupuesto Eléctrico PRO",
                AppTheme.Fonts.Table(FontStyle.Bold),
                new Rectangle(0, 10, brand.Width, 18),
                AppTheme.OnPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(e.Graphics, "Software profesional de presupuestos",
                AppTheme.Fonts.Micro(FontStyle.Regular),
                new Rectangle(0, 28, brand.Width, 13),
                AppTheme.Qubi.NavText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };

        brand.Click += (_, _) => NavigationRequested?.Invoke(this, "Dashboard");
        return brand;
    }

    private Control BuildProjectSwitcher()
    {
        var btn = new Panel
        {
            Width = 252,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Cursor = Cursors.Hand
        };
        bool hover = false;

        var label = new Label
        {
            Left = 10,
            Top = 10,
            Width = 190,
            Height = 11,
            Text = "Proyecto",
            ForeColor = AppTheme.Qubi.NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            BackColor = Color.Transparent
        };

        _projectTitleLabel = new Label
        {
            Left = 10,
            Top = 25,
            Width = 198,
            Height = 18,
            Text = "Proyecto sin nombre",
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 10, btn.Width - 2, 38);
            using var path = AppTheme.RoundedRect(rect, 7);
            using var fill = new SolidBrush(Color.FromArgb(hover ? 20 : 12, 255, 255, 255));
            using var border = new Pen(Color.FromArgb(hover ? 42 : 22, 255, 255, 255));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, "▼",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                new Rectangle(btn.Width - 24, 10, 16, 38),
                AppTheme.Qubi.NavText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };

        btn.MouseEnter += (_, _) => { hover = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hover = false; btn.Invalidate(); };
        btn.Click += (_, _) => ShowProjectMenu(btn);
        label.Click += (_, _) => ShowProjectMenu(btn);
        _projectTitleLabel.Click += (_, _) => ShowProjectMenu(btn);

        btn.Controls.Add(label);
        btn.Controls.Add(_projectTitleLabel);
        return btn;
    }

    private void ShowProjectMenu(Control anchor)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Nuevo proyecto", null, (_, _) => NewProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Abrir proyecto", null, (_, _) => OpenProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Proyectos recientes", null, (_, _) => RecentProjectsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Guardar", null, (_, _) => SaveRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Deshacer", null, (_, _) => UndoRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Rehacer", null, (_, _) => RedoRequested?.Invoke(this, EventArgs.Empty));
        menu.Show(anchor, new Point(0, CommandBarHeight - 8));
    }

    private Control BuildSearchHost()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = new Padding(16, 15, 16, 15)
        };

        _searchBox = new SearchBox
        {
            ChromeStyle = true,
            CommandPaletteMode = true,
            PlaceholderText = "Buscar",
            Height = 34,
            MinimumSize = new Size(220, 34),
            MaximumSize = new Size(520, 34),
            BackColor = Color.FromArgb(16, 27, 44)
        };
        _searchBox.SearchRequested += (_, _) => SearchRequested?.Invoke(this, EventArgs.Empty);

        host.Controls.Add(_searchBox);
        host.Resize += (_, _) => LayoutSearchBox(host);
        host.Layout += (_, _) => LayoutSearchBox(host);
        host.HandleCreated += (_, _) => LayoutSearchBox(host);
        return host;
    }

    private void LayoutSearchBox(Panel host)
    {
        if (_searchBox == null || host.ClientSize.Width <= 0)
            return;

        int width = Math.Min(_searchBox.MaximumSize.Width, Math.Max(_searchBox.MinimumSize.Width, host.ClientSize.Width - 12));
        _searchBox.Width = width;
        _searchBox.Left = Math.Max(0, (host.ClientSize.Width - width) / 2);
        _searchBox.Top = 0;
    }

    private Control BuildActionHost()
    {
        var host = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 12, 0)
        };

        host.Controls.Add(BuildAvatarButton());
        host.Controls.Add(BuildReviewButton());
        host.Controls.Add(BuildIconButton("\uE713", "Configuración", () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        host.Controls.Add(BuildIconButton("\uE7ED", "Notificaciones", () => NotificationsClicked?.Invoke(this, EventArgs.Empty)));
        host.Controls.Add(BuildSaveStatePanel());
        return host;
    }

    private Control BuildSaveStatePanel()
    {
        var panel = new Panel
        {
            Width = 116,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 8, 0)
        };

        _saveStateDot = new Label
        {
            Width = 6,
            Height = 6,
            BackColor = AppTheme.Qubi.SaveGreen,
            Text = string.Empty
        };

        _saveStateText = new Label
        {
            AutoSize = true,
            Text = "Guardado",
            ForeColor = AppTheme.Qubi.NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            BackColor = Color.Transparent
        };

        panel.Controls.Add(_saveStateDot);
        panel.Controls.Add(_saveStateText);
        panel.Layout += (_, _) => LayoutSaveState(panel);
        panel.Resize += (_, _) => LayoutSaveState(panel);
        panel.HandleCreated += (_, _) => LayoutSaveState(panel);
        return panel;
    }

    private void LayoutSaveState(Panel panel)
    {
        if (_saveStateDot == null || _saveStateText == null || panel.ClientSize.Height <= 0)
            return;

        int cy = panel.ClientSize.Height / 2;
        _saveStateDot.Location = new Point(6, cy - 3);
        _saveStateText.Location = new Point(16, cy - (_saveStateText.Height / 2));
    }

    private Control BuildIconButton(string glyph, string tooltip, Action onClick)
    {
        var btn = new Panel
        {
            Width = 34,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        bool hover = false;

        btn.Paint += (_, e) =>
        {
            if (hover)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(3, 15, 28, 28);
                using var path = AppTheme.RoundedRect(rect, 6);
                using var fill = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                e.Graphics.FillPath(fill, path);
            }

            TextRenderer.DrawText(e.Graphics, glyph,
                AppTheme.Fonts.Icon(15F, FontStyle.Regular),
                btn.ClientRectangle,
                hover ? AppTheme.OnPrimary : AppTheme.Qubi.NavText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        btn.MouseEnter += (_, _) => { hover = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hover = false; btn.Invalidate(); };
        btn.Click += (_, _) => onClick();
        _tip.SetToolTip(btn, tooltip);
        return btn;
    }

    private Control BuildReviewButton()
    {
        var btn = new Panel
        {
            Width = 118,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0)
        };
        bool hover = false;

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 15, btn.Width, 28);
            using var path = AppTheme.RoundedRect(rect, 8);
            using var fill = new SolidBrush(hover ? AppTheme.Qubi.BlueHover : AppTheme.Qubi.Blue);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "Revisar",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                rect, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        btn.MouseEnter += (_, _) => { hover = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hover = false; btn.Invalidate(); };
        btn.Click += (_, _) => ReviewClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(btn, "Revisión final");
        return btn;
    }

    private Control BuildAvatarButton()
    {
        var btn = new Panel
        {
            Width = 36,
            Height = CommandBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 4, 0)
        };

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(4, 17, 24, 24);
            using var path = AppTheme.RoundedRect(rect, 12);
            using var fill = new LinearGradientBrush(rect, AppTheme.Qubi.Blue, AppTheme.Qubi.BlueHover, 135F);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "CS",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                rect, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        btn.Click += (_, _) => ShowUserMenu(btn);
        _tip.SetToolTip(btn, "Usuario");
        return btn;
    }

    private void ShowUserMenu(Control anchor)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Cristóbal Salgado", null, null).Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Preferencias", null, (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Alertas", null, (_, _) => NotificationsClicked?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Ayuda", null, (_, _) => SearchRequested?.Invoke(this, EventArgs.Empty));
        menu.Show(anchor, new Point(anchor.Width - 120, anchor.Height));
    }

    private Control BuildNavBar()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = AppTheme.Qubi.NavBg,
            Margin = Padding.Empty,
            Padding = new Padding(14, 0, 14, 0)
        };

        var topDivider = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Color.FromArgb(30, 255, 255, 255)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        AddGroup(flow, "Resumen", null, "Resumen", new[] { ("Resumen del presupuesto", "Dashboard") });
        AddGroup(flow, "Proyecto", "▼", "Proyecto", new[]
        {
            ("Datos del proyecto", "Proyecto"),
            ("Antecedentes", "Proyecto"),
            ("Alcances", "Proyecto"),
            ("Exclusiones", "Proyecto"),
            ("Condiciones comerciales", "Proyecto")
        });
        AddGroup(flow, "Presupuesto", "▼", "Presupuesto", new[]
        {
            ("Itemizado", "Itemizado"),
            ("Cubicación", "Cubicacion"),
            ("APU", "HojaCosto"),
            ("Plantillas", "Plantillas"),
            ("Conjuntos eléctricos", "ConjuntosElectricos"),
            ("Servicios comunes", "CubicacionSC")
        });
        AddGroup(flow, "Precios y compras", "▼", "Precios", new[]
        {
            ("Banco de precios", "Buscador"),
            ("Buscador de materiales", "Buscador"),
            ("Cotizaciones", "Cotizaciones"),
            ("Comparación proveedores", "ComparacionProveedores"),
            ("Lista de compra", "ListaCompra"),
            ("Monedas", "Monedas")
        });
        AddGroup(flow, "Cierre", "▼", "Cierre", new[]
        {
            ("Revisión final", "RevisionFinal"),
            ("Hallazgos", "Hallazgos"),
            ("Congelamiento de precios", "Congelamiento"),
            ("Versiones", "Versiones"),
        });
        AddGroup(flow, "Entrega", "▼", "Entrega", new[]
        {
            ("Oferta comercial", "OfertaComercial"),
            ("Exportar PDF", "ExportarPDF"),
            ("Exportar Excel", "ExportarExcel"),
            ("Exportar Word", "ExportarWord"),
            ("Paquete final", "PaqueteFinal")
        });

        panel.Controls.Add(flow);
        panel.Controls.Add(topDivider);
        return panel;
    }

    private void AddGroup(FlowLayoutPanel host, string label, string? chevron, string groupKey, (string label, string page)[] items)
    {
        bool hasDropdown = chevron != null;
        int width = TextRenderer.MeasureText(label, AppTheme.Fonts.Micro(FontStyle.Bold)).Width + (hasDropdown ? 30 : 18);

        var btn = new Panel
        {
            Width = width,
            Height = AppTheme.Metrics.NavigationBarHeight,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        bool hover = false;

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool active = string.Equals(_activeGroup, groupKey, StringComparison.OrdinalIgnoreCase);
            Color fg = (active || hover) ? AppTheme.OnPrimary : AppTheme.Qubi.NavText;

            if (hover && !active)
            {
                var rect = new Rectangle(2, 4, btn.Width - 4, btn.Height - 8);
                using var path = AppTheme.RoundedRect(rect, 4);
                using var fill = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                e.Graphics.FillPath(fill, path);
            }

            TextRenderer.DrawText(e.Graphics, label,
                AppTheme.Fonts.Micro(FontStyle.Bold),
                new Rectangle(8, 0, btn.Width - (hasDropdown ? 20 : 10), btn.Height),
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            if (hasDropdown)
            {
                TextRenderer.DrawText(e.Graphics, "▼",
                    AppTheme.Fonts.Micro(FontStyle.Bold),
                    new Rectangle(btn.Width - 16, 0, 12, btn.Height),
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }

            if (active)
            {
                using var underline = new SolidBrush(AppTheme.Qubi.Blue);
                e.Graphics.FillRectangle(underline, 8, btn.Height - 2, btn.Width - 16, 2);
            }
        };

        btn.MouseEnter += (_, _) => { hover = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hover = false; btn.Invalidate(); };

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
                    var mi = (ToolStripMenuItem)menu.Items.Add(itemLabel, null, (_, _) => NavigationRequested?.Invoke(this, pg));
                    if (string.Equals(PageToGroup(pg), _activeGroup, StringComparison.OrdinalIgnoreCase))
                        mi.Checked = true;
                }
                menu.Show(btn, new Point(0, btn.Height));
            };
        }

        _groupButtons[groupKey] = btn;
        host.Controls.Add(btn);
    }

    private static string PageToGroup(string page)
    {
        return page.Trim().ToLowerInvariant() switch
        {
            "inicio" or "dashboard" => "Resumen",
            "proyecto" => "Proyecto",
            "itemizado" or "cubicacion" or "cubicacionsc" or "hojacosto" or "plantillas" or "conjuntoselectricos" => "Presupuesto",
            "buscador" or "listacompra" or "cotizaciones" or "comparacionproveedores" or "monedas" => "Precios",
            "revisionfinal" or "hallazgos" or "congelamiento" or "versiones" => "Cierre",
            "ofertacomercial" or "exportarpdf" or "exportarexcel" or "exportarword" or "paquetefinal" => "Entrega",
            _ => page
        };
    }
}
