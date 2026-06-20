using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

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
            BackColor = AppTheme.SidebarDark,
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
                AppTheme.SidebarHover,
                AppTheme.SidebarActive,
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
