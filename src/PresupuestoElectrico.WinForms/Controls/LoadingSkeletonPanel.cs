using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class LoadingSkeletonPanel : Control
{
    private readonly System.Windows.Forms.Timer timer;
    private float phase;
    private string caption = "Preparando módulo";

    public LoadingSkeletonPanel()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        Font = AppTheme.Fonts.Body(FontStyle.Bold);

        timer = new System.Windows.Forms.Timer { Interval = 45 };
        timer.Tick += HandleSkeletonTimerTick;
        timer.Start();
    }

    private void HandleSkeletonTimerTick(object? sender, EventArgs e)
    {
        phase += 0.08F;
        if (phase > MathF.PI * 2F) phase = 0F;
        Invalidate();
    }

    public string Caption
    {
        get => caption;
        set
        {
            caption = string.IsNullOrWhiteSpace(value) ? "Preparando módulo" : value.Trim();
            Invalidate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Tick -= HandleSkeletonTimerTick;
            timer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(AppTheme.Bg);

        int alpha = 28 + (int)(26 * ((MathF.Sin(phase) + 1F) / 2F));
        Color fill = AppTheme.WithAlpha(AppTheme.Blue, alpha);
        Color line = AppTheme.WithAlpha(AppTheme.Border, Math.Min(80, alpha + 24));

        using var titleBrush = new SolidBrush(AppTheme.Muted);
        TextRenderer.DrawText(
            e.Graphics,
            Caption,
            AppTheme.Fonts.Body(FontStyle.Bold),
            new Rectangle(AppTheme.SpaceLG, AppTheme.SpaceMD, Math.Max(1, Width - AppTheme.SpaceXL), 28),
            AppTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int top = AppTheme.SpaceLG + 28;
        int cardGap = AppTheme.SpaceMD;
        int cardWidth = Math.Max(170, (Width - AppTheme.SpaceXL * 2 - cardGap * 3) / 4);
        int cardHeight = 94;

        for (int i = 0; i < 4; i++)
        {
            int x = AppTheme.SpaceXL + i * (cardWidth + cardGap);
            DrawSkeletonCard(e.Graphics, new Rectangle(x, top, cardWidth, cardHeight), fill, line);
        }

        int chartTop = top + cardHeight + AppTheme.SpaceLG;
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL, chartTop, Math.Max(1, Width - AppTheme.SpaceXL * 2), 190), fill, line);
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL, chartTop + 210, Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), 170), fill, line);
        DrawSkeletonCard(e.Graphics, new Rectangle(AppTheme.SpaceXL * 2 + Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), chartTop + 210, Math.Max(1, (Width - AppTheme.SpaceXL * 3) / 2), 170), fill, line);
    }

    private static void DrawSkeletonCard(Graphics g, Rectangle rect, Color fill, Color line)
    {
        using var path = RoundedRect(rect, AppTheme.Radius.Lg);
        using var brush = new SolidBrush(AppTheme.Panel);
        using var pen = new Pen(AppTheme.BorderSoft, 1F);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);

        using var shimmer = new SolidBrush(fill);
        using var linePen = new Pen(line, 6F) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        int left = rect.Left + AppTheme.SpaceMD;
        int right = rect.Right - AppTheme.SpaceMD;
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD, right - rect.Width / 4, rect.Top + AppTheme.SpaceMD);
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD + 26, right, rect.Top + AppTheme.SpaceMD + 26);
        g.DrawLine(linePen, left, rect.Top + AppTheme.SpaceMD + 52, right - rect.Width / 3, rect.Top + AppTheme.SpaceMD + 52);
        g.FillEllipse(shimmer, rect.Right - 34, rect.Bottom - 34, 18, 18);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}
