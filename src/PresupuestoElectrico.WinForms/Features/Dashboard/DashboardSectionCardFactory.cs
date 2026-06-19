using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class DashboardSectionCardFactory
{
    public static Panel Create(string title, string subtitle = "")
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        panel.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, panel.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoEllipsis = true
        };
        panel.Controls.Add(lbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(320, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                AutoEllipsis = true
            };
            panel.Controls.Add(sub);
            panel.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, panel.ClientSize.Width - 36);
                sub.Width = Math.Max(80, panel.ClientSize.Width - 36);
            };
        }
        else
        {
            panel.Resize += (_, _) => lbl.Width = Math.Max(80, panel.ClientSize.Width - 36);
        }

        return panel;
    }

    public static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.BorderSoft,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowTemplate = { Height = 26 },
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32
        };
        AppTheme.ApplyProfessionalGridTheme(grid);
        return grid;
    }
}
