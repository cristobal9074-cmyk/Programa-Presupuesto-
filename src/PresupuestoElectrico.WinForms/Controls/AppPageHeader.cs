using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed record AppBreadcrumbSegment(string Text, string PageKey, bool IsCurrent);

public sealed class AppPageHeader : UserControl
{
    public event EventHandler<string>? NavigationRequested;
    public event EventHandler? SaveVersionRequested;

    private FlowLayoutPanel? _breadcrumbFlow;
    private Label? _titleLabel;
    private Panel? _statusBadge;
    private Label? _statusLabel;
    private Panel? _versionBadge;
    private Label? _versionLabel;
    private readonly ToolTip _tip = new();

    public AppPageHeader()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Panel;
        Height = AppTheme.Metrics.PageHeaderHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.PageHeaderHeight);
        BuildLayout();
    }

    public void Update(string pageTitle, IReadOnlyList<AppBreadcrumbSegment> segments, string projectContextText)
    {
        if (_titleLabel != null && !_titleLabel.IsDisposed)
            _titleLabel.Text = pageTitle;
        RebuildBreadcrumb(segments);
        RebuildContextualActions();
    }

    public void UpdateStatus(string status, Color bgColor, Color textColor)
    {
        if (_statusBadge == null || _statusLabel == null || _statusBadge.IsDisposed) return;
        _statusLabel.Text = status;
        _statusBadge.BackColor = bgColor;
        _statusLabel.ForeColor = textColor;
    }

    public void UpdateVersion(string version, Color bgColor, Color textColor)
    {
        if (_versionBadge == null || _versionLabel == null || _versionBadge.IsDisposed) return;
        _versionLabel.Text = version;
        _versionBadge.BackColor = bgColor;
        _versionLabel.ForeColor = textColor;
    }

    private void BuildLayout()
    {
        SuspendLayout();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(20, 0, 20, 0),
            Margin = Padding.Empty,
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        root.Controls.Add(BuildTitleArea(), 0, 0);
        root.Controls.Add(BuildRightArea(), 3, 0);

        Controls.Add(root);
        Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.Qubi.ContextBorder });

        ResumeLayout(true);
    }

    private Control BuildTitleArea()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = Padding.Empty,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        _breadcrumbFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = AppTheme.Panel,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        _titleLabel = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.Qubi.PageTitle,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.Panel,
            Margin = Padding.Empty
        };

        panel.Controls.Add(_breadcrumbFlow, 0, 0);
        panel.Controls.Add(_titleLabel, 0, 1);
        return panel;
    }

    private Control BuildRightArea()
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.Panel,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };

        // Guardar versión button
        var saveBtn = BuildPillButton("Guardar versión", AppTheme.Qubi.Blue, AppTheme.OnPrimary, () => SaveVersionRequested?.Invoke(this, EventArgs.Empty));
        _tip.SetToolTip(saveBtn, "Guardar nueva versión del presupuesto");
        flow.Controls.Add(saveBtn);

        // Version badge
        _versionBadge = BuildBadge("V05", AppTheme.Qubi.InfoBg, AppTheme.Qubi.InfoText);
        _versionLabel = _versionBadge.Controls[0] as Label ?? new Label();
        flow.Controls.Add(_versionBadge);

        // Status badge
        _statusBadge = BuildBadge("En revisión", AppTheme.Qubi.WarningBg, AppTheme.Qubi.WarningText);
        _statusLabel = _statusBadge.Controls[0] as Label ?? new Label();
        flow.Controls.Add(_statusBadge);

        return flow;
    }

    private Panel BuildBadge(string text, Color bg, Color fg)
    {
        var panel = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Height = 22,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 9, 6, 0),
            Padding = Padding.Empty
        };

        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = fg,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(8, 3, 8, 3),
            Margin = Padding.Empty
        };

        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            using var path = AppTheme.RoundedRect(r, 4);
            using var fill = new SolidBrush(bg);
            e.Graphics.FillPath(fill, path);
        };

        panel.Controls.Add(label);
        return panel;
    }

    private Control BuildPillButton(string text, Color bg, Color fg, Action onClick)
    {
        var btn = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Height = 24,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 8, 6, 0),
            Padding = Padding.Empty
        };

        bool hov = false;
        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
            using var path = AppTheme.RoundedRect(r, 5);
            using var fill = new SolidBrush(hov ? AppTheme.Qubi.BlueHover : bg);
            e.Graphics.FillPath(fill, path);
        };

        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = fg,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(10, 4, 10, 4),
            Margin = Padding.Empty,
            Cursor = Cursors.Hand
        };

        btn.MouseEnter += (_, _) => { hov = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        label.MouseEnter += (_, _) => { hov = true; btn.Invalidate(); };
        label.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };

        btn.Click += (_, _) => onClick();
        label.Click += (_, _) => onClick();
        btn.Controls.Add(label);
        return btn;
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
                LinkColor = seg.IsCurrent ? AppTheme.Qubi.MutedText : AppTheme.Qubi.Blue,
                ActiveLinkColor = AppTheme.Qubi.BlueHover,
                VisitedLinkColor = seg.IsCurrent ? AppTheme.Qubi.MutedText : AppTheme.Qubi.Blue,
                DisabledLinkColor = AppTheme.Qubi.MutedText,
                Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                BackColor = AppTheme.Panel,
                Margin = new Padding(0, 0, 4, 0),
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
                    Text = "/",
                    AutoSize = true,
                    ForeColor = AppTheme.Qubi.MutedText,
                    Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                    BackColor = AppTheme.Panel,
                    Margin = new Padding(0, 0, 4, 0)
                });
            }
        }

        _breadcrumbFlow.ResumeLayout(true);
    }

    private void RebuildContextualActions()
    {
    }
}
