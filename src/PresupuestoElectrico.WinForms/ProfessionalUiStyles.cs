using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class ProfessionalUiStyles
{
    public static Color InputBack => AppTheme.IsDarkMode ? AppTheme.PanelSoft : Color.White;
    public static Color InputBorder => AppTheme.IsDarkMode ? AppTheme.Border : Color.FromArgb(194, 205, 220);
    public static Color ExcelSelection => AppTheme.IsDarkMode ? Color.FromArgb(38, 66, 105) : Color.FromArgb(209, 231, 255);

    public static void ApplyTableGrid(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        AppTheme.ApplyProfessionalGridTheme(grid);
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.DefaultCellStyle.Padding = AppTheme.Pad(8, 2, 8, 2);
        grid.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(8, 4, 8, 4);
        grid.DefaultCellStyle.SelectionBackColor = ExcelSelection;
        grid.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = ExcelSelection;
        grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
    }

    public static void ApplyExcelGrid(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        ApplyTableGrid(grid);
        grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        grid.GridColor = AppTheme.IsDarkMode ? AppTheme.Border : Color.FromArgb(218, 225, 235);
        grid.RowTemplate.Height = Math.Max(32, AppTheme.Metrics.GridRowHeight);
        grid.ColumnHeadersHeight = Math.Max(38, AppTheme.Metrics.GridHeaderHeight);
        grid.DefaultCellStyle.Font = AppTheme.Fonts.Table();
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }

    public static void ApplyTextInput(TextBox textBox)
    {
        if (textBox == null || textBox.IsDisposed) return;

        textBox.BorderStyle = BorderStyle.FixedSingle;
        textBox.BackColor = InputBack;
        textBox.ForeColor = AppTheme.TextDark;
        textBox.Font = AppTheme.Fonts.Body();
        textBox.Margin = AppTheme.Pad(AppTheme.SpaceXS, AppTheme.SpaceXS, AppTheme.SpaceXS, AppTheme.SpaceSM);
    }

    public static void ApplyComboInput(ComboBox combo)
    {
        if (combo == null || combo.IsDisposed) return;

        combo.FlatStyle = FlatStyle.Flat;
        combo.BackColor = InputBack;
        combo.ForeColor = AppTheme.TextDark;
        combo.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
        combo.Margin = AppTheme.Pad(AppTheme.SpaceXS, AppTheme.SpaceXS, AppTheme.SpaceXS, AppTheme.SpaceSM);
    }
}
