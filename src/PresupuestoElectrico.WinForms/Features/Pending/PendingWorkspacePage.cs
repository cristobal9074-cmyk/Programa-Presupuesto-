using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class PendingWorkspacePage : WorkspacePageBase
{
    private readonly NavigationPage _page;

    public override NavigationPage Page => _page;

    public PendingWorkspacePage(NavigationPage page, string title, string description)
    {
        _page = page;
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildView(title, description);
    }

    private void BuildView(string title, string description)
    {
        var center = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 1,
            BackColor = Color.Transparent
        };

        var card = new Panel
        {
            Width = 520,
            Height = 220,
            BackColor = AppTheme.Panel,
            Cursor = Cursors.Default
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            using var path = AppTheme.RoundedRect(rect, AppTheme.Radius.Lg);
            using var fill = new SolidBrush(AppTheme.Panel);
            e.Graphics.FillPath(fill, path);
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawPath(pen, path);
        };

        // Icono de reloj (construcción)
        var icon = new Label
        {
            Text = "⏳",
            Font = new Font("Segoe UI Emoji", 28F, FontStyle.Regular),
            AutoSize = false,
            Width = 520,
            Height = 52,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            ForeColor = AppTheme.Muted,
            Top = 28
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoSize = false,
            Width = 480,
            Height = 30,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Left = 20,
            Top = 90
        };

        var lblDesc = new Label
        {
            Text = description,
            Font = AppTheme.Fonts.Body(FontStyle.Regular),
            ForeColor = AppTheme.Muted,
            AutoSize = false,
            Width = 460,
            Height = 44,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Left = 30,
            Top = 128
        };

        var lblBadge = new Label
        {
            Text = "Pendiente de implementación",
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = AppTheme.Qubi.WarningText,
            BackColor = AppTheme.Qubi.WarningBg,
            AutoSize = false,
            Width = 200,
            Height = 22,
            TextAlign = ContentAlignment.MiddleCenter,
            Left = 160,
            Top = 176
        };

        card.Controls.Add(icon);
        card.Controls.Add(lblTitle);
        card.Controls.Add(lblDesc);
        card.Controls.Add(lblBadge);

        void Relayout()
        {
            card.Left = Math.Max(0, (Width - card.Width) / 2);
            card.Top = Math.Max(0, (Height - card.Height) / 2);
        }

        Controls.Add(card);
        Resize += (_, _) => Relayout();
        HandleCreated += (_, _) => Relayout();
    }
}
