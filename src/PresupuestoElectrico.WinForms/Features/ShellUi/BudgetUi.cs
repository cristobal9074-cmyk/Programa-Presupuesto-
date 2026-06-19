using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class BudgetUi
{
    internal static Color Surface => AppTheme.Surfaces.Page;
    internal static Color Card => AppTheme.Surfaces.Card;
    internal static Color CardSoft => AppTheme.Surfaces.CardSoft;
    internal static Color Line => AppTheme.Surfaces.Line;
    internal static Color Ink => AppTheme.Surfaces.Ink;
    internal static Color Muted => AppTheme.Surfaces.InkMuted;
    internal static Color Blue => AppTheme.Blue;
    internal static Color SoftBorder => AppTheme.Surfaces.SoftBorder;

    internal static TableLayoutPanel PageShell(int rows, Padding? padding = null)
    {
        return new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rows,
            BackColor = Surface,
            Padding = padding ?? AppTheme.Pad(16),
            Margin = AppTheme.Pad(0)
        };
    }

    internal static Panel Panel(string title = "", string subtitle = "")
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Card,
            Padding = AppTheme.Pad(16),
            Margin = AppTheme.Pad(6)
        };
        panel.Paint += (_, e) => DrawPanel(panel, e.Graphics);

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
                ForeColor = Ink,
                Font = AppTheme.Fonts.Table(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            }, 0, 0);
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = subtitle,
                ForeColor = Muted,
                Font = AppTheme.Fonts.Caption(),
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            }, 0, 1);
            panel.Controls.Add(header);
        }

        return panel;
    }

    internal static Control Kpi(string title, string value, string subtitle, Color accent)
    {
        var panel = Panel("", "");
        panel.Padding = AppTheme.Pad(14);
        panel.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = title,
            ForeColor = Muted,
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
            ForeColor = Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        return panel;
    }

    internal static Control InfoPair(string label, string value)
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = CardSoft,
            Padding = AppTheme.Pad(10, 6, 10, 6),
            Margin = AppTheme.Pad(0, 0, 8, 8)
        };
        host.Paint += (_, e) => DrawSoftBox(host, e.Graphics);

        host.Controls.Add(new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            Text = value,
            ForeColor = Ink,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });
        host.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = label,
            ForeColor = Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        });
        return host;
    }

    internal static Button QuickButton(string text, Action action, bool primary = false, int width = 0)
    {
        int resolvedWidth = width > 0
            ? width
            : AppTheme.Controls.PreferredButtonWidth(text, minWidth: 96, maxWidth: 240);
        var button = new Button
        {
            Text = text,
            Width = resolvedWidth,
            Height = AppTheme.Metrics.ButtonHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight),
            BackColor = primary ? Blue : Card,
            ForeColor = primary ? AppTheme.OnPrimary : AppTheme.Navy,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0, 0, 0, 4),
            AutoEllipsis = true
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static void DrawPanel(Control control, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(control.BackColor);
        using var border = new Pen(Line);
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Lg);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }

    private static void DrawSoftBox(Control control, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(control.BackColor);
        using var border = new Pen(SoftBorder);
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Md + 2);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }
}
