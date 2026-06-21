using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed record GridSemanticStyle(Color BackColor, Color ForeColor, string Badge, string Tooltip);

/// <summary>
/// Reglas semánticas centralizadas para que las grillas dejen de ser tablas planas.
/// Hist. agrega spark-bars, semáforo visual de desviación y menú de columnas configurable.
/// </summary>
public static class GridConditionalFormatter
{
    private static readonly HashSet<int> SparkSubscribedGrids = new();

    public static GridSemanticStyle ForMaterial(MaterialRow material, int rowIndex)
    {
        if (material == null)
            return Default(rowIndex);

        string estado = (material.EstadoPrecio ?? string.Empty).Trim();
        if (material.MatUf <= 0m && material.MoUf <= 0m)
            return new GridSemanticStyle(AppTheme.ErrorSoft, AppTheme.TextDark, "SIN PRECIO", "Material sin precio unitario: revisar antes de ofertar.");

        if (material.PrecioAntiguedadDias >= 180)
            return new GridSemanticStyle(AppTheme.ErrorSoft, AppTheme.TextDark, "+180 DÍAS", "Precio vencido: conviene pedir actualización al proveedor.");

        if (material.PrecioAntiguedadDias >= 90)
            return new GridSemanticStyle(AppTheme.WarningSoft, AppTheme.TextDark, "+90 DÍAS", "Precio antiguo: revisar vigencia comercial.");

        if (estado.Contains("revis", StringComparison.OrdinalIgnoreCase) || estado.Contains("valid", StringComparison.OrdinalIgnoreCase))
            return new GridSemanticStyle(AppTheme.WarningSoft, AppTheme.TextDark, "REVISAR", "Precio importado o manual pendiente de validación.");

        if (IsElectricalHighSignal(material))
            return new GridSemanticStyle(AppTheme.InfoSoft, AppTheme.TextDark, "ELÉCTRICO", "Coincidencia técnica frecuente: canalización, cable, conductor, tablero o PVC.");

        return Default(rowIndex);
    }

    public static GridSemanticStyle ForItemizado(ItemizadoRow item, bool hasCubicacion, bool hasApu, int rowIndex)
    {
        if (item == null)
            return Default(rowIndex);

        if (item.EsTitulo)
            return new GridSemanticStyle(AppTheme.Navy, AppTheme.OnPrimary, "TÍTULO", "Capítulo o título de itemizado.");

        if (!hasCubicacion)
            return new GridSemanticStyle(AppTheme.ErrorSoft, AppTheme.TextDark, "SIN CUBICAR", "Partida sin líneas de cubicación valorizadas.");

        if (!hasApu)
            return new GridSemanticStyle(AppTheme.WarningSoft, AppTheme.TextDark, "SIN APU", "Partida cubicada pero sin APU completo.");

        return new GridSemanticStyle(AppTheme.SuccessSoft, AppTheme.TextDark, "OK", "Partida cubicada y con APU disponible.");
    }

    public static void ApplyRowStyle(DataGridViewRow row, GridSemanticStyle style)
    {
        if (row == null) return;
        row.DefaultCellStyle.BackColor = style.BackColor;
        row.DefaultCellStyle.ForeColor = style.ForeColor;
        row.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        row.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;

        if (!string.IsNullOrWhiteSpace(style.Tooltip))
        {
            foreach (DataGridViewCell cell in row.Cells)
                cell.ToolTipText = style.Tooltip;
        }
    }

    /// <summary>
    /// Dibuja una mini-barra semáforo dentro de una celda. Pensado para precio unitario,
    /// varianza o total UF: verde bajo, amarillo medio, rojo alto.
    /// </summary>
    public static void AddSparkBar(DataGridView grid, DataGridViewCellPaintingEventArgs e, decimal value, decimal maxValue, string? label = null)
    {
        if (grid == null || e.Graphics == null || e.RowIndex < 0 || e.ColumnIndex < 0) return;

        e.Handled = true;
        e.PaintBackground(e.ClipBounds, true);

        Rectangle bounds = e.CellBounds;
        bounds.Inflate(-5, -7);
        if (bounds.Width <= 6 || bounds.Height <= 4)
        {
            e.PaintContent(e.ClipBounds);
            return;
        }

        decimal safeMax = Math.Max(0.0001m, maxValue);
        float ratio = (float)Math.Max(0m, Math.Min(1m, value / safeMax));
        Color color = ratio >= 0.80f ? AppTheme.Red : ratio >= 0.55f ? AppTheme.Orange : AppTheme.Green;

        using var bg = new SolidBrush(Mix(color, AppTheme.Panel, 0.84F));
        using var fill = new LinearGradientBrush(bounds, Mix(color, AppTheme.Panel, 0.32F), color, LinearGradientMode.Horizontal);
        using var border = new Pen(Mix(color, Color.Black, 0.18F));

        var track = new Rectangle(bounds.Left, bounds.Top + Math.Max(0, bounds.Height / 2 - 4), bounds.Width, 8);
        GridGraphicsExtensions.FillRoundedRectangle(e.Graphics, bg, track, 4);
        var bar = new Rectangle(track.Left, track.Top, Math.Max(3, (int)(track.Width * ratio)), track.Height);
        GridGraphicsExtensions.FillRoundedRectangle(e.Graphics, fill, bar, 4);
        e.Graphics.DrawRoundedRectangle(border, track, 4);

        string text = string.IsNullOrWhiteSpace(label) ? Convert.ToString(e.FormattedValue) ?? string.Empty : label;
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        var textRect = new Rectangle(e.CellBounds.Left + 6, e.CellBounds.Top, e.CellBounds.Width - 12, e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics, text, grid.DefaultCellStyle.Font ?? AppTheme.Fonts.Table(), textRect, AppTheme.TextDark, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    public static void PaintNumericSparkBarIfNeeded(DataGridView grid, DataGridViewCellPaintingEventArgs e, decimal maxValue)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        string name = grid.Columns[e.ColumnIndex].Name ?? string.Empty;
        string header = grid.Columns[e.ColumnIndex].HeaderText ?? string.Empty;
        string key = $"{name} {header}";
        if (!key.Contains("UF", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("PRECIO", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("TOTAL", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("VAR", StringComparison.OrdinalIgnoreCase))
            return;

        if (TryReadDecimal(e.Value, out decimal value))
            AddSparkBar(grid, e, value, maxValue, value.ToString("N3"));
    }

    public static void EnableSparkBars(DataGridView grid, Func<decimal> maxValueProvider)
    {
        if (grid == null || grid.IsDisposed) return;
        int key = grid.GetHashCode();
        if (!SparkSubscribedGrids.Add(key)) return;
        grid.Disposed += (_, _) => SparkSubscribedGrids.Remove(key);
        grid.CellPainting += (_, e) =>
        {
            try { PaintNumericSparkBarIfNeeded(grid, e, Math.Max(0.0001m, maxValueProvider())); }
            catch { /* El formato visual nunca debe bloquear edición. */ }
        };
    }

    public static void EnableColumnConfigurationMenu(DataGridView grid, string gridName, UserPreferences prefs, Action savePreferences)
    {
        if (grid == null || grid.IsDisposed || prefs == null) return;
        if (grid.ContextMenuStrip?.Name == $"ctxColumns_{gridName}") return;

        var menu = new ContextMenuStrip { Name = $"ctxColumns_{gridName}" };
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            menu.Items.Add($"Columnas · {gridName}").Enabled = false;
            menu.Items.Add(new ToolStripSeparator());

            foreach (DataGridViewColumn col in grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex))
            {
                var item = new ToolStripMenuItem(col.HeaderText) { Checked = col.Visible, CheckOnClick = true, Tag = col };
                item.CheckedChanged += (_, _) =>
                {
                    if (item.Tag is DataGridViewColumn column)
                    {
                        column.Visible = item.Checked;
                        SaveColumnLayout(grid, gridName, prefs);
                        savePreferences();
                    }
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            var showAll = new ToolStripMenuItem("Mostrar todas");
            showAll.Click += (_, _) =>
            {
                foreach (DataGridViewColumn col in grid.Columns) col.Visible = true;
                SaveColumnLayout(grid, gridName, prefs);
                savePreferences();
            };
            menu.Items.Add(showAll);
        };

        grid.ContextMenuStrip = menu;
        grid.AllowUserToOrderColumns = true;
    }

    private static void SaveColumnLayout(DataGridView grid, string gridName, UserPreferences prefs)
    {
        prefs.GridColumnWidths[gridName] = grid.Columns.Cast<DataGridViewColumn>().ToDictionary(c => c.Name, c => c.Width);
        prefs.GridColumnDisplayIndexes[gridName] = grid.Columns.Cast<DataGridViewColumn>().ToDictionary(c => c.Name, c => c.DisplayIndex);
        prefs.GridHiddenColumns[gridName] = grid.Columns.Cast<DataGridViewColumn>().Where(c => !c.Visible).Select(c => c.Name).ToList();
    }

    private static bool TryReadDecimal(object? value, out decimal result)
    {
        result = 0m;
        if (value == null) return false;
        if (value is decimal d) { result = Math.Abs(d); return true; }
        if (value is double db) { result = Math.Abs((decimal)db); return true; }
        if (value is float f) { result = Math.Abs((decimal)f); return true; }
        if (value is int i) { result = Math.Abs(i); return true; }
        if (decimal.TryParse(Convert.ToString(value), out decimal parsed))
        {
            result = Math.Abs(parsed);
            return true;
        }
        return false;
    }

    private static Color Mix(Color foreground, Color background, float backgroundAmount)
    {
        float fg = 1F - Math.Clamp(backgroundAmount, 0F, 1F);
        float bg = Math.Clamp(backgroundAmount, 0F, 1F);
        return Color.FromArgb(
            (int)(foreground.R * fg + background.R * bg),
            (int)(foreground.G * fg + background.G * bg),
            (int)(foreground.B * fg + background.B * bg));
    }

    private static GridSemanticStyle Default(int rowIndex)
        => new(rowIndex % 2 == 0 ? AppTheme.Panel : AppTheme.GridAlt, AppTheme.TextDark, string.Empty, string.Empty);

    private static bool IsElectricalHighSignal(MaterialRow material)
    {
        string haystack = $"{material.Codigo} {material.Descripcion} {material.Categoria} {material.Subcategoria} {material.Subcategoria2}";
        string[] tokens = { "PVC", "CONDUIT", "EMT", "CABLE", "CONDUCTOR", "THHN", "TABLERO", "BANDEJA", "CANALIZ" };
        return tokens.Any(t => haystack.Contains(t, StringComparison.OrdinalIgnoreCase));
    }
}

internal static class GridGraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics g, Brush brush, Rectangle rect, int radius)
    {
        using var path = Rounded(rect, radius);
        g.FillPath(brush, path);
    }

    public static void DrawRoundedRectangle(this Graphics g, Pen pen, Rectangle rect, int radius)
    {
        using var path = Rounded(rect, radius);
        g.DrawPath(pen, path);
    }

    private static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        int d = Math.Max(1, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
