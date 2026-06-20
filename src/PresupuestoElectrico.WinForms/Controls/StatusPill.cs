using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class StatusPill : Label
{
    private Color fill;
    private Color border;
    private Color textColor;

    public int CornerRadius { get; set; } = 13;

    public StatusPill()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        AutoSize = false;
        Height = 24;
        Width = 128;
        Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        TextAlign = ContentAlignment.MiddleCenter;
        Cursor = Cursors.Hand;
        BackColor = AppTheme.Panel;
        fill = AppTheme.WarningSoft;
        border = AppTheme.Amber;
        textColor = AppTheme.WarningFg;
    }

    public void SetStatus(string status)
    {
        string normalized = NormalizeStatus(status);
        Text = normalized;

        switch (RemoveAccents(normalized).ToUpperInvariant())
        {
            case "OK":
            case "DISPONIBLE":
            case "APROBADO":
            case "ADJUDICADO":
                fill = AppTheme.SuccessSoft;
                border = AppTheme.Green;
                textColor = AppTheme.Green;
                break;

            case "BLOQUEADO":
            case "RECHAZADO":
            case "PERDIDO":
            case "ANULADO":
                fill = AppTheme.ErrorSoft;
                border = AppTheme.Red;
                textColor = AppTheme.Red;
                break;

            case "ENVIADO":
                fill = AppTheme.InfoSoft;
                border = AppTheme.Blue;
                textColor = AppTheme.Blue;
                break;

            case "REVISAR":
            case "EN REVISION":
                fill = AppTheme.WarningSoft;
                border = AppTheme.Amber;
                textColor = AppTheme.WarningFg;
                break;

            case "PENDIENTE":
                fill = AppTheme.DisabledSurface;
                border = AppTheme.Border;
                textColor = AppTheme.Muted;
                break;

            default:
                fill = AppTheme.PanelSoft;
                border = AppTheme.Border;
                textColor = AppTheme.Muted;
                break;
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(0, 1, Width - 1, Height - 3);
        using GraphicsPath path = RoundedRect(rect, CornerRadius);
        using SolidBrush brush = new SolidBrush(fill);
        using Pen pen = new Pen(border, 1.1F);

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

    private static string NormalizeStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Borrador";

        string clean = status.Trim();
        string key = RemoveAccents(clean).ToUpperInvariant();

        if (key.Contains("BLOQUE")) return "Bloqueado";
        if (key.Contains("PEND")) return "Pendiente";
        if (key == "OK" || key.Contains("DISPON")) return key == "OK" ? "OK" : "Disponible";
        if (key.Contains("RECHAZ")) return "Rechazado";
        if (key.Contains("APROB")) return "Aprobado";
        if (key.Contains("ENVIA")) return "Enviado";
        if (key.Contains("REVISION") || key.Contains("REVIS")) return "En revisión";
        return "Borrador";
    }

    private static string StatusIcon(string status)
    {
        string key = RemoveAccents(status).ToUpperInvariant();
        if (key is "OK" or "APROBADO" or "ADJUDICADO" or "DISPONIBLE") return "✓";
        if (key is "BLOQUEADO" or "RECHAZADO" or "PERDIDO" or "ANULADO") return "✕";
        if (key.Contains("REVIS")) return "⚠";
        if (key.Contains("ENVIA")) return "↗";
        if (key.Contains("PEND")) return "○";
        return "•";
    }

    private static string RemoveAccents(string text)
    {
        string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(System.Text.NormalizationForm.FormC);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}
