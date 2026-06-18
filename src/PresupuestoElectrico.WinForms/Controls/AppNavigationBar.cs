using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppNavKpiEditArgs : EventArgs
{
    public string Field { get; }
    public string Title { get; }
    public Control Anchor { get; }

    public AppNavKpiEditArgs(string field, string title, Control anchor)
    {
        Field = field;
        Title = title;
        Anchor = anchor;
    }
}

public sealed class AppNavigationBar : UserControl
{
    // Eventos → MainForm reacciona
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
    public event EventHandler<AppNavKpiEditArgs>? KpiEditRequested;

    // Estado interno
    private string _activePage = "";
    private readonly Dictionary<string, SmoothPanel> _tabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Label> _badgeDots = new(StringComparer.OrdinalIgnoreCase);
    private Label? _alertBadge;
    private TableLayoutPanel? _root;

    // Callbacks de actualización de chips (actualizan texto sin reconstruir)
    private Action<string>? _setVenta, _setCosto, _setMargen;
    private Action<string>? _setEstado, _setUf, _setGg, _setUtilidad, _setVersion;

    private readonly ToolTip _tip = new();

    public AppNavigationBar()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Panel;
        BuildBar();
    }

    // ── API pública ──────────────────────────────────────────────────────────

    public void SetActivePage(string page)
    {
        _activePage = page ?? "";
        foreach (var kv in _tabs)
            kv.Value.Invalidate(true);
    }

    public void UpdateKpis(decimal venta, decimal costo, decimal margen)
    {
        string Uf(decimal v) => v.ToString("#,0", CultureInfo.CurrentCulture) + " UF";
        _setVenta?.Invoke(Uf(venta));
        _setCosto?.Invoke(Uf(costo));
        _setMargen?.Invoke(margen.ToString("0.#", CultureInfo.CurrentCulture) + "%");
    }

    public void UpdateProjectParams(string status, decimal valorUf, decimal gg, decimal utilidad, string versionLabel)
    {
        _setEstado?.Invoke(status);
        _setUf?.Invoke(valorUf > 0 ? valorUf.ToString("#,0", CultureInfo.CurrentCulture) : "Configurar");
        _setGg?.Invoke(gg.ToString("0.#", CultureInfo.CurrentCulture) + "%");
        _setUtilidad?.Invoke(utilidad.ToString("0.#", CultureInfo.CurrentCulture) + "%");
        _setVersion?.Invoke(versionLabel);
    }

    public void UpdateAlertBadge(int count, string text)
    {
        if (_alertBadge == null || _alertBadge.IsDisposed) return;
        _alertBadge.Visible = count > 0;
        _alertBadge.Text = text;
        _alertBadge.BackColor = count > 0 ? AppTheme.Red : AppTheme.Green;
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
        if (_root == null) return;
        _root.Controls.Add(bar, 0, 2);
    }

    // ── Construcción ─────────────────────────────────────────────────────────

    private void BuildBar()
    {
        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(20, 10, 16, 8),
            Margin = AppTheme.Pad(0)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 296));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 432));
        _root.Controls.Add(top, 0, 0);
        top.Controls.Add(BuildBrand(), 0, 0);
        top.Controls.Add(BuildProjectStrip(), 1, 0);
        top.Controls.Add(BuildActions(), 2, 0);

        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(20, 9, 20, 7),
            Margin = AppTheme.Pad(0)
        };
        tabs.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, tabs.Width, 0);
            e.Graphics.DrawLine(pen, 0, tabs.Height - 1, tabs.Width, tabs.Height - 1);
        };
        AddTab(tabs, "Proyecto",   "", "Proyecto",      116);
        AddTab(tabs, "Itemizado",  "", "Itemizado",     126);
        AddTab(tabs, "Cubicación", "", "Cubicacion",    144);
        AddTab(tabs, "Precios",    "", "Buscador",      112);
        AddTab(tabs, "Revisión",   "", "RevisionFinal", 116);
        AddTab(tabs, "Exportar",   "", "Exportar",      116);
        _root.Controls.Add(tabs, 0, 1);

        Controls.Add(_root);
    }

    private Control BuildBrand()
    {
        var brand = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        var logoBox = new Panel { Dock = DockStyle.Left, Width = 50, BackColor = Color.Transparent };
        logoBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 3, 40, 40);
            using var path = AppTheme.RoundedRect(rect, 13);
            using var brush = new LinearGradientBrush(rect, Color.FromArgb(15, 111, 214), Color.FromArgb(11, 36, 66), 135F);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, "PE", AppTheme.Fonts.Body(FontStyle.Bold), rect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        var title = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        title.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        title.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        title.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Presupuesto Eléctrico PRO",
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        }, 0, 0);
        title.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Software profesional de presupuestos",
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        }, 0, 1);
        brand.Controls.Add(title);
        brand.Controls.Add(logoBox);
        return brand;
    }

    private Control BuildProjectStrip()
    {
        var strip = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 251, 255),
            Padding = AppTheme.Pad(8, 4, 8, 4),
            Margin = AppTheme.Pad(4, 0, 10, 0)
        };
        strip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, strip.Width - 1, strip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 14);
            using var fill = new SolidBrush(strip.BackColor);
            using var border = new Pen(Color.FromArgb(216, 226, 239));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        flow.Controls.Add(MakeChip("Total venta",   "—",          AppTheme.Blue,                null,                                                    out _setVenta));
        flow.Controls.Add(MakeChip("Costo directo", "—",          Color.FromArgb(30, 41, 59),   null,                                                    out _setCosto));
        flow.Controls.Add(MakeChip("Margen",        "—",          AppTheme.Green,               null,                                                    out _setMargen));
        flow.Controls.Add(MakeStripDivider());
        flow.Controls.Add(MakeChip("Estado",        "—",          AppTheme.Green,               c => KpiEditRequested?.Invoke(this, new AppNavKpiEditArgs("Estado",   "Estado",             c)), out _setEstado));
        flow.Controls.Add(MakeChip("Valor UF",      "Configurar", Color.FromArgb(30, 41, 59),   c => KpiEditRequested?.Invoke(this, new AppNavKpiEditArgs("ValorUf",  "Valor UF (CLP)",     c)), out _setUf));
        flow.Controls.Add(MakeChip("GG %",          "0%",         Color.FromArgb(30, 41, 59),   c => KpiEditRequested?.Invoke(this, new AppNavKpiEditArgs("GG",       "Gastos generales %", c)), out _setGg));
        flow.Controls.Add(MakeChip("Utilidad %",    "0%",         Color.FromArgb(30, 41, 59),   c => KpiEditRequested?.Invoke(this, new AppNavKpiEditArgs("Utilidad", "Utilidad %",         c)), out _setUtilidad));
        flow.Controls.Add(MakeStripDivider());
        flow.Controls.Add(MakeChip("Versión",       "Única",      AppTheme.Navy,                null,                                                    out _setVersion));

        strip.Controls.Add(flow);
        return strip;
    }

    private Control BuildActions()
    {
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 3, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        _alertBadge = new Label
        {
            Width = 42, Height = 34, Text = "0", Visible = false,
            BackColor = AppTheme.Red, ForeColor = Color.White,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        _alertBadge.Click += (_, _) => AlertsClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(_alertBadge, "Alertas activas del presupuesto. Haz clic para revisar.");

        // Flujo derecha→izquierda: el primero queda más a la derecha.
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
            Width = width, Height = 38,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 6, 0),
            Padding = AppTheme.Pad(8, 0, 8, 0),
            Cursor = Cursors.Hand,
            Tag = page
        };
        tab.Paint += (_, e) => PaintTab(tab, e.Graphics);

        var iconLabel = new Label
        {
            Dock = DockStyle.Left, Width = 22, Text = icon,
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = AppTheme.Fonts.Icon(12F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent, Cursor = Cursors.Hand
        };
        var titleLabel = new Label
        {
            Dock = DockStyle.Fill, Text = title,
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true, BackColor = Color.Transparent,
            Cursor = Cursors.Hand, UseMnemonic = false
        };

        void ClickTab(object? _, EventArgs __) => NavigationRequested?.Invoke(this, page);
        tab.Click += ClickTab;
        iconLabel.Click += ClickTab;
        titleLabel.Click += ClickTab;
        tab.MouseEnter += (_, _) => { if (!IsActive(page)) { tab.BackColor = AppTheme.InfoSoft; tab.Invalidate(); } };
        tab.MouseLeave += (_, _) => { if (!IsActive(page)) { tab.BackColor = AppTheme.Panel;    tab.Invalidate(); } };

        var badgeDot = new Label
        {
            AutoSize = false, Width = 8, Height = 8,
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
                badgeDot.Location = new Point(tab.Width - 10, 6);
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
        using var path = AppTheme.RoundedRect(rect, 12);
        using var fillBrush = new SolidBrush(fill);
        graphics.FillPath(fillBrush, path);
        if (active)
        {
            using var border = new Pen(AppTheme.Blue);
            graphics.DrawPath(border, path);
            using var underline = new SolidBrush(AppTheme.Blue);
            graphics.FillRectangle(underline, 10, tab.Height - 3, tab.Width - 20, 3);
        }
        foreach (Control child in tab.Controls)
            child.ForeColor = active ? AppTheme.Blue : AppTheme.TextDark;
    }

    // Chip con valor actualizable sin reconstruir el panel.
    private Control MakeChip(string label, string initialValue, Color valueColor, Action<Control>? onClick, out Action<string> updateValue)
    {
        var labelFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Caption(FontStyle.Bold);
        bool clickable = onClick != null;
        int textW = Math.Max(TextRenderer.MeasureText(label, labelFont).Width, TextRenderer.MeasureText(initialValue, valueFont).Width);
        int w = Math.Max(58, textW + (clickable ? 26 : 16));
        bool hover = false;
        string[] val = { initialValue };

        var chip = new SmoothPanel
        {
            Width = w, Height = 44,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 1, 5, 1),
            Cursor = clickable ? Cursors.Hand : Cursors.Default
        };
        chip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            Color bg = !clickable ? Color.FromArgb(243, 247, 252) : (hover ? AppTheme.InfoSoft : Color.White);
            using var fill = new SolidBrush(bg);
            using var border = new Pen(clickable ? Color.FromArgb(206, 219, 236) : Color.FromArgb(224, 232, 243));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, label,  labelFont, new Rectangle(8, 5,  chip.Width - 14,                    13), Color.FromArgb(110, 124, 145), TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, val[0], valueFont, new Rectangle(8, 20, chip.Width - (clickable ? 22 : 14), 18), valueColor,                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (clickable)
                TextRenderer.DrawText(e.Graphics, "", AppTheme.Fonts.Icon(7F, FontStyle.Regular), new Rectangle(chip.Width - 16, 0, 13, chip.Height), Color.FromArgb(150, 162, 180), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        if (clickable)
        {
            chip.Click += (_, _) => onClick!(chip);
            chip.MouseEnter += (_, _) => { hover = true;  chip.Invalidate(); };
            chip.MouseLeave += (_, _) => { hover = false; chip.Invalidate(); };
        }

        updateValue = v =>
        {
            if (chip.IsDisposed) return;
            int newW = Math.Max(58, Math.Max(TextRenderer.MeasureText(label, labelFont).Width, TextRenderer.MeasureText(v, valueFont).Width) + (clickable ? 26 : 16));
            val[0] = v;
            chip.Width = newW;
            chip.Invalidate();
        };
        return chip;
    }

    private static Control MakeStripDivider()
    {
        var d = new Panel { Width = 9, Height = 44, BackColor = Color.Transparent, Margin = AppTheme.Pad(2, 0, 2, 0) };
        d.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(214, 224, 238));
            int x = d.Width / 2;
            e.Graphics.DrawLine(pen, x, 8, x, d.Height - 8);
        };
        return d;
    }

    private Control MakeRibbonButton(string tip, Action onClick)
    {
        bool hover = false;
        string g = RibbonGlyph(tip);
        var b = new SmoothPanel
        {
            Width = 36, Height = 34,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 3, 0, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            if (hover) { using var f = new SolidBrush(AppTheme.InfoSoft); e.Graphics.FillPath(f, path); }
            TextRenderer.DrawText(e.Graphics, g, AppTheme.Fonts.Icon(11F, FontStyle.Regular), rect, Color.FromArgb(40, 52, 70), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
        var b = new SmoothPanel
        {
            Width = 96, Height = 34,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 3, 4, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            using var f = new SolidBrush(hover ? AppTheme.Blue : AppTheme.Navy);
            e.Graphics.FillPath(f, path);
            TextRenderer.DrawText(e.Graphics, RibbonGlyph("guardar"), AppTheme.Fonts.Icon(11F, FontStyle.Regular),    new Rectangle(10, 0,  18,             b.Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, text,                   AppTheme.Fonts.Caption(FontStyle.Bold),          new Rectangle(30, 0,  b.Width - 34,   b.Height), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        b.Click += (_, _) => onClick();
        b.MouseEnter += (_, _) => { hover = true;  b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
        _tip.SetToolTip(b, "Guardar proyecto (Ctrl+S)");
        return b;
    }

    private static Control MakeRibbonSeparator()
    {
        var s = new Panel { Width = 9, Height = 34, BackColor = Color.Transparent, Margin = AppTheme.Pad(3, 3, 0, 0) };
        s.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(210, 221, 236));
            int x = s.Width / 2;
            e.Graphics.DrawLine(pen, x, 7, x, s.Height - 7);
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
