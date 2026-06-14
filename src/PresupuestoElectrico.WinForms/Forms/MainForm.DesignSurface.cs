using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private static readonly Color BudgetSurface = Color.FromArgb(244, 247, 251);
    private static readonly Color BudgetCard = Color.White;
    private static readonly Color BudgetCardSoft = Color.FromArgb(248, 251, 255);
    private static readonly Color BudgetLine = Color.FromArgb(216, 226, 239);
    private static readonly Color BudgetInk = Color.FromArgb(15, 23, 42);
    private static readonly Color BudgetMuted = Color.FromArgb(100, 116, 139);
    private static readonly Color BudgetBlue = Color.FromArgb(15, 111, 214);

    private TableLayoutPanel BudgetPageShell(int rows, Padding? padding = null)
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rows,
            BackColor = BudgetSurface,
            Padding = padding ?? AppTheme.Pad(16),
            Margin = AppTheme.Pad(0)
        };
        return page;
    }

    private Panel BudgetPanel(string title, string subtitle = "")
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BudgetCard,
            Padding = AppTheme.Pad(16),
            Margin = AppTheme.Pad(6)
        };
        panel.Paint += (_, e) => DrawBudgetPanel(panel, e.Graphics);

        if (!string.IsNullOrWhiteSpace(title))
        {
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = string.IsNullOrWhiteSpace(subtitle) ? 34 : 52,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = AppTheme.Pad(0)
            };
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = title,
                ForeColor = BudgetInk,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            }, 0, 0);
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = subtitle,
                ForeColor = BudgetMuted,
                Font = AppTheme.Fonts.Caption(),
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            }, 0, 1);
            panel.Controls.Add(header);
        }

        return panel;
    }

    private Control BudgetPageHeader(string section, string title, string subtitle, params Button[] buttons)
    {
        var header = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BudgetCard,
            Padding = AppTheme.Pad(16, 10, 16, 10),
            Margin = AppTheme.Pad(6)
        };
        header.Paint += (_, e) => DrawBudgetPanel(header, e.Graphics);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(layout);

        var text = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        text.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        text.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        text.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = section.ToUpperInvariant(),
            ForeColor = BudgetBlue,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            ForeColor = BudgetInk,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 1);
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        }, 0, 2);
        layout.Controls.Add(text, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 10, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        foreach (var button in buttons)
            actions.Controls.Add(button);
        layout.Controls.Add(actions, 1, 0);

        return header;
    }

    private Control BudgetKpi(string title, string value, string subtitle, Color accent)
    {
        var panel = BudgetPanel("", "");
        panel.Padding = AppTheme.Pad(14);
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = title,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        });
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            Text = value,
            ForeColor = accent,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        return panel;
    }

    private Control BudgetInfoPair(string label, string value)
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BudgetCardSoft,
            Padding = AppTheme.Pad(10, 6, 10, 6),
            Margin = AppTheme.Pad(0, 0, 8, 8)
        };
        host.Paint += (_, e) => DrawBudgetSoftBox(host, e.Graphics);

        host.Controls.Add(new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            Text = value,
            ForeColor = BudgetInk,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        host.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = label,
            ForeColor = BudgetMuted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        });
        return host;
    }

    private Button BudgetQuickButton(string text, Action action, bool primary = false, int width = 128)
    {
        var button = ActionButton(text, primary ? BudgetBlue : Color.White, primary ? Color.White : AppTheme.Navy, width);
        button.Height = 38;
        button.Click += (_, _) => action();
        return button;
    }

    private void DrawBudgetPanel(Control control, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(control.BackColor);
        using var border = new Pen(BudgetLine);
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 12);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }

    private void DrawBudgetSoftBox(Control control, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(control.BackColor);
        using var border = new Pen(Color.FromArgb(228, 236, 247));
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 10);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }
}
