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
    private readonly SmoothPanel _systemCapsule;

    private Label _statusLabel = null!;
    private StatusPill _budgetStatusPill = null!;
    private Label _connectivityLabel = null!;
    private Label _versionLabel = null!;
    private string _connectivityStatus = "Sin conexión";

    public event EventHandler? AlertsClicked;
    public event EventHandler? BudgetStatusClicked;

    public AppStatusBar()
    {
        Dock = DockStyle.Bottom;
        Height = AppTheme.Metrics.StatusBarHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.StatusBarHeight);

        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(4, 2, 4, 2)
        };
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

        _statusCapsule = CreateStatusCapsule();
        _budgetCapsule = CreateBudgetCapsule();
        _systemCapsule = CreateSystemCapsule();

        _layout.Controls.Add(_statusCapsule, 0, 0);
        _layout.Controls.Add(_budgetCapsule, 1, 0);
        _layout.Controls.Add(_systemCapsule, 2, 0);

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
            Padding = AppTheme.Pad(6, 0, 12, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Blue);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Listo"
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
            Margin = AppTheme.Pad(0, 0, 4, 0),
            Padding = AppTheme.Pad(4, 0, 4, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        _budgetStatusPill = new StatusPill
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(96, 0),
            Margin = AppTheme.Pad(0),
            BackColor = AppTheme.Panel
        };
        _budgetStatusPill.SetStatus("Borrador");
        _budgetStatusPill.Click += (_, _) => BudgetStatusClicked?.Invoke(this, EventArgs.Empty);
        capsule.Controls.Add(_budgetStatusPill);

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
            Padding = AppTheme.Pad(6, 0, 12, 0)
        };
        capsule.Paint += (_, e) => DrawStatusCapsule(capsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _connectivityLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
            Text = "Sin conexión"
        };

        _versionLabel = new Label
        {
            Visible = false
        };

        layout.Controls.Add(_connectivityLabel, 0, 0);
        capsule.Controls.Add(layout);

        return capsule;
    }

    public void UpdateConnectivity(string status, Color color)
    {
        _connectivityStatus = status;
        _connectivityLabel.Text = string.IsNullOrWhiteSpace(_versionLabel.Text)
            ? status
            : $"{status} · {_versionLabel.Text}";
        _connectivityLabel.ForeColor = color;
    }

    public void UpdateVersion(string version)
    {
        _versionLabel.Text = version;
        _connectivityLabel.Text = string.IsNullOrWhiteSpace(version)
            ? _connectivityStatus
            : $"{_connectivityStatus} · {version}";
    }

    public void UpdateAlerts(int count)
    {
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
        _statusLabel.Text = text;
        _statusLabel.ForeColor = textColor;
    }

    public void UpdateBudgetStatus(string status)
    {
        _budgetStatusPill.SetStatus(status);
    }

    public void UpdateBudgetLabel(string label)
    {
    }

    private static void DrawStatusCapsule(Control c, Graphics g, Color fill, Color border)
    {
        if (c.Width <= 3 || c.Height <= 3) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 10);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(AppTheme.WithAlpha(border, 170), 1F);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }
}
