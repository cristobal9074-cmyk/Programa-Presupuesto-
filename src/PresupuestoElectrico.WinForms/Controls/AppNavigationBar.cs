using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppNavigationBar : UserControl
{
    public const int CommandBarHeight = 36;
    public const int TotalHeight = AppTheme.Metrics.NavigationBarHeight + CommandBarHeight;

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

    private string _activePage = "";
    private readonly Dictionary<string, SmoothPanel> _tabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Label> _badgeDots = new(StringComparer.OrdinalIgnoreCase);
    private SmoothPanel? _autoSaveToggle;
    private Label? _autoSaveLabel;
    private bool _autoSaveEnabled = true;
    private Action<string>? _setTotal;
    private Action<string, Color>? _setSaveState;
    private readonly ToolTip _tip = new();

    public AppNavigationBar()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Panel;
        Height = TotalHeight;
        MinimumSize = new Size(0, TotalHeight);
        BuildBar();
    }

    public void SetActivePage(string page)
    {
        _activePage = PageToStageKey(page ?? "");
        foreach (var kv in _tabs)
            kv.Value.Invalidate(true);
    }

    private static string PageToStageKey(string page) => page.ToLowerInvariant() switch
    {
        "inicio" or "proyecto" or "dashboard" => "Dashboard",
        "itemizado" => "Itemizado",
        "cubicacion" or "cubicacionsc" or "plantillas" or "conjuntoselectricos" or "buscador" or "listacompra" => "Cubicacion",
        "hojacosto" or "monedas" or "auditoriaprecios" => "HojaCosto",
        "revisionfinal" or "exportar" => "RevisionFinal",
        _ => page
    };

    public void UpdateTotal(decimal ventaUf)
    {
        string text = ventaUf.ToString("#,0.###", CultureInfo.CurrentCulture) + " UF";
        _setTotal?.Invoke(text);
    }

    public void UpdateKpis(decimal venta, decimal costo, decimal margen) => UpdateTotal(venta);

    public void UpdateSaveState(bool unsaved, string? detail = null)
    {
        if (unsaved)
            _setSaveState?.Invoke("Sin guardar", AppTheme.State.Warning.Foreground);
        else
            _setSaveState?.Invoke(string.IsNullOrWhiteSpace(detail) ? "Guardado" : detail, AppTheme.State.Success.Foreground);
    }

    public void UpdateAutoSaveState(bool enabled, string? detail = null)
    {
        _autoSaveEnabled = enabled;
        if (_autoSaveLabel != null && !_autoSaveLabel.IsDisposed)
        {
            _autoSaveLabel.Text = "Auto";
            _autoSaveLabel.ForeColor = enabled ? AppTheme.SidebarText : AppTheme.InkSecondary;
        }

        if (_autoSaveToggle != null && !_autoSaveToggle.IsDisposed)
        {
            _tip.SetToolTip(
                _autoSaveToggle,
                enabled
                    ? string.IsNullOrWhiteSpace(detail) ? "Autoguardado activo cada 30 minutos" : detail
                    : "Autoguardado desactivado");
            _autoSaveToggle.Invalidate();
        }
    }

    public void SetTabBadge(string pageKey, bool visible, Color color)
    {
        if (!_badgeDots.TryGetValue(pageKey, out var dot) || dot.IsDisposed) return;
        dot.Visible = visible;
        dot.BackColor = color;
        if (_tabs.TryGetValue(pageKey, out var tab) && !tab.IsDisposed)
            tab.Invalidate(true);
    }

    private void BuildBar()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, CommandBarHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, AppTheme.Metrics.NavigationBarHeight));
        root.Controls.Add(BuildCommandBar(), 0, 0);
        root.Controls.Add(BuildNavigationRow(), 0, 1);

        Controls.Add(root);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.Border });
    }

    private Control BuildCommandBar()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.SidebarDark,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(10, 3, 10, 3)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, CommandBarHeight - 6));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 470));

        root.Controls.Add(BuildCommandLeft(), 0, 0);
        root.Controls.Add(BuildCommandSearch(), 1, 0);
        root.Controls.Add(BuildCommandRight(), 2, 0);

        return root;
    }

    private Control BuildNavigationRow()
    {
        int h = AppTheme.Metrics.NavigationBarHeight;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(12, 6, 12, 6)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, h - 12));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 196));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));

        root.Controls.Add(BuildBrand(), 0, 0);
        root.Controls.Add(BuildTabs(), 1, 0);
        root.Controls.Add(BuildStatusStrip(), 2, 0);
        root.Controls.Add(BuildActions(), 3, 0);

        return root;
    }

    private Control BuildCommandLeft()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0),
            BackColor = AppTheme.SidebarDark
        };

        Control[] controls =
        [
            MakeAutoSaveSwitch(),
            CreateCommandIcon("\uE74E", "Guardar", () => SaveRequested?.Invoke(this, EventArgs.Empty), solid: true),
            CreateCommandIcon("\uE7A7", "Deshacer", () => UndoRequested?.Invoke(this, EventArgs.Empty)),
            CreateCommandIcon("\uE7A6", "Rehacer", () => RedoRequested?.Invoke(this, EventArgs.Empty)),
            CreateCommandIcon("\uE8E5", "Abrir proyecto", () => OpenProjectRequested?.Invoke(this, EventArgs.Empty)),
            CreateCommandIcon("\uE712", "Más acciones", ShowCommandMenu)
        ];

        foreach (Control control in controls)
            host.Controls.Add(control);

        void Relayout() => LayoutCommandControls(host, controls, alignRight: false);
        host.Layout += (_, _) => Relayout();
        host.Resize += (_, _) => Relayout();
        host.HandleCreated += (_, _) => Relayout();

        return host;
    }

    private Control MakeAutoSaveSwitch()
    {
        var panel = new Panel
        {
            Width = 88,
            Height = 28,
            BackColor = AppTheme.SidebarDark,
            Margin = AppTheme.Pad(0),
            Cursor = Cursors.Hand
        };

        _autoSaveLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = 40,
            Text = "Auto",
            ForeColor = AppTheme.SidebarText,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark,
            Cursor = Cursors.Hand
        };
        _autoSaveToggle = new SmoothPanel
        {
            Dock = DockStyle.Right,
            Width = 40,
            Height = 20,
            Margin = AppTheme.Pad(0, 4, 0, 4),
            BackColor = AppTheme.SidebarDark,
            Cursor = Cursors.Hand
        };
        _autoSaveToggle.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(1, 4, 37, 16);
            using var path = AppTheme.RoundedRect(track, 8);
            using var fill = new SolidBrush(_autoSaveEnabled ? AppTheme.Green : AppTheme.Darken(AppTheme.SidebarDark, 0.18F));
            using var border = new Pen(_autoSaveEnabled ? AppTheme.Green : AppTheme.Surfaces.TitleBarDivider);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);

            using var knob = new SolidBrush(AppTheme.Panel);
            e.Graphics.FillEllipse(knob, _autoSaveEnabled ? 23 : 4, 6, 12, 12);
        };
        _autoSaveToggle.Click += (_, _) => AutoSaveToggleRequested?.Invoke(this, EventArgs.Empty);
        panel.Click += (_, _) => AutoSaveToggleRequested?.Invoke(this, EventArgs.Empty);
        _autoSaveLabel.Click += (_, _) => AutoSaveToggleRequested?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(panel, "Autoguardado activo cada 30 minutos");
        _tip.SetToolTip(_autoSaveLabel, "Autoguardado activo cada 30 minutos");
        _tip.SetToolTip(_autoSaveToggle, "Autoguardado activo cada 30 minutos");

        panel.Controls.Add(_autoSaveToggle);
        panel.Controls.Add(_autoSaveLabel);
        return panel;
    }

    private Control BuildCommandSearch()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0),
            BackColor = AppTheme.SidebarDark
        };

        var search = new SearchBox
        {
            ChromeStyle = true,
            CommandPaletteMode = true,
            PlaceholderText = "Buscar",
            Width = 300,
            Height = 28,
            MinimumSize = new Size(260, 28),
            MaximumSize = new Size(380, 28),
            Margin = AppTheme.Pad(0),
            BackColor = AppTheme.SidebarDark
        };
        search.SearchRequested += (_, _) => SearchRequested?.Invoke(search, EventArgs.Empty);

        host.Controls.Add(search);
        void Relayout()
        {
            int w = Math.Min(search.MaximumSize.Width, Math.Max(search.MinimumSize.Width, host.ClientSize.Width - 24));
            search.Width = w;
            search.Left = Math.Max(0, (host.ClientSize.Width - search.Width) / 2);
            search.Top = Math.Max(0, (host.ClientSize.Height - search.Height) / 2);
        }

        host.Layout += (_, _) => Relayout();
        host.Resize += (_, _) => Relayout();
        host.HandleCreated += (_, _) => Relayout();
        return host;
    }

    private Control BuildCommandRight()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0),
            BackColor = AppTheme.SidebarDark
        };

        Control[] controls =
        [
            BuildUserBadge(),
            CreateCommandIcon("\uE895", "Recalcular", () => RecalculateRequested?.Invoke(this, EventArgs.Empty)),
            CreateCommandIcon("\uE8A5", "Exportar", () => ExportRequested?.Invoke(this, EventArgs.Empty)),
            CreateCommandIcon("\uE713", "Configuración", () => SettingsRequested?.Invoke(this, EventArgs.Empty))
        ];

        foreach (Control control in controls)
            host.Controls.Add(control);

        void Relayout() => LayoutCommandControls(host, controls, alignRight: true);
        host.Layout += (_, _) => Relayout();
        host.Resize += (_, _) => Relayout();
        host.HandleCreated += (_, _) => Relayout();

        return host;
    }

    private Control BuildUserBadge()
    {
        var badge = new Label
        {
            Width = 30,
            Height = 28,
            Margin = AppTheme.Pad(0),
            Text = "PE",
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        badge.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(3, 2, 24, 24);
            using var path = AppTheme.RoundedRect(rect, 12);
            using var brush = new SolidBrush(AppTheme.Navy);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, "PE", badge.Font, rect, AppTheme.OnPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        _tip.SetToolTip(badge, "Presupuesto Eléctrico PRO");
        return badge;
    }

    private ModernActionButton CreateCommandIcon(string glyph, string tooltip, Action onClick, bool solid = false)
    {
        var button = new ModernActionButton
        {
            Text = string.Empty,
            IconGlyph = glyph,
            IconOnly = true,
            DrawBorder = false,
            Width = 28,
            Height = 28,
            MinimumSize = new Size(28, 28),
            CornerRadius = 5,
            Margin = AppTheme.Pad(0),
            Cursor = Cursors.Hand,
            AccessibleName = tooltip,
            TabStop = false
        };

        button.Configure(
            solid ? AppTheme.Navy : AppTheme.SidebarDark,
            AppTheme.SidebarText,
            solid ? AppTheme.Navy : AppTheme.SidebarDark,
            solid ? AppTheme.Blue : AppTheme.SidebarHover,
            solid ? AppTheme.Blue : AppTheme.SidebarHover,
            solid ? AppTheme.Darken(AppTheme.Blue, 0.18F) : AppTheme.SidebarHover,
            ghost: !solid);
        button.Click += (_, _) => onClick();
        _tip.SetToolTip(button, tooltip);
        return button;
    }

    private void ShowCommandMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Nuevo proyecto", null, (_, _) => NewProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Abrir proyecto", null, (_, _) => OpenProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Proyectos recientes", null, (_, _) => RecentProjectsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Recalcular presupuesto", null, (_, _) => RecalculateRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Configuración", null, (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Show(this, new Point(172, CommandBarHeight));
    }

    private static void LayoutCommandControls(Panel host, IReadOnlyList<Control> controls, bool alignRight)
    {
        if (host.IsDisposed || host.ClientSize.Width <= 0 || host.ClientSize.Height <= 0 || controls.Count == 0)
            return;

        const int spacing = 0;
        int maxHeight = 0;
        int totalWidth = 0;

        foreach (Control control in controls)
        {
            if (control.IsDisposed)
                continue;

            maxHeight = Math.Max(maxHeight, control.Height);
            totalWidth += control.Width;
        }

        totalWidth += Math.Max(0, controls.Count - 1) * spacing;

        int x = alignRight
            ? Math.Max(0, host.ClientSize.Width - totalWidth)
            : 0;

        int y = Math.Max(0, (host.ClientSize.Height - maxHeight) / 2);

        foreach (Control control in controls)
        {
            if (control.IsDisposed)
                continue;

            int childY = y + Math.Max(0, (maxHeight - control.Height) / 2);
            control.Location = new Point(x, childY);
            x += control.Width + spacing;
        }
    }

    private Control BuildBrand()
    {
        var brand = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        var logoBox = new Panel { Dock = DockStyle.Left, Width = 36, BackColor = Color.Transparent };
        logoBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 2, 30, 30);
            using var path = AppTheme.RoundedRect(rect, 10);
            using var brush = new LinearGradientBrush(rect, AppTheme.Surfaces.BrandGradientStart, AppTheme.Surfaces.BrandGradientEnd, 135F);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, "PE", AppTheme.Fonts.Micro(FontStyle.Bold), rect, AppTheme.OnPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Presupuesto PRO",
            ForeColor = AppTheme.Surfaces.Ink,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false,
            BackColor = Color.Transparent
        };
        brand.Controls.Add(title);
        brand.Controls.Add(logoBox);
        return brand;
    }

    private Control BuildTabs()
    {
        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(4, 0, 4, 0),
            Margin = AppTheme.Pad(0)
        };
        AddTab(tabs, "Proyecto",   "", "Dashboard",     100);
        AddTab(tabs, "Itemizado",  "", "Itemizado",     108);
        AddTab(tabs, "Cubicación", "", "Cubicacion",    120);
        AddTab(tabs, "Costo",      "", "HojaCosto",      90);
        AddTab(tabs, "Revisión",   "", "RevisionFinal", 100);
        return tabs;
    }

    private Control BuildStatusStrip()
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 2, 0, 0)
        };
        flow.Controls.Add(MakeChip("Total venta", "â€”", AppTheme.Blue, out _setTotal));
        flow.Controls.Add(MakeStatusChip("Guardado", "â€”", AppTheme.Green, out _setSaveState));
        return flow;
    }

    private Control BuildActions()
    {
        return new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
    }

    private ModernActionButton CreateRibbonAction(string text, string iconGlyph, Color back, Color fore, int width, Action onClick, string tooltip, bool solid = false, bool iconOnly = false)
    {
        var button = new ModernActionButton
        {
            Text = text,
            IconGlyph = iconGlyph,
            IconOnly = iconOnly,
            Width = width,
            MinimumSize = new Size(width, AppTheme.Metrics.RibbonButtonHeight),
            Height = AppTheme.Metrics.RibbonButtonHeight,
            Margin = AppTheme.Pad(2, 2, 0, 0),
            Cursor = Cursors.Hand
        };

        if (solid)
        {
            button.Configure(
                back,
                fore,
                back,
                AppTheme.Blue,
                AppTheme.Blue,
                AppTheme.Blue,
                ghost: false);
        }
        else
        {
            button.Configure(
                back,
                fore,
                AppTheme.Border,
                AppTheme.InfoSoft,
                AppTheme.Blue,
                AppTheme.InfoSoft,
                ghost: true);
        }

        button.Click += (_, _) => onClick();
        _tip.SetToolTip(button, tooltip);
        return button;
    }

    private ModernActionButton CreateRibbonOverflowButton()
    {
        var button = new ModernActionButton
        {
            Text = "",
            IconGlyph = "\uE712",
            IconOnly = true,
            Width = 32,
            MinimumSize = new Size(32, AppTheme.Metrics.RibbonButtonHeight),
            Height = AppTheme.Metrics.RibbonButtonHeight,
            Margin = AppTheme.Pad(2, 2, 0, 0),
            Cursor = Cursors.Hand
        };

        button.Configure(
            AppTheme.Panel,
            AppTheme.Navy,
            AppTheme.Border,
            AppTheme.InfoSoft,
            AppTheme.Blue,
            AppTheme.InfoSoft,
            ghost: true);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Nuevo proyecto", null, (_, _) => NewProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Abrir proyecto", null, (_, _) => OpenProjectRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Proyectos recientes", null, (_, _) => RecentProjectsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Recalcular presupuesto", null, (_, _) => RecalculateRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Configuración y preferencias", null, (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty));

        button.Click += (_, _) => menu.Show(button, new Point(0, button.Height + 2));
        _tip.SetToolTip(button, "Más acciones");
        return button;
    }

    private void AddTab(FlowLayoutPanel host, string title, string icon, string page, int width)
    {
        var tab = new SmoothPanel
        {
            Width = width, Height = AppTheme.Metrics.NavTabHeight,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 4, 0),
            Padding = AppTheme.Pad(6, 0, 6, 0),
            Cursor = Cursors.Hand,
            Tag = page
        };
        tab.Paint += (_, e) => PaintTab(tab, e.Graphics);

        var iconLabel = new Label
        {
            Dock = DockStyle.Left, Width = 18, Text = icon,
            ForeColor = AppTheme.InkSubtle,
            Font = AppTheme.Fonts.Icon(11F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent, Cursor = Cursors.Hand
        };
        var titleLabel = new Label
        {
            Dock = DockStyle.Fill, Text = title,
            ForeColor = AppTheme.Surfaces.Ink,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true, BackColor = Color.Transparent,
            Cursor = Cursors.Hand, UseMnemonic = false
        };

        void ClickTab(object? _, EventArgs __) => NavigationRequested?.Invoke(this, page);
        tab.Click += ClickTab;
        iconLabel.Click += ClickTab;
        titleLabel.Click += ClickTab;
        tab.MouseEnter += (_, _) => { if (!IsActive(page)) { tab.BackColor = AppTheme.InfoSoft; tab.Invalidate(); } };
        tab.MouseLeave += (_, _) => { if (!IsActive(page)) { tab.BackColor = AppTheme.PanelSoft; tab.Invalidate(); } };

        var badgeDot = new Label
        {
            AutoSize = false, Width = 7, Height = 7,
            BackColor = AppTheme.Orange, Visible = false, Cursor = Cursors.Hand
        };
        badgeDot.Click += ClickTab;
        tab.Controls.Add(titleLabel);
        tab.Controls.Add(iconLabel);
        tab.Controls.Add(badgeDot);
        badgeDot.BringToFront();
        tab.Paint += (_, _) =>
        {
            if (badgeDot.Visible)
                badgeDot.Location = new Point(tab.Width - 9, 5);
        };

        _tabs[page] = tab;
        _badgeDots[page] = badgeDot;
        host.Controls.Add(tab);
    }

    private bool IsActive(string page)
        => string.Equals(page, _activePage, StringComparison.OrdinalIgnoreCase);

    private void PaintTab(Control tab, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool active = tab.Tag is string page && IsActive(page);
        Color fill = active ? AppTheme.InfoSoft : tab.BackColor;
        var rect = new Rectangle(0, 0, tab.Width - 1, tab.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 10);
        using var fillBrush = new SolidBrush(fill);
        graphics.FillPath(fillBrush, path);
        if (active)
        {
            using var border = new Pen(AppTheme.Blue);
            graphics.DrawPath(border, path);
            using var underline = new SolidBrush(AppTheme.Blue);
            graphics.FillRectangle(underline, 8, tab.Height - 3, tab.Width - 16, 2);
        }
        foreach (Control child in tab.Controls)
            child.ForeColor = active ? AppTheme.Blue : AppTheme.TextDark;
    }

    private static Control MakeChip(string label, string initialValue, Color valueColor, out Action<string> updateValue)
    {
        var labelFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Table(FontStyle.Bold);
        int chipH = AppTheme.Metrics.ChipHeight;
        string[] val = { initialValue };
        Color[] color = { valueColor };
        int w = AppTheme.Controls.PreferredChipWidth(label, initialValue, labelFont, valueFont);

        var chip = new SmoothPanel
        {
            Width = w, Height = chipH,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 0, 4, 0),
            Cursor = Cursors.Default
        };
        chip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Md);
            using var fill = new SolidBrush(AppTheme.Surfaces.ChipFill);
            using var border = new Pen(AppTheme.Surfaces.ChipBorder);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, label, labelFont, new Rectangle(8, 4, chip.Width - 12, 12), AppTheme.InkSecondary, TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, val[0], valueFont, new Rectangle(8, 17, chip.Width - 12, 16), color[0], TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };

        updateValue = v =>
        {
            if (chip.IsDisposed) return;
            val[0] = v;
            chip.Width = AppTheme.Controls.PreferredChipWidth(label, v, labelFont, valueFont);
            chip.Invalidate();
        };
        return chip;
    }

    private static Control MakeStatusChip(string label, string initialValue, Color valueColor, out Action<string, Color> updateValue)
    {
        var labelFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Table(FontStyle.Bold);
        int chipH = AppTheme.Metrics.ChipHeight;
        string[] val = { initialValue };
        Color[] color = { valueColor };
        int w = AppTheme.Controls.PreferredChipWidth(label, initialValue, labelFont, valueFont);

        var chip = new SmoothPanel
        {
            Width = w, Height = chipH,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Cursor = Cursors.Default
        };
        chip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Md);
            using var fill = new SolidBrush(AppTheme.Surfaces.ChipFill);
            using var border = new Pen(AppTheme.Surfaces.ChipBorder);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, label, labelFont, new Rectangle(8, 4, chip.Width - 12, 12), AppTheme.InkSecondary, TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, val[0], valueFont, new Rectangle(8, 17, chip.Width - 12, 16), color[0], TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };

        updateValue = (v, c) =>
        {
            if (chip.IsDisposed) return;
            val[0] = v;
            color[0] = c;
            chip.Width = AppTheme.Controls.PreferredChipWidth(label, v, labelFont, valueFont);
            chip.Invalidate();
        };
        return chip;
    }

}


