using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class DashboardSectionCardFactory
{
    // HTML .card + .card-header pattern
    public static Panel Create(string title, string subtitle = "")
    {
        var card = QBuilder.Card();
        var header = QBuilder.CardHeader(title, subtitle);
        header.Dock = DockStyle.Top;

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = new Padding(0)
        };

        card.Controls.Add(body);
        card.Controls.Add(header);
        return card;
    }

    public static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = Color.FromArgb(0xED, 0xF0, 0xF5),
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowTemplate = { Height = 34 },
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 36
        };
        ApplyHtmlTableTheme(grid);
        return grid;
    }

    // HTML .data-table theme
    public static void ApplyHtmlTableTheme(DataGridView grid)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(0xF7, 0xF9, 0xFB),
            ForeColor = Color.FromArgb(0x6F, 0x7D, 0x8E),
            Font = new System.Drawing.Font("Segoe UI", 6.5f, FontStyle.Bold),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            SelectionBackColor = Color.FromArgb(0xF7, 0xF9, 0xFB),
            SelectionForeColor = Color.FromArgb(0x6F, 0x7D, 0x8E)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.Panel,
            ForeColor = Color.FromArgb(0x31, 0x46, 0x5E),
            Font = new System.Drawing.Font("Segoe UI", 8f),
            SelectionBackColor = Color.FromArgb(0xED, 0xF4, 0xFF),
            SelectionForeColor = Color.FromArgb(0x31, 0x46, 0x5E),
            Padding = new Padding(2, 0, 2, 0)
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = AppTheme.Panel
        };
    }
}
