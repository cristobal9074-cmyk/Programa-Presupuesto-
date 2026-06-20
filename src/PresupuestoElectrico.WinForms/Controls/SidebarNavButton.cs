using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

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
