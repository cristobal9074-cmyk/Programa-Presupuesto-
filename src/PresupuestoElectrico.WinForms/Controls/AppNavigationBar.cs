using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppNavigationBar : UserControl
{
    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? NewProjectRequested;
    public event EventHandler? OpenProjectRequested;
    public event EventHandler? RecentProjectsRequested;
    public event EventHandler? ExportRequested;
    public event EventHandler? RecalculateRequested;
    public event EventHandler? SearchRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? UndoRequested;
    public event EventHandler? RedoRequested;
    public event EventHandler? AlertsClicked;

    private string _activePage = "";
    private readonly Dictionary<string, SmoothPanel> _tabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Label> _badgeDots = new(StringComparer.OrdinalIgnoreCase);
    private Label? _alertBadge;
    private Action<string>? _setTotal;
    private Action<string, Color>? _setSaveState;
    private readonly ToolTip _tip = new();

    public AppNavigationBar()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Panel;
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

    public void UpdateAlertBadge(int count, string text)
    {
        if (_alertBadge == null || _alertBadge.IsDisposed) return;
        _alertBadge.Visible = count > 0;
        _alertBadge.Text = text;
        _alertBadge.BackColor = count > 0 ? AppTheme.State.Error.Border : AppTheme.State.Success.Border;
    }

    public void SetTabBadge(string pageKey, bool visible, Color color)
    {
        if (!_badgeDots.TryGetValue(pageKey, out var dot) || dot.IsDisposed) return;
        dot.Visible = visible;
        dot.BackColor = color;
        if (_tabs.TryGetValue(pageKey, out var tab) && !tab.IsDisposed)
            tab.Invalidate(true);
    }

    public void SetWorkflowBar(Control bar)
    {
    }

    private void BuildBar()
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
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 520));

        root.Controls.Add(BuildBrand(), 0, 0);
        root.Controls.Add(BuildTabs(), 1, 0);
        root.Controls.Add(BuildStatusStrip(), 2, 0);
        root.Controls.Add(BuildActions(), 3, 0);

        Controls.Add(root);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.Border });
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
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 1, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        _alertBadge = new Label
        {
            Width = AppTheme.Scale(36, this),
            Height = AppTheme.Metrics.RibbonButtonHeight,
            Text = "0",
            Visible = false,
            BackColor = AppTheme.State.Error.Border,
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(4, 0, 0, 0)
        };
        _alertBadge.Click += (_, _) => AlertsClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(_alertBadge, "Alertas activas del presupuesto. Haz clic para revisar.");

        actions.Controls.Add(_alertBadge);
        actions.Controls.Add(CreateRibbonOverflowButton());
        actions.Controls.Add(CreateRibbonAction("Exportar", "\uE74A", AppTheme.Panel, AppTheme.Navy, 92, () => ExportRequested?.Invoke(this, EventArgs.Empty), "Exportar (Excel / PDF / Word)"));
        actions.Controls.Add(CreateRibbonAction("Buscar", "\uE721", AppTheme.Panel, AppTheme.Navy, 82, () => SearchRequested?.Invoke(this, EventArgs.Empty), "Buscar / ir a (Ctrl+K)"));
        actions.Controls.Add(CreateRibbonAction("Rehacer", "\uE7A6", AppTheme.Panel, AppTheme.Navy, 88, () => RedoRequested?.Invoke(this, EventArgs.Empty), "Rehacer (Ctrl+Y)"));
        actions.Controls.Add(CreateRibbonAction("Deshacer", "\uE7A7", AppTheme.Panel, AppTheme.Navy, 90, () => UndoRequested?.Invoke(this, EventArgs.Empty), "Deshacer (Ctrl+Z)"));
        actions.Controls.Add(CreateRibbonAction("Guardar", "\uE74E", AppTheme.Navy, AppTheme.OnPrimary, 102, () => SaveRequested?.Invoke(this, EventArgs.Empty), "Guardar proyecto (Ctrl+S)", solid: true));
        return actions;
    }

    private ModernActionButton CreateRibbonAction(string text, string iconGlyph, Color back, Color fore, int width, Action onClick, string tooltip, bool solid = false)
    {
        var button = new ModernActionButton
        {
            Text = text,
            IconGlyph = iconGlyph,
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
            Text = "Más",
            IconGlyph = "\uE712",
            Width = 60,
            MinimumSize = new Size(60, AppTheme.Metrics.RibbonButtonHeight),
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


