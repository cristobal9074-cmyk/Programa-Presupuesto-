using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AnimatedStatusPill : Control
{
    private Color fill = AppTheme.PanelSoft;
    private Color border = AppTheme.Border;
    private Color textColor = AppTheme.Muted;

    public int CornerRadius { get; set; } = 13;

    public AnimatedStatusPill()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        AutoSize = false;
        Height = 26;
        MinimumSize = new Size(118, 26);
        Font = AppTheme.Fonts.Table(FontStyle.Bold);
        BackColor = AppTheme.Panel;
        Text = "Preparado";
    }

    public void SetState(string text, Color fillColor, Color borderColor, Color foregroundColor, bool animatePulse = false)
    {
        Text = string.IsNullOrWhiteSpace(text) ? "Preparado" : text.Trim();
        fill = fillColor;
        border = borderColor;
        textColor = foregroundColor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(1, 2, Math.Max(1, Width - 3), Math.Max(1, Height - 5));

        using var path = RoundedRect(rect, CornerRadius);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(border, 1.1F);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}
