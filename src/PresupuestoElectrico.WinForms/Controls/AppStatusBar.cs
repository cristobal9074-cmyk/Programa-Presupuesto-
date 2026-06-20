using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppStatusBar : UserControl
{
    private readonly TableLayoutPanel _layout;

    private Label _statusLabel = null!;
    private StatusPill _budgetStatusPill = null!;
    private Label _connectivityLabel = null!;
    private Label _versionLabel = null!;
    private string _connectivityStatus = "Sin conexión";


    public AppStatusBar()
    {
        Dock = DockStyle.Bottom;
        Height = AppTheme.Metrics.StatusBarHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.StatusBarHeight);
        BackColor = AppTheme.PanelSoft;

        Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border, 1);
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        };

        _layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(12, 0, 12, 0)
        };
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));

        _layout.Controls.Add(CreateStatusSection(), 0, 0);
        _layout.Controls.Add(CreateBudgetSection(), 1, 0);
        _layout.Controls.Add(CreateSystemSection(), 2, 0);

        Controls.Add(_layout);
    }

    private Panel CreateStatusSection()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 0, 8, 0)
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Listo"
        };

        panel.Controls.Add(_statusLabel);
        return panel;
    }

    private Panel CreateBudgetSection()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(8, 0, 8, 0)
        };

        _budgetStatusPill = new StatusPill
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };
        _budgetStatusPill.SetStatus("Borrador");
        panel.Controls.Add(_budgetStatusPill);

        return panel;
    }

    private Panel CreateSystemSection()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(8, 0, 0, 0)
        };

        _connectivityLabel = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true,
            Text = "Sin conexión"
        };

        _versionLabel = new Label { Visible = false };

        panel.Controls.Add(_connectivityLabel);
        return panel;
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

}
