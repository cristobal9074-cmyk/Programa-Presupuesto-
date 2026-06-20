using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AnimatedStatusPill : Control
{
    private readonly System.Windows.Forms.Timer pulseTimer;
    private Color fill = AppTheme.PanelSoft;
    private Color border = AppTheme.Border;
    private Color textColor = AppTheme.Muted;
    private float pulse;
    private bool animate;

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

        pulseTimer = new System.Windows.Forms.Timer { Interval = 42 };
        pulseTimer.Tick += HandlePulseTimerTick;
    }

    private void HandlePulseTimerTick(object? sender, EventArgs e)
    {
        pulse += 0.10F;
        if (pulse > MathF.PI * 2F) pulse = 0F;
        Invalidate();
    }

    public void SetState(string text, Color fillColor, Color borderColor, Color foregroundColor, bool animatePulse = false)
    {
        Text = string.IsNullOrWhiteSpace(text) ? "Preparado" : text.Trim();
        fill = fillColor;
        border = borderColor;
        textColor = foregroundColor;
        animate = animatePulse;

        if (animate)
        {
            if (!pulseTimer.Enabled) pulseTimer.Start();
        }
        else
        {
            pulseTimer.Stop();
            pulse = 0F;
        }

        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            pulseTimer.Stop();
            pulseTimer.Tick -= HandlePulseTimerTick;
            pulseTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(1, 2, Math.Max(1, Width - 3), Math.Max(1, Height - 5));

        if (animate)
        {
            int alpha = 28 + (int)(20 * ((MathF.Sin(pulse) + 1F) / 2F));
            Rectangle glowRect = new Rectangle(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2);
            using var glowPath = RoundedRect(glowRect, CornerRadius + 2);
            using var glowPen = new Pen(AppTheme.WithAlpha(border, alpha), 2F);
            e.Graphics.DrawPath(glowPen, glowPath);
        }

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
