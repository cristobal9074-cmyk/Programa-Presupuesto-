using System;
using System.Globalization;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals()
        => GetProjectTotals(GetFullCostBreakdown());

    private (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals(CostBreakdown cost)
        => (cost.MaterialesUf, cost.ManoObraUf, cost.CostoDirectoUf);

    private decimal ParseDecimal(string value)
    {
        string text = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return 0m;

        text = text.Replace(" ", " ");
        bool negative = text.Contains('(') && text.Contains(')');
        text = Regex.Replace(text, @"[^0-9,\.\-]", "");
        if (string.IsNullOrWhiteSpace(text) || text is "-" or "." or ",") return 0m;

        if (text.Count(ch => ch == '-') > 0)
        {
            negative = true;
            text = text.Replace("-", "");
        }

        int lastComma = text.LastIndexOf(',');
        int lastDot = text.LastIndexOf('.');
        string normalized;

        if (lastComma >= 0 && lastDot >= 0)
        {
            normalized = lastComma > lastDot
                ? text.Replace(".", "").Replace(",", ".")
                : text.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, ',');
        }
        else if (lastDot >= 0)
        {
            normalized = NormalizeSingleSeparatorDecimal(text, '.');
        }
        else
        {
            normalized = text;
        }

        if (negative && !normalized.StartsWith('-'))
            normalized = "-" + normalized;

        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
            return result;

        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out result))
            return result;

        return 0m;
    }

    private static string NormalizeSingleSeparatorDecimal(string text, char separator)
    {
        int count = text.Count(ch => ch == separator);
        string otherRemoved = separator == ',' ? text.Replace(".", "") : text.Replace(",", "");

        if (count > 1)
            return otherRemoved.Replace(separator.ToString(), "");

        int pos = otherRemoved.LastIndexOf(separator);
        if (pos < 0) return otherRemoved;

        int decimals = otherRemoved.Length - pos - 1;
        int integers = pos;
        bool looksLikeThousands = decimals == 3 && integers > 1;
        if (looksLikeThousands)
            return otherRemoved.Replace(separator.ToString(), "");

        return separator == ',' ? otherRemoved.Replace(",", ".") : otherRemoved;
    }

    private void DrawCleanCard(Control c, Graphics g)
        => AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);

    private void DrawCard(Control c, Graphics g)
        => AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);

    private void DrawBorder(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
    }

    private void DrawBottomLine(Control c, Graphics g)
    {
        using var p = new Pen(AppTheme.Border);
        g.DrawLine(p, 0, c.Height - 1, c.Width, c.Height - 1);
    }
}
