using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public class SmoothPanel : Panel
{
    public SmoothPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = false;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        UpdateStyles();
    }
}


public sealed class SidebarNavButton : Panel
{
    private static readonly Font TitleFontRegular = AppTheme.Fonts.Body(FontStyle.Regular);
    private static readonly Font TitleFontBold = AppTheme.Fonts.Body(FontStyle.Bold);
    private readonly Label accent;
    private readonly Label iconLabel;
    private readonly Label titleLabel;
    private readonly string page;
    private readonly Action<string> onClick;
    private readonly EventHandler clickHandler;
    private readonly EventHandler hoverEnterHandler;
    private readonly EventHandler hoverLeaveHandler;
    private readonly Color normalBack;
    private readonly Color hoverBack;
    private readonly Color activeBack;
    private readonly Color normalText;
    private readonly Color activeText;
    private readonly Color activeAccent;
    private bool isActive;
    private bool eventsAttached;

    public SidebarNavButton(
        string title,
        string iconGlyph,
        string page,
        Color normalBack,
        Color hoverBack,
        Color activeBack,
        Color normalText,
        Color activeText,
        Color activeAccent,
        Action<string> onClick)
    {
        this.page = page;
        this.onClick = onClick;
        this.normalBack = normalBack;
        this.hoverBack = hoverBack;
        this.activeBack = activeBack;
        this.normalText = normalText;
        this.activeText = activeText;
        this.activeAccent = activeAccent;

        clickHandler = HandleClick;
        hoverEnterHandler = HandleMouseEnter;
        hoverLeaveHandler = HandleMouseLeave;

        Dock = DockStyle.Top;
        Height = AppTheme.Metrics.SidebarButtonHeight;
        BackColor = normalBack;
        Cursor = Cursors.Hand;
        Margin = AppTheme.Pad(0);
        Padding = AppTheme.Pad(0);

        accent = new Label
        {
            Dock = DockStyle.Left,
            Width = 5,
            BackColor = normalBack
        };

        iconLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = AppTheme.Metrics.SidebarCompactWidth - 3,
            Text = iconGlyph,
            Font = AppTheme.Fonts.Icon(13.5F, FontStyle.Regular),
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };

        titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = TitleFontBold,
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Padding = AppTheme.Pad(0, 0, 6, 0)
        };

        Controls.Add(titleLabel);
        Controls.Add(iconLabel);
        Controls.Add(accent);

        AttachEventHandlers();
        SetActive(false);
    }

    private void HandleClick(object? sender, EventArgs e)
    {
        if (!IsDisposed)
            onClick(page);
    }

    private void HandleMouseEnter(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed)
            BackColor = hoverBack;
    }

    private void HandleMouseLeave(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed)
            BackColor = normalBack;
    }

    private void AttachEventHandlers()
    {
        if (eventsAttached)
            return;

        Click += clickHandler;
        accent.Click += clickHandler;
        iconLabel.Click += clickHandler;
        titleLabel.Click += clickHandler;

        MouseEnter += hoverEnterHandler;
        iconLabel.MouseEnter += hoverEnterHandler;
        titleLabel.MouseEnter += hoverEnterHandler;
        accent.MouseEnter += hoverEnterHandler;

        MouseLeave += hoverLeaveHandler;
        iconLabel.MouseLeave += hoverLeaveHandler;
        titleLabel.MouseLeave += hoverLeaveHandler;
        accent.MouseLeave += hoverLeaveHandler;

        eventsAttached = true;
    }

    private void DetachEventHandlers()
    {
        if (!eventsAttached)
            return;

        Click -= clickHandler;
        accent.Click -= clickHandler;
        iconLabel.Click -= clickHandler;
        titleLabel.Click -= clickHandler;

        MouseEnter -= hoverEnterHandler;
        iconLabel.MouseEnter -= hoverEnterHandler;
        titleLabel.MouseEnter -= hoverEnterHandler;
        accent.MouseEnter -= hoverEnterHandler;

        MouseLeave -= hoverLeaveHandler;
        iconLabel.MouseLeave -= hoverLeaveHandler;
        titleLabel.MouseLeave -= hoverLeaveHandler;
        accent.MouseLeave -= hoverLeaveHandler;

        eventsAttached = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DetachEventHandlers();

        base.Dispose(disposing);
    }

    public void SetActive(bool active)
    {
        isActive = active;
        BackColor = active ? activeBack : normalBack;
        accent.BackColor = active ? activeAccent : normalBack;
        iconLabel.ForeColor = active ? activeAccent : normalText;
        titleLabel.ForeColor = active ? activeText : normalText;
        titleLabel.Font = active ? TitleFontBold : TitleFontRegular;
    }

    public void SetCompactMode(bool compact)
    {
        titleLabel.Visible = !compact;
        iconLabel.Width = compact ? AppTheme.Metrics.SidebarCompactWidth - 3 : 48;
        accent.Width = compact ? 3 : 5;
        Height = compact ? AppTheme.Metrics.SidebarButtonHeight : 54;
        Padding = AppTheme.Pad(0);
        Invalidate(true);
    }
}

public sealed class SidebarSubNavButton : Panel
{
    private static readonly Font TitleFontRegular = AppTheme.Fonts.BodySmall(FontStyle.Regular);
    private static readonly Font TitleFontBold = AppTheme.Fonts.BodySmall(FontStyle.Bold);
    private readonly Label accent;
    private readonly Label iconLabel;
    private readonly Label titleLabel;
    private readonly string page;
    private readonly Action<string> onClick;
    private readonly EventHandler clickHandler;
    private readonly EventHandler hoverEnterHandler;
    private readonly EventHandler hoverLeaveHandler;
    private readonly Color normalBack;
    private readonly Color hoverBack;
    private readonly Color activeBack;
    private readonly Color normalText;
    private readonly Color activeText;
    private readonly Color accentColor;
    private bool isActive;
    private bool eventsAttached;

    public SidebarSubNavButton(
        string title,
        string iconGlyph,
        string page,
        Color normalBack,
        Color hoverBack,
        Color activeBack,
        Color normalText,
        Color activeText,
        Color accentColor,
        Action<string> onClick)
    {
        this.page = page;
        this.onClick = onClick;
        this.normalBack = normalBack;
        this.hoverBack = hoverBack;
        this.activeBack = activeBack;
        this.normalText = normalText;
        this.activeText = activeText;
        this.accentColor = accentColor;

        clickHandler = HandleClick;
        hoverEnterHandler = HandleMouseEnter;
        hoverLeaveHandler = HandleMouseLeave;

        Dock = DockStyle.Top;
        Height = 38;
        BackColor = normalBack;
        Cursor = Cursors.Hand;
        Margin = AppTheme.Pad(0);
        Padding = AppTheme.Pad(0);

        accent = new Label
        {
            Dock = DockStyle.Left,
            Width = 4,
            BackColor = normalBack
        };

        iconLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = 42,
            Text = iconGlyph,
            Font = AppTheme.Fonts.Icon(10.2F, FontStyle.Regular),
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };

        titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = TitleFontRegular,
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Padding = AppTheme.Pad(2, 0, 8, 0),
            AutoEllipsis = true
        };

        Controls.Add(titleLabel);
        Controls.Add(iconLabel);
        Controls.Add(accent);

        AttachEventHandlers();
        SetActive(false);
    }

    private void HandleClick(object? sender, EventArgs e)
    {
        if (!IsDisposed)
            onClick(page);
    }

    private void HandleMouseEnter(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed)
            BackColor = hoverBack;
    }

    private void HandleMouseLeave(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed)
            BackColor = normalBack;
    }

    private void AttachEventHandlers()
    {
        if (eventsAttached)
            return;

        Click += clickHandler;
        accent.Click += clickHandler;
        iconLabel.Click += clickHandler;
        titleLabel.Click += clickHandler;

        MouseEnter += hoverEnterHandler;
        iconLabel.MouseEnter += hoverEnterHandler;
        titleLabel.MouseEnter += hoverEnterHandler;
        accent.MouseEnter += hoverEnterHandler;

        MouseLeave += hoverLeaveHandler;
        iconLabel.MouseLeave += hoverLeaveHandler;
        titleLabel.MouseLeave += hoverLeaveHandler;
        accent.MouseLeave += hoverLeaveHandler;

        eventsAttached = true;
    }

    private void DetachEventHandlers()
    {
        if (!eventsAttached)
            return;

        Click -= clickHandler;
        accent.Click -= clickHandler;
        iconLabel.Click -= clickHandler;
        titleLabel.Click -= clickHandler;

        MouseEnter -= hoverEnterHandler;
        iconLabel.MouseEnter -= hoverEnterHandler;
        titleLabel.MouseEnter -= hoverEnterHandler;
        accent.MouseEnter -= hoverEnterHandler;

        MouseLeave -= hoverLeaveHandler;
        iconLabel.MouseLeave -= hoverLeaveHandler;
        titleLabel.MouseLeave -= hoverLeaveHandler;
        accent.MouseLeave -= hoverLeaveHandler;

        eventsAttached = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DetachEventHandlers();

        base.Dispose(disposing);
    }

    public void SetActive(bool active)
    {
        isActive = active;
        BackColor = active ? activeBack : normalBack;
        accent.BackColor = active ? accentColor : normalBack;
        iconLabel.ForeColor = active ? accentColor : normalText;
        titleLabel.ForeColor = active ? activeText : normalText;
        titleLabel.Font = active ? TitleFontBold : TitleFontRegular;
    }

    public void SetCompactMode(bool compact)
    {
        titleLabel.Visible = !compact;
        iconLabel.Width = compact ? 48 : 42;
        accent.Width = compact ? 3 : 4;
        Invalidate(true);
    }
}

public sealed class SidebarModuleGroup : SmoothPanel
{
    private const int HeaderHeight = 48;
    private const int ItemHeight = 38;
    private const int AnimationIntervalMs = 15;
    private const int AnimationStepPx = 18;

    private readonly SmoothPanel header;
    private readonly SmoothPanel body;
    private readonly Label titleLabel;
    private readonly Label iconLabel;
    private readonly Label chevronLabel;
    private readonly Action<SidebarModuleGroup> onToggle;
    private readonly EventHandler clickHeaderHandler;
    private readonly EventHandler hoverEnterHandler;
    private readonly EventHandler hoverLeaveHandler;
    private readonly Color normalBack;
    private readonly Color hoverBack;
    private readonly Color activeBack;
    private readonly Color normalText;
    private readonly Color activeText;
    private readonly Color accentColor;
    private readonly List<string> pages = new();
    private readonly Dictionary<string, SidebarSubNavButton> buttons = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer expandTimer = new() { Interval = AnimationIntervalMs };
    private int targetBodyHeight;
    private bool isActive;
    private bool eventsAttached;

    public string GroupKey { get; }

    public SidebarModuleGroup(
        string title,
        string iconGlyph,
        IEnumerable<(string Title, string Icon, string Page)> items,
        Color normalBack,
        Color hoverBack,
        Color activeBack,
        Color normalText,
        Color activeText,
        Color accentColor,
        Action<string> onNavigate,
        Action<SidebarModuleGroup> onToggle)
    {
        GroupKey = title;
        this.onToggle = onToggle;
        this.normalBack = normalBack;
        this.hoverBack = hoverBack;
        this.activeBack = activeBack;
        this.normalText = normalText;
        this.activeText = activeText;
        this.accentColor = accentColor;

        clickHeaderHandler = HandleHeaderClick;
        hoverEnterHandler = HandleHeaderMouseEnter;
        hoverLeaveHandler = HandleHeaderMouseLeave;
        expandTimer.Tick += HandleExpandTimerTick;

        Dock = DockStyle.Top;
        Height = HeaderHeight;
        BackColor = normalBack;
        Margin = AppTheme.Pad(0);
        Padding = AppTheme.Pad(0);

        body = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = 0,
            Visible = false,
            BackColor = Color.FromArgb(22, 22, 39),
            Padding = AppTheme.Pad(0, 2, 0, 6)
        };

        var itemList = items.ToList();
        pages.AddRange(itemList.Select(i => i.Page));

        foreach (var item in itemList.AsEnumerable().Reverse())
        {
            var btn = new SidebarSubNavButton(
                item.Title,
                item.Icon,
                item.Page,
                body.BackColor,
                Color.FromArgb(31, 31, 53),
                Color.FromArgb(18, 54, 96),
                normalText,
                activeText,
                accentColor,
                onNavigate);
            body.Controls.Add(btn);
            buttons[item.Page] = btn;
        }

        header = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = HeaderHeight,
            BackColor = normalBack,
            Cursor = Cursors.Hand,
            Padding = AppTheme.Pad(0)
        };

        var accent = new Panel
        {
            Dock = DockStyle.Left,
            Width = 4,
            BackColor = normalBack
        };

        iconLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = 46,
            Text = iconGlyph,
            Font = AppTheme.Fonts.Icon(12.5F),
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };

        chevronLabel = new Label
        {
            Dock = DockStyle.Right,
            Width = 34,
            Text = ">",
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };

        titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = AppTheme.ToDisplaySentenceCase(title),
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            ForeColor = normalText,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            AutoEllipsis = true
        };

        header.Controls.Add(titleLabel);
        header.Controls.Add(chevronLabel);
        header.Controls.Add(iconLabel);
        header.Controls.Add(accent);

        Controls.Add(body);
        Controls.Add(header);

        AttachEventHandlers();
        SetExpanded(false);
        SetActivePage("");
    }

    private void HandleHeaderClick(object? sender, EventArgs e)
    {
        if (!IsDisposed)
            onToggle(this);
    }

    private void HandleHeaderMouseEnter(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed && !header.IsDisposed)
            header.BackColor = hoverBack;
    }

    private void HandleHeaderMouseLeave(object? sender, EventArgs e)
    {
        if (!isActive && !IsDisposed && !header.IsDisposed)
            header.BackColor = normalBack;
    }

    private void AttachEventHandlers()
    {
        if (eventsAttached)
            return;

        header.Click += clickHeaderHandler;
        iconLabel.Click += clickHeaderHandler;
        titleLabel.Click += clickHeaderHandler;
        chevronLabel.Click += clickHeaderHandler;

        header.MouseEnter += hoverEnterHandler;
        iconLabel.MouseEnter += hoverEnterHandler;
        titleLabel.MouseEnter += hoverEnterHandler;
        chevronLabel.MouseEnter += hoverEnterHandler;

        header.MouseLeave += hoverLeaveHandler;
        iconLabel.MouseLeave += hoverLeaveHandler;
        titleLabel.MouseLeave += hoverLeaveHandler;
        chevronLabel.MouseLeave += hoverLeaveHandler;

        eventsAttached = true;
    }

    private void DetachEventHandlers()
    {
        if (!eventsAttached)
            return;

        header.Click -= clickHeaderHandler;
        iconLabel.Click -= clickHeaderHandler;
        titleLabel.Click -= clickHeaderHandler;
        chevronLabel.Click -= clickHeaderHandler;

        header.MouseEnter -= hoverEnterHandler;
        iconLabel.MouseEnter -= hoverEnterHandler;
        titleLabel.MouseEnter -= hoverEnterHandler;
        chevronLabel.MouseEnter -= hoverEnterHandler;

        header.MouseLeave -= hoverLeaveHandler;
        iconLabel.MouseLeave -= hoverLeaveHandler;
        titleLabel.MouseLeave -= hoverLeaveHandler;
        chevronLabel.MouseLeave -= hoverLeaveHandler;

        eventsAttached = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DetachEventHandlers();
            expandTimer.Stop();
            expandTimer.Tick -= HandleExpandTimerTick;
            expandTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    public bool IsExpanded { get; private set; }

    public bool ContainsPage(string page) => pages.Any(p => string.Equals(p, page, StringComparison.OrdinalIgnoreCase));

    public void SetExpanded(bool expanded) => SetExpanded(expanded, animate: true);

    public void SetExpanded(bool expanded, bool animate)
    {
        IsExpanded = expanded;
        targetBodyHeight = expanded ? (buttons.Count * ItemHeight + 8) : 0;
        chevronLabel.Text = expanded ? "v" : ">";

        if (!animate || !IsHandleCreated || IsDisposed)
        {
            expandTimer.Stop();
            body.Visible = expanded;
            body.Height = targetBodyHeight;
            Height = HeaderHeight + body.Height;
            Parent?.PerformLayout();
            return;
        }

        if (expanded)
            body.Visible = true;

        expandTimer.Stop();
        expandTimer.Start();
    }

    private void HandleExpandTimerTick(object? sender, EventArgs e)
    {
        if (IsDisposed || body.IsDisposed)
        {
            expandTimer.Stop();
            return;
        }

        int current = body.Height;
        if (current == targetBodyHeight)
        {
            expandTimer.Stop();
            body.Visible = targetBodyHeight > 0;
            Height = HeaderHeight + body.Height;
            Parent?.PerformLayout();
            return;
        }

        int direction = targetBodyHeight > current ? 1 : -1;
        int next = current + (AnimationStepPx * direction);
        if ((direction > 0 && next > targetBodyHeight) || (direction < 0 && next < targetBodyHeight))
            next = targetBodyHeight;

        body.Height = Math.Max(0, next);
        Height = HeaderHeight + body.Height;
        body.Visible = body.Height > 0 || IsExpanded;
        Parent?.PerformLayout();
        Invalidate();
    }

    public void SetActivePage(string page)
    {
        isActive = ContainsPage(page);
        header.BackColor = isActive ? activeBack : normalBack;
        titleLabel.ForeColor = isActive ? activeText : normalText;
        iconLabel.ForeColor = isActive ? accentColor : normalText;
        chevronLabel.ForeColor = isActive ? activeText : normalText;

        foreach (var kv in buttons)
            kv.Value.SetActive(string.Equals(kv.Key, page, StringComparison.OrdinalIgnoreCase));
    }

    public void SetCompactMode(bool compact)
    {
        titleLabel.Visible = !compact;
        chevronLabel.Visible = !compact;
        iconLabel.Width = compact ? 48 : 46;

        foreach (var btn in buttons.Values)
            btn.SetCompactMode(compact);

        if (compact)
        {
            body.Visible = false;
            body.Height = 0;
            Height = HeaderHeight;
        }
        else
        {
            SetExpanded(IsExpanded, animate: false);
        }

        Invalidate(true);
    }
}

public sealed class ModernActionButton : Button
{
    private Color normalBack;
    private Color hoverBack;
    private Color pressedBack;
    private Color normalBorder;
    private Color hoverBorder;
    private Color normalText;
    private bool isHover;
    private bool isPressed;

    // Hist. Fluent: radio de control estándar (más sobrio que el 9px anterior).
    public int CornerRadius { get; set; } = 6;
    public bool Ghost { get; set; }

    // Glifo Segoe MDL2 Assets (p.ej. ""). Cuando está presente se dibuja
    // a la izquierda del texto con la fuente de iconos del sistema.
    public string IconGlyph { get; set; } = "";

    public ModernActionButton()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Font = AppTheme.Fonts.Body(FontStyle.Bold);
        Height = AppTheme.Metrics.ButtonHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight);
    }

    public void Configure(Color back, Color fore, Color border, Color hover, Color hoverBorderColor, Color pressed, bool ghost)
    {
        normalBack = back;
        hoverBack = hover;
        pressedBack = pressed;
        normalBorder = border;
        hoverBorder = hoverBorderColor;
        normalText = fore;
        Ghost = ghost;
        BackColor = back;
        ForeColor = fore;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        isHover = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        isHover = false;
        isPressed = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        isPressed = true;
        base.OnMouseDown(mevent);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        isPressed = false;
        base.OnMouseUp(mevent);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        pevent.Graphics.Clear(Parent?.BackColor ?? AppTheme.Bg);

        Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill = isPressed ? pressedBack : isHover ? hoverBack : normalBack;
        Color border = isHover ? hoverBorder : normalBorder;

        using GraphicsPath path = RoundedRect(rect, CornerRadius);
        using SolidBrush brush = new SolidBrush(fill);
        using Pen pen = new Pen(border, Ghost ? 1.4F : 1F);

        pevent.Graphics.FillPath(brush, path);
        pevent.Graphics.DrawPath(pen, path);

        if (!string.IsNullOrEmpty(IconGlyph))
        {
            const int IconW = 22;
            const int IconPad = 7;
            using var iconFont = new Font(AppTheme.Fonts.IconFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);
            var iconRect = new Rectangle(IconPad, 0, IconW, Height - 1);
            var textRect = new Rectangle(IconPad + IconW + 2, 0, Width - IconPad - IconW - 6, Height - 1);
            TextRenderer.DrawText(pevent.Graphics, IconGlyph, iconFont, iconRect, normalText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(pevent.Graphics, Text, Font, textRect, normalText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        else
        {
            TextRenderer.DrawText(
                pevent.Graphics,
                Text,
                Font,
                rect,
                normalText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}



public sealed class MaterialTextBox : TextBox
{
    // Hist. Fluent: colores derivados del tema activo para soportar light/dark.
    private readonly Color underlineNormal = AppTheme.Border;
    private readonly Color underlineFocus = AppTheme.Blue;
    private readonly Color underlineError = AppTheme.Red;
    private bool hasErrorState;

    public MaterialTextBox()
    {
        BorderStyle = BorderStyle.None;
        BackColor = AppTheme.Panel;
        ForeColor = AppTheme.TextDark;
        Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body(FontStyle.Regular));
        Height = 36;
        MinimumSize = new Size(0, 36);
        Margin = AppTheme.Pad(2, 4, 2, 6);
        PlaceholderText = "Escribe aquí...";
    }

    public bool HasErrorState
    {
        get => hasErrorState;
        set
        {
            hasErrorState = value;
            DrawUnderline();
        }
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (!Multiline && Height < 36) Height = 36;

        // Hist. STARTUP FIX:
        // En algunos controles creados durante el arranque, BeginInvoke puede ejecutarse
        // antes de que exista el identificador de ventana. Dibujar directo es suficiente
        // y evita el error de inicio de WinForms.
        DrawUnderline();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        DrawUnderline();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        DrawUnderline();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        DrawUnderline();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        DrawUnderline();
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        const int WM_PAINT = 0x000F;
        const int WM_NCPAINT = 0x0085;
        const int WM_SETFOCUS = 0x0007;
        const int WM_KILLFOCUS = 0x0008;
        const int WM_SIZE = 0x0005;

        if (m.Msg == WM_PAINT || m.Msg == WM_NCPAINT || m.Msg == WM_SETFOCUS || m.Msg == WM_KILLFOCUS || m.Msg == WM_SIZE)
            DrawUnderline();
    }

    private void DrawUnderline()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0 || IsDisposed) return;

        try
        {
            using Graphics g = CreateGraphics();
            int y = Height - 2;
            Color line = hasErrorState ? underlineError : Focused ? underlineFocus : underlineNormal;
            int thickness = Focused || hasErrorState ? 2 : 1;

            using var clearPen = new Pen(BackColor, 3);
            g.DrawLine(clearPen, 0, y, Width, y);

            using var pen = new Pen(line, thickness);
            g.DrawLine(pen, 0, y, Width, y);
        }
        catch
        {
            // El input sigue funcionando aunque Windows esté repintando el control.
        }
    }
}


public sealed class SearchBox : UserControl
{
    private readonly TextBox input;
    private readonly Label clearButton;
    private readonly System.Windows.Forms.Timer animationTimer;
    private float placeholderProgress = 0F;
    private bool hoveringClear = false;
    private string placeholder = "Buscar...";

    public SearchBox()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Height = 42;
        MinimumSize = new Size(180, 42);
        BackColor = AppTheme.Panel;
        Padding = AppTheme.Pad(40, 10, 36, 7);
        TabStop = true;

        input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body(FontStyle.Regular)),
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            PlaceholderText = "",
            Margin = AppTheme.Pad(0)
        };

        clearButton = new Label
        {
            Dock = DockStyle.Right,
            Width = 28,
            Text = "\uE711",
            Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Icon(8.5F, FontStyle.Regular)),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Visible = false,
            BackColor = Color.Transparent
        };

        clearButton.MouseEnter += HandleClearMouseEnter;
        clearButton.MouseLeave += HandleClearMouseLeave;
        clearButton.Click += HandleClearClick;

        input.TextChanged += HandleInputTextChanged;
        input.GotFocus += HandleInputFocusChanged;
        input.LostFocus += HandleInputFocusChanged;

        animationTimer = new System.Windows.Forms.Timer { Interval = 15 };
        animationTimer.Tick += HandleAnimationTimerTick;

        Controls.Add(input);
        Controls.Add(clearButton);
    }

    private void HandleClearMouseEnter(object? sender, EventArgs e)
    {
        hoveringClear = true;
        clearButton.ForeColor = Color.FromArgb(190, 48, 48);
        Invalidate();
    }

    private void HandleClearMouseLeave(object? sender, EventArgs e)
    {
        hoveringClear = false;
        clearButton.ForeColor = Color.FromArgb(120, 132, 150);
        Invalidate();
    }

    private void HandleClearClick(object? sender, EventArgs e)
    {
        Text = "";
        input.Focus();
    }

    private void HandleInputTextChanged(object? sender, EventArgs e)
    {
        if (!string.Equals(base.Text, input.Text, StringComparison.Ordinal))
            base.Text = input.Text;

        clearButton.Visible = input.TextLength > 0;
        StartPlaceholderAnimation();
        Invalidate();
    }

    private void HandleInputFocusChanged(object? sender, EventArgs e)
    {
        StartPlaceholderAnimation();
        Invalidate();
    }

    private void HandleAnimationTimerTick(object? sender, EventArgs e)
    {
        float target = input.Focused || input.TextLength > 0 ? 1F : 0F;
        float delta = target > placeholderProgress ? 0.18F : -0.18F;
        placeholderProgress = Math.Max(0F, Math.Min(1F, placeholderProgress + delta));

        if (Math.Abs(placeholderProgress - target) < 0.02F)
        {
            placeholderProgress = target;
            animationTimer.Stop();
        }

        Invalidate();
    }

    public string PlaceholderText
    {
        get => placeholder;
        set
        {
            placeholder = string.IsNullOrWhiteSpace(value) ? "Buscar..." : value;
            Invalidate();
        }
    }

    [AllowNull]
    public override string Text
    {
        get => input.Text;
        set
        {
            input.Text = value ?? "";
            base.Text = input.Text;
            clearButton.Visible = input.TextLength > 0;
            StartPlaceholderAnimation();
            Invalidate();
        }
    }

    public int TextLength => input.TextLength;

    public void SelectAllText()
    {
        input.SelectAll();
    }

    public new bool Focus()
    {
        return input.Focus();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clearButton.MouseEnter -= HandleClearMouseEnter;
            clearButton.MouseLeave -= HandleClearMouseLeave;
            clearButton.Click -= HandleClearClick;

            input.TextChanged -= HandleInputTextChanged;
            input.GotFocus -= HandleInputFocusChanged;
            input.LostFocus -= HandleInputFocusChanged;

            animationTimer.Stop();
            animationTimer.Tick -= HandleAnimationTimerTick;
            animationTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        input.Focus();
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        input.Focus();
        StartPlaceholderAnimation();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
        bool active = input.Focused || input.TextLength > 0;
        Color border = input.Focused ? Color.FromArgb(0, 120, 212) : Color.FromArgb(205, 215, 228);
        Color fill = AppTheme.Panel;

        using (GraphicsPath path = RoundedRect(rect, 12))
        using (SolidBrush brush = new SolidBrush(fill))
        using (Pen pen = new Pen(border, input.Focused ? 1.8F : 1F))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }

        DrawSearchIcon(e.Graphics, input.Focused ? Color.FromArgb(0, 120, 212) : Color.FromArgb(120, 132, 150));

        if (input.TextLength == 0)
        {
            int normalY = 12;
            int floatingY = 3;
            int y = (int)(normalY - ((normalY - floatingY) * placeholderProgress));
            float fontSize = 9.2F - (1.5F * placeholderProgress);
            Color color = input.Focused ? Color.FromArgb(0, 120, 212) : Color.FromArgb(140, 150, 165);

            using var font = AppTheme.Fonts.Segoe(fontSize, FontStyle.Regular);
            using var brush = new SolidBrush(color);
            e.Graphics.DrawString(placeholder, font, brush, 40, y);
        }

        if (clearButton.Visible && hoveringClear)
        {
            Rectangle clearRect = new Rectangle(Width - 31, 7, 22, 22);
            using var brush = new SolidBrush(Color.FromArgb(255, 238, 238));
            e.Graphics.FillEllipse(brush, clearRect);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    private void StartPlaceholderAnimation()
    {
        animationTimer.Start();
    }

    private void DrawSearchIcon(Graphics g, Color color)
    {
        using var pen = new Pen(color, 1.8F);
        pen.StartCap = LineCap.Round;
        pen.EndCap = LineCap.Round;

        Rectangle circle = new Rectangle(17, 13, 13, 13);
        g.DrawEllipse(pen, circle);
        g.DrawLine(pen, 28, 24, 33, 29);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

public sealed class StatusPill : Label
{
    private Color fill;
    private Color border;
    private Color textColor;

    public int CornerRadius { get; set; } = 13;

    public StatusPill()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        AutoSize = false;
        Height = 24;
        Width = 128;
        Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        TextAlign = ContentAlignment.MiddleCenter;
        Cursor = Cursors.Hand;
        BackColor = AppTheme.Panel;
        fill = AppTheme.WarningSoft;
        border = AppTheme.Amber;
        textColor = AppTheme.WarningFg;
    }

    public void SetStatus(string status)
    {
        string normalized = NormalizeStatus(status);
        Text = normalized;

        switch (RemoveAccents(normalized).ToUpperInvariant())
        {
            case "OK":
            case "DISPONIBLE":
            case "APROBADO":
            case "ADJUDICADO":
                fill = AppTheme.SuccessSoft;
                border = AppTheme.Green;
                textColor = AppTheme.Green;
                break;

            case "BLOQUEADO":
            case "RECHAZADO":
            case "PERDIDO":
            case "ANULADO":
                fill = AppTheme.ErrorSoft;
                border = AppTheme.Red;
                textColor = AppTheme.Red;
                break;

            case "ENVIADO":
                fill = AppTheme.InfoSoft;
                border = AppTheme.Blue;
                textColor = AppTheme.Blue;
                break;

            case "REVISAR":
            case "EN REVISION":
                fill = AppTheme.WarningSoft;
                border = AppTheme.Amber;
                textColor = AppTheme.WarningFg;
                break;

            case "PENDIENTE":
                fill = AppTheme.DisabledSurface;
                border = AppTheme.Border;
                textColor = AppTheme.Muted;
                break;

            default:
                fill = AppTheme.PanelSoft;
                border = AppTheme.Border;
                textColor = AppTheme.Muted;
                break;
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(0, 1, Width - 1, Height - 3);
        using GraphicsPath path = RoundedRect(rect, CornerRadius);
        using SolidBrush brush = new SolidBrush(fill);
        using Pen pen = new Pen(border, 1.1F);

        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static string NormalizeStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Borrador";

        string clean = status.Trim();
        string key = RemoveAccents(clean).ToUpperInvariant();

        if (key.Contains("BLOQUE")) return "Bloqueado";
        if (key.Contains("PEND")) return "Pendiente";
        if (key == "OK" || key.Contains("DISPON")) return key == "OK" ? "OK" : "Disponible";
        if (key.Contains("RECHAZ")) return "Rechazado";
        if (key.Contains("APROB")) return "Aprobado";
        if (key.Contains("ENVIA")) return "Enviado";
        if (key.Contains("REVISION") || key.Contains("REVIS")) return "En revisión";
        return "Borrador";
    }

    private static string StatusIcon(string status)
    {
        string key = RemoveAccents(status).ToUpperInvariant();
        if (key is "OK" or "APROBADO" or "ADJUDICADO" or "DISPONIBLE") return "✓";
        if (key is "BLOQUEADO" or "RECHAZADO" or "PERDIDO" or "ANULADO") return "✕";
        if (key.Contains("REVIS")) return "⚠";
        if (key.Contains("ENVIA")) return "↗";
        if (key.Contains("PEND")) return "○";
        return "•";
    }

    private static string RemoveAccents(string text)
    {
        string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(System.Text.NormalizationForm.FormC);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

public sealed class AnimatedStatusPill : Control
{
    private readonly System.Windows.Forms.Timer pulseTimer;
    private Color fill = Color.FromArgb(240, 244, 248);
    private Color border = Color.FromArgb(160, 174, 192);
    private Color textColor = Color.FromArgb(71, 85, 105);
    private float pulse;
    private bool animate;

    public int CornerRadius { get; set; } = 13;

    public AnimatedStatusPill()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        AutoSize = false;
        Height = 26;
        MinimumSize = new Size(118, 26);
        Font = AppTheme.Fonts.Table(FontStyle.Bold);
        BackColor = AppTheme.Panel;
        Text = "Preparado";

        pulseTimer = new System.Windows.Forms.Timer { Interval = 42 };
        pulseTimer.Tick += HandlePulseTimerTick;
    }

    private void HandlePulseTimerTick(object? sender, EventArgs e)
    {
        pulse += 0.10F;
        if (pulse > MathF.PI * 2F) pulse = 0F;
        Invalidate();
    }

    public void SetState(string text, Color fillColor, Color borderColor, Color foregroundColor, bool animatePulse = false)
    {
        Text = string.IsNullOrWhiteSpace(text) ? "Preparado" : text.Trim();
        fill = fillColor;
        border = borderColor;
        textColor = foregroundColor;
        animate = animatePulse;

        if (animate)
        {
            if (!pulseTimer.Enabled) pulseTimer.Start();
        }
        else
        {
            pulseTimer.Stop();
            pulse = 0F;
        }

        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            pulseTimer.Stop();
            pulseTimer.Tick -= HandlePulseTimerTick;
            pulseTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(1, 2, Math.Max(1, Width - 3), Math.Max(1, Height - 5));

        if (animate)
        {
            int alpha = 28 + (int)(20 * ((MathF.Sin(pulse) + 1F) / 2F));
            Rectangle glowRect = new Rectangle(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2);
            using var glowPath = RoundedRect(glowRect, CornerRadius + 2);
            using var glowPen = new Pen(Color.FromArgb(alpha, border), 2F);
            e.Graphics.DrawPath(glowPen, glowPath);
        }

        using var path = RoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, 1.1F);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

public sealed class LoadingSkeletonPanel : Control
{
    private readonly System.Windows.Forms.Timer timer;
    private float phase;
    private string caption = "Preparando módulo";

    public LoadingSkeletonPanel()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        Font = AppTheme.Fonts.Body(FontStyle.Bold);

        timer = new System.Windows.Forms.Timer { Interval = 45 };
        timer.Tick += HandleSkeletonTimerTick;
        timer.Start();
    }

    private void HandleSkeletonTimerTick(object? sender, EventArgs e)
    {
        phase += 0.08F;
        if (phase > MathF.PI * 2F) phase = 0F;
        Invalidate();
    }

    public string Caption
    {
        get => caption;
        set
        {
            caption = string.IsNullOrWhiteSpace(value) ? "Preparando módulo" : value.Trim();
            Invalidate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Tick -= HandleSkeletonTimerTick;
            timer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(AppTheme.Bg);

        int alpha = 28 + (int)(26 * ((MathF.Sin(phase) + 1F) / 2F));
        Color fill = Color.FromArgb(alpha, AppTheme.Blue);
        Color line = Color.FromArgb(Math.Min(80, alpha + 24), AppTheme.Border);

        using var titleBrush = new SolidBrush(AppTheme.Muted);
        TextRenderer.DrawText(
            e.Graphics,
            Caption,
            AppTheme.Fonts.Body(FontStyle.Bold),
            new Rectangle(AppTheme.SpaceLG, AppTheme.SpaceMD, Math.Max(1, Width - AppTheme.SpaceXL), 28),
            AppTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int top = AppTheme.SpaceLG + 28;
        int cardGap = AppTheme.SpaceMD;
        int cardWidth = Math.Max(170, (Width - AppTheme.SpaceXL * 2 - cardGap * 3) / 4);
        int cardHeight = 94;

        for (int i = 0; i < 4; i++)
        {
            int x = AppTheme.SpaceXL + i * (cardWidth + cardGap);
            DrawSkeletonCard(e.Graphics, new Rectangle(x, top, cardWidth, cardHeight), fill, line);
        }

        int chartTop = top + cardHeight + AppTheme.SpaceLG;
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL, chartTop, Math.Max(1, Width - AppTheme.SpaceXL * 2), 190), fill, line);
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL, chartTop + 210, Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), 170), fill, line);
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL * 2 + Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), chartTop + 210, Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), 170), fill, line);
    }

    private static void DrawSkeletonCard(Graphics g, Rectangle rect, Color fill, Color line)
    {
        using var path = RoundedRect(rect, AppTheme.Radius.Lg);
        using var brush = new SolidBrush(AppTheme.Panel);
        using var pen = new Pen(AppTheme.BorderSoft, 1F);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);

        using var shimmer = new SolidBrush(fill);
        using var linePen = new Pen(line, 6F) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        int left = rect.Left + AppTheme.SpaceMD;
        int right = rect.Right - AppTheme.SpaceMD;
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD, right - rect.Width / 4, rect.Top + AppTheme.SpaceMD);
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD + 26, right, rect.Top + AppTheme.SpaceMD + 26);
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD + 52, right - rect.Width / 3, rect.Top + AppTheme.SpaceMD + 52);
        g.FillEllipse(shimmer, rect.Right - 34, rect.Bottom - 34, 18, 18);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

public sealed class PageTransitionOverlay : Control
{
    private readonly System.Windows.Forms.Timer timer;
    private readonly Bitmap? snapshot;
    private readonly DateTime startedAt;
    private readonly int durationMs;
    private int alpha = 255;

    public event EventHandler? FadeCompleted;

    public PageTransitionOverlay(Bitmap? oldSnapshot, int durationMilliseconds = 120)
    {
        snapshot = oldSnapshot;
        durationMs = Math.Max(60, durationMilliseconds);
        startedAt = DateTime.UtcNow;

        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Dock = DockStyle.Fill;
        BackColor = Color.Transparent;
        Enabled = false;
        Cursor = Cursors.Default;

        timer = new System.Windows.Forms.Timer { Interval = 15 };
        timer.Tick += HandleTick;
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (!timer.Enabled)
            timer.Start();
    }

    private void HandleTick(object? sender, EventArgs e)
    {
        double progress = (DateTime.UtcNow - startedAt).TotalMilliseconds / durationMs;
        if (progress >= 1D)
        {
            alpha = 0;
            timer.Stop();
            FadeCompleted?.Invoke(this, EventArgs.Empty);
            return;
        }

        double eased = 1D - Math.Pow(1D - progress, 2D);
        alpha = Math.Max(0, Math.Min(255, 255 - (int)(255 * eased)));
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // Intencionalmente vacío: permite que la página nueva quede visible debajo.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 1 || Height <= 1 || alpha <= 0) return;

        e.Graphics.SmoothingMode = SmoothingMode.None;
        e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;

        if (snapshot != null && snapshot.Width > 1 && snapshot.Height > 1)
        {
            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix
            {
                Matrix33 = alpha / 255F
            };
            attributes.SetColorMatrix(matrix, System.Drawing.Imaging.ColorMatrixFlag.Default, System.Drawing.Imaging.ColorAdjustType.Bitmap);
            e.Graphics.DrawImage(
                snapshot,
                new Rectangle(0, 0, Width, Height),
                0,
                0,
                snapshot.Width,
                snapshot.Height,
                GraphicsUnit.Pixel,
                attributes);
        }
        else
        {
            using var brush = new SolidBrush(Color.FromArgb(alpha, AppTheme.Bg));
            e.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Tick -= HandleTick;
            timer.Dispose();
            snapshot?.Dispose();
        }

        base.Dispose(disposing);
    }
}
