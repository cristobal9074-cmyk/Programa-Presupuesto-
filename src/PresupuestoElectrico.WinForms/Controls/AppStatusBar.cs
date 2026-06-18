using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppStatusBar : UserControl
{
    private readonly TableLayoutPanel _layout;
    private readonly SmoothPanel _statusCapsule;
    private readonly SmoothPanel _budgetCapsule;
    private readonly SmoothPanel _notificationCapsule;
    private readonly SmoothPanel _systemCapsule;

    private readonly Label _statusLabel;
    private readonly StatusPill _budgetStatusPill;
    private readonly Label _budgetLabel;
    private readonly Label _connectivityLabel;
    private readonly Label _versionLabel;

    public event EventHandler? AlertsClicked;
    public event EventHandler? BudgetStatusClicked;

    public AppStatusBar()
    {
        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(AppTheme.SpaceSm)
        };
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _statusCapsule = CreateStatusCapsule();
        _budgetCapsule = CreateBudgetCapsule();
        _notificationCapsule = CreateNotificationCapsule();
        _systemCapsule = CreateSystemCapsule();

        _layout.Controls.Add(_statusCapsule, 0, 0);
        _layout.Controls.Add(_budgetCapsule, 1, 0);
        _layout.Controls.Add(_notificationCapsule, 2, 0);
        _layout.Controls.Add(_systemCapsule, 3, 0);

        Controls.Add(_layout);
        BackColor = AppTheme.Panel;
    }

    private SmoothPanel CreateStatusCapsule()
    {
        var capsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(3, 0, 6, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSm, 0, AppTheme.SpaceMd, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Blue);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Listo · Proyecto · Moneda"
        };

        layout.Controls.Add(_statusLabel, 0, 0);
        capsule.Controls.Add(layout);

        return capsule;
    }

    private SmoothPanel CreateBudgetCapsule()
    {
        var capsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            MinimumSize = new Size(96, 0),
            Margin = AppTheme.Pad(0, 1, AppTheme.SpaceSm, 1),
            BackColor = AppTheme.Panel
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _budgetStatusPill = new StatusPill
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(96, 0),
            Margin = AppTheme.Pad(0, 1, AppTheme.SpaceSm, 1),
            BackColor = AppTheme.Panel
        };
        _budgetStatusPill.SetStatus("Borrador");
        _budgetStatusPill.Click += (_, _) => BudgetStatusClicked?.Invoke(this, EventArgs.Empty);

        _budgetLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Total 0,000 UF · guardado"
        };

        layout.Controls.Add(_budgetStatusPill, 0, 0);
        layout.Controls.Add(_budgetLabel, 1, 0);
        capsule.Controls.Add(layout);

        return capsule;
    }

    private SmoothPanel CreateNotificationCapsule()
    {
        var capsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(3, 0, 6, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSm, 0, AppTheme.SpaceSm, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Blue);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var bell = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(24, 0),
            Text = "",
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.Blue,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleCenter
        };

        var btnAlerts = new Button
        {
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            Text = "Alertas 0",
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(0, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        btnAlerts.FlatAppearance.BorderSize = 0;
        btnAlerts.FlatAppearance.MouseOverBackColor = AppTheme.LightBlue;
        btnAlerts.Click += (_, _) => AlertsClicked?.Invoke(this, EventArgs.Empty);

        layout.Controls.Add(bell, 0, 0);
        layout.Controls.Add(btnAlerts, 1, 0);
        capsule.Controls.Add(layout);

        return capsule;
    }

    private SmoothPanel CreateSystemCapsule()
    {
        var capsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            MinimumSize = new Size(148, 0),
            Margin = AppTheme.Pad(3, 0, 0, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSm, 0, AppTheme.SpaceMd, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        _connectivityLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomRight,
            AutoEllipsis = true,
            Text = "Sin conexión"
        };

        _versionLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.TopRight,
            AutoEllipsis = true,
            Text = "v1.0.0"
        };

        layout.Controls.Add(_connectivityLabel, 0, 0);
        layout.Controls.Add(_versionLabel, 0, 1);
        capsule.Controls.Add(layout);

        return capsule;
    }

    public void UpdateStatus(string state, string detail = "", Color? dotColor = null)
    {
        string project = "Proyecto"; // This would need to be passed from MainForm
        _statusLabel.Text = string.IsNullOrWhiteSpace(detail)
            ? $"{state} · {project}"
            : $"{state} · {detail} · {project}";

        if (dotColor.HasValue)
            _statusLabel.ForeColor = dotColor.Value;
    }

    public void UpdateStatusText(string text)
    {
        _statusLabel.Text = text;
    }

    public void UpdateStatusColor(Color color)
    {
        _statusLabel.ForeColor = color;
    }

    public void UpdateAutoSaveStatus(string text, Color backgroundColor, Color dotColor, Color textColor, bool animatePulse = false)
    {
        // This would need a reference to the AnimatedStatusPill or a similar component
        // For now, we'll just log this
        System.Diagnostics.Debug.WriteLine($"[PE] StatusBar: AutoSaveStatus updated: {text}");
    }

    public void UpdateBudgetStatus(string status)
    {
        _budgetStatusPill.SetStatus(status);
    }

    public void UpdateBudgetLabel(string label)
    {
        _budgetLabel.Text = label;
    }

    public void UpdateConnectivity(string status, Color color)
    {
        _connectivityLabel.Text = status;
        _connectivityLabel.ForeColor = color;
    }

    public void UpdateVersion(string version)
    {
        _versionLabel.Text = version;
    }

    public void UpdateAlerts(int count)
    {
        var btn = _notificationCapsule.Controls[1] as Button;
        if (btn == null) return;

        btn.Text = count == 0 ? "Alertas" : $"Alertas {count}";
        btn.ForeColor = count == 0 ? AppTheme.Blue : Color.White;
        btn.BackColor = count == 0 ? AppTheme.Panel : AppTheme.SidebarHover;
    }

    private static void DrawStatusCapsule(Control c, Graphics g, Color fill, Color border)
    {
        if (c.Width <= 3 || c.Height <= 3) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 15);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(Color.FromArgb(170, border), 1F);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }
}
