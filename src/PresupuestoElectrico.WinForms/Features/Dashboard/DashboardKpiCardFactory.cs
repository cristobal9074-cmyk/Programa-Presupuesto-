using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class DashboardKpiCardFactory
{
    public static Panel BuildRow(IReadOnlyList<DashboardExecutiveKpiDefinition> kpis, ToolTip toolTip, Func<DashboardExecutiveKpiDefinition, string> formatValue)
    {
        var wrap = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(0, 0, 0, 4),
            Margin = AppTheme.Pad(0)
        };

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = kpis.Count,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0)
        };
        for (int i = 0; i < kpis.Count; i++)
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / kpis.Count));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        for (int i = 0; i < kpis.Count; i++)
            row.Controls.Add(BuildCard(kpis[i], toolTip, formatValue), i, 0);

        wrap.Controls.Add(row);
        return wrap;
    }

    public static Panel BuildCard(DashboardExecutiveKpiDefinition kpi, ToolTip toolTip, Func<DashboardExecutiveKpiDefinition, string> formatValue)
    {
        string value = formatValue(kpi);
        Color accent = ResolveAccent(kpi.Accent);
        bool primary = kpi.IsPrimary;
        Color bg = primary ? AppTheme.Navy : AppTheme.Panel;
        Color main = primary ? AppTheme.OnPrimary : AppTheme.TextDark;
        Color muted = primary ? AppTheme.Surfaces.KpiOnPrimaryMuted : AppTheme.Muted;

        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 12, 14, 10),
            BackColor = bg
        };

        card.Paint += (_, e) => PaintCard(card, e, primary, accent);

        var titleLbl = new Label
        {
            Text = kpi.Title,
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = muted,
            BackColor = Color.Transparent,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        };
        bool isConfigValue = IsConfigurationMessage(value);
        var valueLbl = new Label
        {
            Text = value,
            Tag = value,
            Dock = DockStyle.Top,
            Height = isConfigValue ? 52 : 44,
            ForeColor = main,
            BackColor = Color.Transparent,
            Font = isConfigValue ? AppTheme.Fonts.Body(FontStyle.Bold) : AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = !isConfigValue,
            UseMnemonic = false
        };
        valueLbl.SizeChanged += (_, _) => ApplyResponsiveValueLabel(valueLbl, centerText: false);
        var capLbl = new Label
        {
            Text = kpi.Caption,
            Dock = DockStyle.Fill,
            ForeColor = muted,
            BackColor = Color.Transparent,
            Font = AppTheme.Fonts.Caption(FontStyle.Regular),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        };

        card.Controls.Add(capLbl);
        card.Controls.Add(valueLbl);
        card.Controls.Add(titleLbl);
        toolTip.SetToolTip(card, kpi.HelpTooltip);
        return card;
    }

    public static string FormatKpiValue(DashboardExecutiveKpiDefinition kpi, Func<decimal, string> formatMoney)
    {
        return kpi.ValueKind switch
        {
            DashboardExecutiveKpiValueKind.Money => formatMoney(kpi.MoneyValueUf ?? 0m),
            DashboardExecutiveKpiValueKind.ConfigurationHint => "Configurar m²",
            _ => kpi.TextValue ?? string.Empty
        };
    }

    private static Color ResolveAccent(DashboardExecutiveKpiAccent accent) => accent switch
    {
        DashboardExecutiveKpiAccent.Primary => AppTheme.Blue,
        DashboardExecutiveKpiAccent.Blue => AppTheme.Blue,
        DashboardExecutiveKpiAccent.Orange => AppTheme.Orange,
        DashboardExecutiveKpiAccent.RiskHigh => AppTheme.Red,
        DashboardExecutiveKpiAccent.RiskMedium => AppTheme.Orange,
        DashboardExecutiveKpiAccent.RiskLow => AppTheme.Green,
        _ => AppTheme.Blue
    };

    private static void PaintCard(SmoothPanel card, PaintEventArgs e, bool primary, Color accent)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(AppTheme.Bg);

        if (card.Width < 8 || card.Height < 8)
            return;

        var shadowRect = new Rectangle(4, 6, Math.Max(1, card.Width - 10), Math.Max(1, card.Height - 12));
        var rect = new Rectangle(1, 1, Math.Max(1, card.Width - 7), Math.Max(1, card.Height - 9));
        int glassRadius = Math.Max(2, Math.Min(18, Math.Min(rect.Width, rect.Height) / 2));

        using var shadowPath = AppTheme.RoundedRect(shadowRect, glassRadius);
        using var shadow = new SolidBrush(AppTheme.Surfaces.KpiShadow(primary));
        e.Graphics.FillPath(shadow, shadowPath);

        using var path = AppTheme.RoundedRect(rect, glassRadius);
        Color top = primary ? AppTheme.Surfaces.KpiPrimaryGradientTop : AppTheme.Surfaces.KpiNeutralTop;
        Color bottom = primary ? AppTheme.Navy : AppTheme.Panel;
        using var fill = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical);
        using var border = new Pen(primary ? AppTheme.Surfaces.KpiPrimaryBorder : AppTheme.Surfaces.KpiNeutralBorder, 1.15F);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);

        using var sheenPath = AppTheme.RoundedRect(new Rectangle(rect.X + 1, rect.Y + 1, Math.Max(1, rect.Width - 2), Math.Max(10, rect.Height / 2)), glassRadius);
        using var sheen = new SolidBrush(AppTheme.Surfaces.KpiSheen(primary));
        e.Graphics.FillPath(sheen, sheenPath);

        using var accentBrush = new LinearGradientBrush(
            new Rectangle(rect.X, rect.Y, 5, Math.Max(1, rect.Height)),
            AppTheme.WithAlpha(accent, 235),
            AppTheme.WithAlpha(accent, 125),
            LinearGradientMode.Vertical);
        e.Graphics.FillRectangle(accentBrush, rect.X, rect.Y + 10, 5, Math.Max(1, rect.Height - 20));
    }

    private static bool IsConfigurationMessage(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return value.Contains("Configurar", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m²", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Sin m2", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyResponsiveValueLabel(Label label, bool centerText)
    {
        if (label == null || label.IsDisposed) return;

        string raw = label.Tag as string ?? label.Text ?? string.Empty;
        bool isConfigMessage = IsConfigurationMessage(raw);
        int availableWidth = Math.Max(1, label.ClientSize.Width - label.Padding.Horizontal - 2);

        label.TextAlign = centerText ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
        label.AutoEllipsis = !isConfigMessage;

        if (isConfigMessage && raw.Contains(' '))
        {
            Size bodySize = TextRenderer.MeasureText(
                raw,
                AppTheme.Fonts.Body(FontStyle.Bold),
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (bodySize.Width > availableWidth)
            {
                label.Text = raw.Replace(" ", Environment.NewLine);
                label.Font = AppTheme.Fonts.MutedText(FontStyle.Bold);
                label.AutoEllipsis = false;
                return;
            }
        }

        label.Text = raw;

        Font[] candidates = isConfigMessage
            ? new[]
            {
                AppTheme.Fonts.Body(FontStyle.Bold),
                AppTheme.Fonts.MutedText(FontStyle.Bold),
                AppTheme.Fonts.Table(FontStyle.Bold),
                AppTheme.Fonts.Micro(FontStyle.Bold)
            }
            : new[]
            {
                AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                AppTheme.Fonts.Body(FontStyle.Bold),
                AppTheme.Fonts.MutedText(FontStyle.Bold),
                AppTheme.Fonts.Table(FontStyle.Bold)
            };

        label.Font = candidates[^1];
        foreach (Font font in candidates)
        {
            Size textSize = TextRenderer.MeasureText(
                raw,
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (textSize.Width <= availableWidth)
            {
                label.Font = font;
                break;
            }
        }
    }
}
