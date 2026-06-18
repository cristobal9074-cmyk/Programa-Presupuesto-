using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed record AppBreadcrumbSegment(string Text, string PageKey, bool IsCurrent);

public sealed class AppPageHeader : UserControl
{
    // Eventos → MainForm reacciona
    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? EditProjectRequested;
    public event EventHandler? SearchRequested;
    public event EventHandler<FlowLayoutPanel>? BuildContextualActionsRequested;

    // Referencias internas actualizables
    private FlowLayoutPanel? _breadcrumbFlow;
    private Label? _titleLabel;
    private Label? _projectBox;
    private FlowLayoutPanel? _contextualFlow;

    public AppPageHeader()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Panel;
        BuildLayout();
    }

    // ── API pública ──────────────────────────────────────────────────────────

    public void Update(string pageTitle, IReadOnlyList<AppBreadcrumbSegment> segments, string projectContextText)
    {
        if (_titleLabel != null && !_titleLabel.IsDisposed)
            _titleLabel.Text = pageTitle;

        if (_projectBox != null && !_projectBox.IsDisposed)
            _projectBox.Text = projectContextText;

        RebuildBreadcrumb(segments);
        RebuildContextualActions();
    }

    // ── Construcción ─────────────────────────────────────────────────────────

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 6, AppTheme.SpaceMD, 6),
            BackColor = AppTheme.Panel
        };
        ShellLayoutPolicy.ConfigureHeaderColumns(layout);

        layout.Controls.Add(BuildTitlePanel(), 0, 0);
        layout.Controls.Add(BuildProjectBox(), 1, 0);

        _contextualFlow = new ToolbarBuilder().CreateFlow(FlowDirection.LeftToRight);
        _contextualFlow.Padding = AppTheme.Pad(0, 8, 0, 6);
        _contextualFlow.Margin = AppTheme.Pad(0);
        layout.Controls.Add(_contextualFlow, 2, 0);

        layout.Controls.Add(BuildGlobalActions(), 3, 0);

        Controls.Add(layout);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.Border });
    }

    private Control BuildTitlePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _breadcrumbFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0),
            Margin = AppTheme.Pad(0)
        };

        _titleLabel = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.Panel
        };

        panel.Controls.Add(_breadcrumbFlow, 0, 0);
        panel.Controls.Add(_titleLabel, 0, 1);
        return panel;
    }

    private Label BuildProjectBox()
    {
        _projectBox = new Label
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(220, 0),
            Text = "",
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 0, AppTheme.SpaceSM, 0),
            Margin = AppTheme.Pad(AppTheme.SpaceSM, 4, AppTheme.SpaceMD, 4),
            Cursor = Cursors.Hand
        };
        _projectBox.Paint += (_, e) => DrawBorder(_projectBox, e.Graphics);
        _projectBox.Click += (_, _) => EditProjectRequested?.Invoke(this, EventArgs.Empty);
        return _projectBox;
    }

    private Control BuildGlobalActions()
    {
        var flow = new ToolbarBuilder().CreateFlow(FlowDirection.RightToLeft);
        flow.MinimumSize = new Size(178, 0);
        flow.Padding = AppTheme.Pad(0, 8, 0, 6);
        flow.Margin = AppTheme.Pad(0);
        var btn = MakeButton("Ctrl+K", 78, () => SearchRequested?.Invoke(this, EventArgs.Empty), primary: false);
        flow.Controls.Add(btn);
        return flow;
    }

    private void RebuildBreadcrumb(IReadOnlyList<AppBreadcrumbSegment> segments)
    {
        if (_breadcrumbFlow == null || _breadcrumbFlow.IsDisposed) return;
        _breadcrumbFlow.SuspendLayout();
        _breadcrumbFlow.Controls.Clear();

        for (int i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            var link = new LinkLabel
            {
                Text = seg.Text,
                AutoSize = true,
                LinkColor = seg.IsCurrent ? AppTheme.Muted : AppTheme.Blue,
                ActiveLinkColor = AppTheme.Navy,
                VisitedLinkColor = seg.IsCurrent ? AppTheme.Muted : AppTheme.Blue,
                DisabledLinkColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0, 0, 3, 0),
                LinkBehavior = LinkBehavior.HoverUnderline,
                Cursor = seg.IsCurrent ? Cursors.Default : Cursors.Hand,
                Enabled = !seg.IsCurrent
            };
            string target = seg.PageKey;
            link.LinkClicked += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(target) && !seg.IsCurrent)
                    NavigationRequested?.Invoke(this, target);
            };
            _breadcrumbFlow.Controls.Add(link);

            if (i < segments.Count - 1)
            {
                _breadcrumbFlow.Controls.Add(new Label
                {
                    Text = ">",
                    AutoSize = true,
                    ForeColor = AppTheme.Muted,
                    Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                    BackColor = AppTheme.Panel,
                    Margin = AppTheme.Pad(0, 0, 3, 0)
                });
            }
        }

        _breadcrumbFlow.ResumeLayout(true);
    }

    private void RebuildContextualActions()
    {
        if (_contextualFlow == null || _contextualFlow.IsDisposed) return;
        _contextualFlow.Controls.Clear();
        BuildContextualActionsRequested?.Invoke(this, _contextualFlow);
    }

    private Button MakeButton(string text, int width, Action onClick, bool primary)
    {
        var btn = new ModernActionButton
        {
            Text = text,
            Width = width,
            Height = AppTheme.Metrics.ButtonHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight),
            Margin = AppTheme.Pad(3, 3, 3, 3),
            CornerRadius = AppTheme.Radius.Sm,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            AutoEllipsis = true
        };
        bool hover = false;
        Color bg = primary ? AppTheme.Navy : AppTheme.Panel;
        Color fg = primary ? Color.White : AppTheme.Navy;
        Color hoverBg = primary ? AppTheme.Blue : Color.FromArgb(239, 246, 255);
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.BackColor = bg;
        btn.ForeColor = fg;
        btn.FlatAppearance.BorderColor = primary ? AppTheme.Navy : AppTheme.Border;
        btn.Click += (_, _) => onClick();
        btn.MouseEnter += (_, _) => { hover = true; btn.BackColor = hoverBg; };
        btn.MouseLeave += (_, _) => { hover = false; btn.BackColor = bg; };
        return btn;
    }

    private static void DrawBorder(Control c, Graphics g)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
        using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Sm);
        using var pen = new Pen(AppTheme.Border);
        g.DrawPath(pen, path);
    }
}
