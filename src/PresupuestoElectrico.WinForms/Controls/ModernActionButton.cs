using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ModernActionButton : Button
{
    private Color normalBack;
    private Color hoverBack;
    private Color pressedBack;
    private Color normalBorder;
    private Color hoverBorder;
    private Color normalText;
    private bool isHover;
    private bool isPressed;

    public int CornerRadius { get; set; } = 6;
    public bool Ghost { get; set; }
    public string IconGlyph { get; set; } = "";

    public ModernActionButton()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Font = AppTheme.Fonts.Body(FontStyle.Bold);
        Height = AppTheme.Metrics.ButtonHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight);
    }

    public void Configure(Color back, Color fore, Color border, Color hover, Color hoverBorderColor, Color pressed, bool ghost)
    {
        normalBack = back;
        hoverBack = hover;
        pressedBack = pressed;
        normalBorder = border;
        hoverBorder = hoverBorderColor;
        normalText = fore;
        Ghost = ghost;
        BackColor = back;
        ForeColor = fore;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        isHover = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        isHover = false;
        isPressed = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        isPressed = true;
        base.OnMouseDown(mevent);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        isPressed = false;
        base.OnMouseUp(mevent);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        pevent.Graphics.Clear(Parent?.BackColor ?? AppTheme.Bg);

        Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill = isPressed ? pressedBack : isHover ? hoverBack : normalBack;
        Color border = isHover ? hoverBorder : normalBorder;

        using GraphicsPath path = RoundedRect(rect, CornerRadius);
        using SolidBrush brush = new SolidBrush(fill);
        using Pen pen = new Pen(border, Ghost ? 1.4F : 1F);

        pevent.Graphics.FillPath(brush, path);
        pevent.Graphics.DrawPath(pen, path);

        if (!string.IsNullOrEmpty(IconGlyph))
        {
            const int IconW = 22;
            const int IconPad = 7;
            using var iconFont = new Font(AppTheme.Fonts.IconFamily, 10f, FontStyle.Regular, GraphicsUnit.Point);
            var iconRect = new Rectangle(IconPad, 0, IconW, Height - 1);
            var textRect = new Rectangle(IconPad + IconW + 2, 0, Width - IconPad - IconW - 6, Height - 1);
            TextRenderer.DrawText(pevent.Graphics, IconGlyph, iconFont, iconRect, normalText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(pevent.Graphics, Text, Font, textRect, normalText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        else
        {
            TextRenderer.DrawText(
                pevent.Graphics,
                Text,
                Font,
                rect,
                normalText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}
