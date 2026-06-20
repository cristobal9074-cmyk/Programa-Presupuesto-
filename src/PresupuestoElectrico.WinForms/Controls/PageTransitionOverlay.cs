using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class PageTransitionOverlay : Control
{
    private readonly System.Windows.Forms.Timer timer;
    private readonly Bitmap? snapshot;
    private readonly DateTime startedAt;
    private readonly int durationMs;
    private int alpha = 255;

    public event EventHandler? FadeCompleted;

    public PageTransitionOverlay(Bitmap? oldSnapshot, int durationMilliseconds = 120)
    {
        snapshot = oldSnapshot;
        durationMs = Math.Max(60, durationMilliseconds);
        startedAt = DateTime.UtcNow;

        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Dock = DockStyle.Fill;
        BackColor = Color.Transparent;
        Enabled = false;
        Cursor = Cursors.Default;

        timer = new System.Windows.Forms.Timer { Interval = 15 };
        timer.Tick += HandleTick;
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (!timer.Enabled)
            timer.Start();
    }

    private void HandleTick(object? sender, EventArgs e)
    {
        double progress = (DateTime.UtcNow - startedAt).TotalMilliseconds / durationMs;
        if (progress >= 1D)
        {
            alpha = 0;
            timer.Stop();
            FadeCompleted?.Invoke(this, EventArgs.Empty);
            return;
        }

        double eased = 1D - Math.Pow(1D - progress, 2D);
        alpha = Math.Max(0, Math.Min(255, 255 - (int)(255 * eased)));
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // Intencionalmente vacío: permite que la página nueva quede visible debajo.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 1 || Height <= 1 || alpha <= 0) return;

        e.Graphics.SmoothingMode = SmoothingMode.None;
        e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;

        if (snapshot != null && snapshot.Width > 1 && snapshot.Height > 1)
        {
            using var attributes = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix
            {
                Matrix33 = alpha / 255F
            };
            attributes.SetColorMatrix(matrix, System.Drawing.Imaging.ColorMatrixFlag.Default, System.Drawing.Imaging.ColorAdjustType.Bitmap);
            e.Graphics.DrawImage(
                snapshot,
                new Rectangle(0, 0, Width, Height),
                0,
                0,
                snapshot.Width,
                snapshot.Height,
                GraphicsUnit.Pixel,
                attributes);
        }
        else
        {
            using var brush = new SolidBrush(AppTheme.WithAlpha(AppTheme.Bg, alpha));
            e.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Tick -= HandleTick;
            timer.Dispose();
            snapshot?.Dispose();
        }

        base.Dispose(disposing);
    }
}
