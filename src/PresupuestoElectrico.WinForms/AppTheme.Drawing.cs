using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public static partial class AppTheme
{
    public static class Elevation
    {
        public const int None   = 0;
        public const int Card   = 4;
        public const int Modal  = 8;
        public const int Flyout = 14;
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return path;

        int diameter = Math.Max(0, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        if (diameter <= 1)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return path;

        float diameter = Math.Max(0F, Math.Min(radius * 2F, Math.Min(bounds.Width, bounds.Height)));
        if (diameter <= 1F)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        var arc = new RectangleF(bounds.Location, new SizeF(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void DrawElevatedCard(Graphics g, Rectangle bounds, int radius, int elevation, Color? fill = null, Color? border = null)
    {
        if (g == null || bounds.Width <= 0 || bounds.Height <= 0) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Simulate box-shadow: 0 8px 24px rgba(22,34,53,0.08)
        // Layered semi-transparent rounded rects offset downward
        if (elevation > 0)
        {
            int layers = Math.Min(elevation, 8);
            for (int i = layers; i >= 1; i--)
            {
                float t = (float)i / layers;
                int alpha = (int)(20 * t * t);
                int expand = i;
                int offsetY = (int)(8 * t);
                var sr = Rectangle.Inflate(bounds, expand, expand);
                sr.Offset(0, offsetY);
                if (sr.Width <= 0 || sr.Height <= 0) continue;
                using var sp = RoundedRect(sr, radius + expand);
                using var sb = new SolidBrush(Color.FromArgb(alpha, 22, 34, 53));
                g.FillPath(sb, sp);
            }
        }

        using var cardPath = RoundedRect(bounds, radius);
        g.FillPath(GdiResources.Brush(fill ?? Panel), cardPath);
        using var borderPen = new Pen(border ?? Border, 1F);
        g.DrawPath(borderPen, cardPath);
    }

    public static void DrawSparkline(Graphics g, Rectangle rect, IReadOnlyList<decimal>? values, Color lineColor, Color? fillColor = null)
    {
        if (g == null || rect.Width <= 2 || rect.Height <= 2) return;
        var points = values?.Where(v => v >= 0m).ToList() ?? new List<decimal>();
        if (points.Count == 0) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        decimal min = points.Min();
        decimal max = points.Max();
        if (max == min) max = min + 1m;

        PointF Map(int index, decimal value)
        {
            float x = rect.Left + (points.Count <= 1 ? rect.Width / 2F : index * rect.Width / (float)(points.Count - 1));
            float pct = (float)((value - min) / (max - min));
            float y = rect.Bottom - pct * rect.Height;
            return new PointF(x, y);
        }

        var mapped = points.Select((v, i) => Map(i, v)).ToArray();
        if (mapped.Length == 1)
        {
            float y = mapped[0].Y;
            g.DrawLine(GdiResources.Pen(Color.FromArgb(170, lineColor), 2F), rect.Left, y, rect.Right, y);
            g.FillEllipse(GdiResources.Brush(lineColor), mapped[0].X - 3, mapped[0].Y - 3, 6, 6);
            return;
        }

        using var area = new GraphicsPath();
        area.AddLines(mapped);
        area.AddLine(mapped[^1].X, rect.Bottom, mapped[0].X, rect.Bottom);
        area.CloseFigure();
        g.FillPath(GdiResources.Brush(fillColor ?? Color.FromArgb(28, lineColor)), area);

        using var path = new GraphicsPath();
        path.AddCurve(mapped, 0.18F);
        using var linePen = new Pen(lineColor, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawPath(linePen, path);

        PointF last = mapped[^1];
        g.FillEllipse(GdiResources.Brush(lineColor), last.X - 3.5F, last.Y - 3.5F, 7F, 7F);
    }

    public static void InstallGridSortVisuals(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;
        if (grid.Tag is string tag && tag.Contains("APP_SORT_VISUAL", StringComparison.OrdinalIgnoreCase)) return;
        grid.Tag = string.IsNullOrWhiteSpace(Convert.ToString(grid.Tag)) ? "APP_SORT_VISUAL" : $"{grid.Tag}|APP_SORT_VISUAL";

        grid.ColumnHeaderMouseClick += (_, e) =>
        {
            try
            {
                if (e.ColumnIndex < 0 || e.ColumnIndex >= grid.Columns.Count) return;
                var target = grid.Columns[e.ColumnIndex];
                SortOrder previousDirection = target.HeaderCell.SortGlyphDirection;

                foreach (DataGridViewColumn column in grid.Columns)
                {
                    column.HeaderCell.SortGlyphDirection = SortOrder.None;
                    if (!string.IsNullOrWhiteSpace(column.HeaderText))
                        column.HeaderText = ToDisplaySentenceCase(column.HeaderText.Replace(" ▲", "").Replace(" ▼", ""));
                }

                bool desc = previousDirection == SortOrder.Ascending;
                target.HeaderCell.SortGlyphDirection = desc ? SortOrder.Descending : SortOrder.Ascending;
                string suffix = desc ? " ▼" : " ▲";
                if (!target.HeaderText.EndsWith(suffix, StringComparison.Ordinal)) target.HeaderText += suffix;
            }
            catch { }
        };
    }

    public static void ApplyProfessionalGridTheme(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.BackgroundColor = Panel;
        grid.GridColor = GridLine;
        grid.EnableHeadersVisualStyles = false;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.RowTemplate.Height = Metrics.GridRowHeight;
        grid.ColumnHeadersHeight = Metrics.GridHeaderHeight;
        grid.DefaultCellStyle.BackColor = Panel;
        grid.DefaultCellStyle.ForeColor = TextDark;
        grid.DefaultCellStyle.SelectionBackColor = GridSelection;
        grid.DefaultCellStyle.SelectionForeColor = TextDark;
        grid.AlternatingRowsDefaultCellStyle.BackColor = GridAlt;
        grid.AlternatingRowsDefaultCellStyle.ForeColor = TextDark;
        grid.ColumnHeadersDefaultCellStyle.BackColor = IsDarkMode ? GridHeaderSoft : Color.FromArgb(239, 244, 249);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
        grid.ColumnHeadersDefaultCellStyle.Font = Fonts.Table(FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = Pad(SpaceSM, SpaceXS);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.Cursor = Cursors.Default;
        InstallGridSortVisuals(grid);
    }

    public static void ApplyGridHeaderTypography(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.RowTemplate.Height = Metrics.GridRowHeight;
        grid.ColumnHeadersHeight = Metrics.GridHeaderHeight;
        grid.Font = Fonts.Table();
        grid.DefaultCellStyle.Font = Fonts.Table();
        grid.ColumnHeadersDefaultCellStyle.Font = Fonts.Table(FontStyle.Bold);
        ApplyProfessionalGridTheme(grid);

        foreach (DataGridViewColumn column in grid.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.HeaderText)) continue;
            column.HeaderText = ToDisplaySentenceCase(column.HeaderText);
        }
    }

    private static readonly HashSet<string> HeaderAcronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        "UF", "CLP", "USD", "IVA", "APU", "HH", "ID", "SKU", "PVC", "EMT", "EPC", "TDA", "TDF", "TG",
        "ML", "GL", "UN", "M2", "M3", "M²", "M³", "N°", "Nº", "M/O"
    };

    public static string ToDisplaySentenceCase(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        string value = text.Trim();
        bool hasLowercase = value.Any(char.IsLower);
        if (hasLowercase) return value;

        string[] words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return value;

        for (int i = 0; i < words.Length; i++)
        {
            string raw = words[i];
            string trimmed = raw.Trim();
            string normalized = trimmed.Trim(':', ';', ',', '.', '(', ')', '[', ']');

            if (HeaderAcronyms.Contains(normalized) || normalized.Contains('/') || normalized.Contains("°") || normalized.Contains("º"))
            {
                words[i] = raw;
                continue;
            }

            string lower = trimmed.ToLowerInvariant();
            words[i] = lower.Length <= 1
                ? lower.ToUpperInvariant()
                : char.ToUpperInvariant(lower[0]) + lower[1..];
        }

        for (int i = 1; i < words.Length; i++)
        {
            string normalized = words[i].Trim(':', ';', ',', '.', '(', ')', '[', ']');
            if (HeaderAcronyms.Contains(normalized) || normalized.Contains('/') || normalized.Contains("°") || normalized.Contains("º")) continue;
            words[i] = words[i].ToLowerInvariant();
        }

        return string.Join(" ", words);
    }

    public static void ApplyDesignSystem(Control root)
    {
        if (root == null || root.IsDisposed) return;
        foreach (Control control in EnumerateControls(root))
        {
            ApplyFontToken(control);
            ApplySpacingToken(control);
            ApplySizeToken(control);
        }
    }

    private static void ApplyFontToken(Control control)
    {
        if (control.Font == null) return;
        if (!string.Equals(control.Font.FontFamily.Name, Fonts.Family, StringComparison.OrdinalIgnoreCase)) return;

        FontStyle style = control.Font.Style;
        float size = control.Font.SizeInPoints;

        if (control is Label label)
        {
            label.Font = Fonts.FromLegacySize(size, style);
            return;
        }

        if (control is Button)
        {
            control.Font = Fonts.Body(style.HasFlag(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);
            return;
        }

        if (control is TextBox or ComboBox or ListBox or TreeView)
        {
            control.Font = Fonts.Body(style);
            return;
        }

        if (control is DataGridView grid)
            ApplyGridHeaderTypography(grid);
    }

    private static void ApplySpacingToken(Control control)
    {
        if (control is Button)
        {
            control.Margin = Max(control.Margin, Pad(SpaceSM, SpaceXS));
            return;
        }

        if (control is TextBox or ComboBox or ListBox)
        {
            control.Margin = Max(control.Margin, Pad(SpaceXS, SpaceSM));
            return;
        }

        if (control is DataGridView grid)
        {
            grid.DefaultCellStyle.Padding = Max(grid.DefaultCellStyle.Padding, Pad(SpaceSM, SpaceXS));
            grid.ColumnHeadersDefaultCellStyle.Padding = Max(grid.ColumnHeadersDefaultCellStyle.Padding, Pad(SpaceSM, SpaceXS));
        }
    }

    private static void ApplySizeToken(Control control)
    {
        if (control is TextBox textBox)
        {
            int minHeight = textBox.Multiline ? Metrics.MultilineInputHeight : Metrics.InputHeight;
            control.MinimumSize = new Size(control.MinimumSize.Width, minHeight);
            if (!textBox.Multiline && control.Height > 0 && control.Height < minHeight) control.Height = minHeight;
        }
        else if (control is ComboBox)
        {
            control.MinimumSize = new Size(control.MinimumSize.Width, Metrics.InputHeight);
        }
        else if (control is Button)
        {
            control.MinimumSize = new Size(control.MinimumSize.Width, Metrics.ButtonHeight);
            if (control.Height > 0 && control.Height < Metrics.ButtonHeight) control.Height = Metrics.ButtonHeight;
        }
        else if (control is DataGridView grid)
        {
            ApplyGridHeaderTypography(grid);
        }
    }

    private static Padding Max(Padding current, Padding min) => new(
        Math.Max(current.Left, min.Left),
        Math.Max(current.Top, min.Top),
        Math.Max(current.Right, min.Right),
        Math.Max(current.Bottom, min.Bottom));

    private static IEnumerable<Control> EnumerateControls(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        foreach (Control nested in EnumerateControls(child))
            yield return nested;
    }

    public static void NormalizeUnsupportedTransparentBackColors(Control root)
    {
        if (root == null || root.IsDisposed) return;

        foreach (Control control in EnumerateControls(root))
        {
            if (control == null || control.IsDisposed) continue;

            try
            {
                if (control.BackColor == Color.Transparent && !SupportsNativeTransparentBackColor(control))
                    control.BackColor = ResolveParentBackColor(control);
            }
            catch
            {
                try { control.BackColor = ResolveParentBackColor(control); } catch { }
            }
        }
    }

    private static bool SupportsNativeTransparentBackColor(Control control)
    {
        return control is Label
            || control is LinkLabel
            || control is UserControl
            || control is System.Windows.Forms.Panel
            || control is GroupBox
            || control is TableLayoutPanel
            || control is FlowLayoutPanel;
    }

    public static Color ResolveParentBackColor(Control control)
    {
        Control? parent = control.Parent;
        while (parent != null)
        {
            try
            {
                if (parent.BackColor != Color.Empty && parent.BackColor != Color.Transparent)
                    return parent.BackColor;
            }
            catch { }
            parent = parent.Parent;
        }

        return Panel;
    }

    public static Color ReadableTextOn(Color background)
    {
        double whiteRatio = ContrastRatio(Color.White, background);
        double darkRatio  = ContrastRatio(TextDark, background);
        return whiteRatio >= darkRatio ? Color.White : TextDark;
    }

    public static double ContrastRatio(Color foreground, Color background)
    {
        double l1 = RelativeLuminance(foreground);
        double l2 = RelativeLuminance(background);
        double lighter = Math.Max(l1, l2);
        double darker  = Math.Min(l1, l2);
        return (lighter + 0.05D) / (darker + 0.05D);
    }

    public static bool MeetsWcagAa(Color foreground, Color background, bool largeText = false)
        => ContrastRatio(foreground, background) >= (largeText ? 3.0D : 4.5D);

    private static double RelativeLuminance(Color color)
    {
        static double Channel(byte value)
        {
            double c = value / 255.0D;
            return c <= 0.03928D ? c / 12.92D : Math.Pow((c + 0.055D) / 1.055D, 2.4D);
        }

        return 0.2126D * Channel(color.R) + 0.7152D * Channel(color.G) + 0.0722D * Channel(color.B);
    }
}
