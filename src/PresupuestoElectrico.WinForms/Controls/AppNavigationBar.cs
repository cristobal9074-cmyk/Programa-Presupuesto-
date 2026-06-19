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
        _activePage = page ?? "";
        foreach (var kv in _tabs)
            kv.Value.Invalidate(true);
    }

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
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));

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
        AddTab(tabs, "Proyecto",   "", "Proyecto",      100);
        AddTab(tabs, "Itemizado",  "", "Itemizado",     108);
        AddTab(tabs, "Cubicación", "", "Cubicacion",    120);
        AddTab(tabs, "Precios",    "", "Buscador",      96);
        AddTab(tabs, "Revisión",   "", "RevisionFinal", 100);
        AddTab(tabs, "Exportar",   "", "Exportar",      100);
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
        flow.Controls.Add(MakeChip("Total venta", "—", AppTheme.Blue, out _setTotal));
        flow.Controls.Add(MakeStatusChip("Guardado", "—", AppTheme.Green, out _setSaveState));
        return flow;
    }

    private Control BuildActions()
    {
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 1, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        _alertBadge = new Label
        {
            Width = AppTheme.Scale(36, this), Height = AppTheme.Metrics.RibbonButtonHeight, Text = "0", Visible = false,
            BackColor = AppTheme.State.Error.Border, ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(4, 0, 0, 0)
        };
        _alertBadge.Click += (_, _) => AlertsClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(_alertBadge, "Alertas activas del presupuesto. Haz clic para revisar.");

        actions.Controls.Add(_alertBadge);
        actions.Controls.Add(MakeRibbonButton("Configuración y preferencias",    () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Buscar / ir a (Ctrl+K)",          () => SearchRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonSeparator());
        actions.Controls.Add(MakeRibbonButton("Exportar (Excel / PDF / Word)",   () => ExportRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Recalcular presupuesto",          () => RecalculateRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonSeparator());
        actions.Controls.Add(MakeRibbonButton("Proyectos recientes",             () => RecentProjectsRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Abrir proyecto",                  () => OpenProjectRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Nuevo proyecto",                  () => NewProjectRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Rehacer (Ctrl+Y)",                () => RedoRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonButton("Deshacer (Ctrl+Z)",               () => UndoRequested?.Invoke(this, EventArgs.Empty)));
        actions.Controls.Add(MakeRibbonPrimary("Guardar",                        () => SaveRequested?.Invoke(this, EventArgs.Empty)));
        return actions;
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

    private Control MakeRibbonButton(string tip, Action onClick)
    {
        bool hover = false;
        string g = RibbonGlyph(tip);
        int ribbonH = AppTheme.Metrics.RibbonButtonHeight;
        var b = new SmoothPanel
        {
            Width = AppTheme.Scale(32, this), Height = ribbonH,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 2, 0, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Md);
            if (hover) { using var f = new SolidBrush(AppTheme.State.Info.Background); e.Graphics.FillPath(f, path); }
            TextRenderer.DrawText(e.Graphics, g, AppTheme.Fonts.Icon(10F, FontStyle.Regular), rect, AppTheme.Surfaces.RibbonIcon, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        b.Click += (_, _) => onClick();
        b.MouseEnter += (_, _) => { hover = true;  b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
        _tip.SetToolTip(b, tip);
        return b;
    }

    private Control MakeRibbonPrimary(string text, Action onClick)
    {
        bool hover = false;
        int ribbonH = AppTheme.Metrics.RibbonButtonHeight;
        int width = AppTheme.Controls.PreferredButtonWidth(text, AppTheme.Fonts.Micro(FontStyle.Bold), minWidth: 80, maxWidth: 120, horizontalPadding: 12, iconGlyph: "x", dpiOwner: this);
        var b = new SmoothPanel
        {
            Width = width, Height = ribbonH,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 2, 2, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Md);
            using var f = new SolidBrush(hover ? AppTheme.Blue : AppTheme.Navy);
            e.Graphics.FillPath(f, path);
            TextRenderer.DrawText(e.Graphics, RibbonGlyph("guardar"), AppTheme.Fonts.Icon(10F, FontStyle.Regular), new Rectangle(8, 0, 16, b.Height), AppTheme.OnPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, text, AppTheme.Fonts.Micro(FontStyle.Bold), new Rectangle(24, 0, b.Width - 28, b.Height), AppTheme.OnPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        b.Click += (_, _) => onClick();
        b.MouseEnter += (_, _) => { hover = true;  b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
        _tip.SetToolTip(b, "Guardar proyecto (Ctrl+S)");
        return b;
    }

    private static Control MakeRibbonSeparator()
    {
        var s = new Panel { Width = 7, Height = AppTheme.Metrics.RibbonButtonHeight, BackColor = Color.Transparent, Margin = AppTheme.Pad(2, 2, 0, 0) };
        s.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Surfaces.RibbonSeparator);
            int x = s.Width / 2;
            e.Graphics.DrawLine(pen, x, 6, x, s.Height - 6);
        };
        return s;
    }

    private static string RibbonGlyph(string tip)
    {
        string t = (tip ?? "").ToLowerInvariant();
        if (t.StartsWith("config"))      return "";
        if (t.StartsWith("buscar"))      return "";
        if (t.StartsWith("exportar"))    return "";
        if (t.StartsWith("recalcular"))  return "";
        if (t.StartsWith("proyectos"))   return "";
        if (t.StartsWith("abrir"))       return "";
        if (t.StartsWith("nuevo"))       return "";
        if (t.StartsWith("rehacer"))     return "";
        if (t.StartsWith("deshacer"))    return "";
        if (t.StartsWith("guardar"))     return "";
        return "";
    }
}
