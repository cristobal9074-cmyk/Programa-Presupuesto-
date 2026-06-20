using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowSecondaryToolsMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = AppTheme.Fonts.Body() };

        string? currentHeader = null;
        foreach (var (header, text, route) in ShellNavigationCatalog.StageSubPages)
        {
            if (header != currentHeader)
            {
                if (currentHeader != null)
                    menu.Items.Add(new ToolStripSeparator());

                if (header != null)
                {
                    menu.Items.Add(new ToolStripMenuItem(header) { Enabled = false, ForeColor = AppTheme.Muted });
                }

                currentHeader = header;
            }

            var item = new ToolStripMenuItem(header != null ? $"  {text}" : text);
            var capturedRoute = route;
            item.Click += (_, _) => appNavigation.NavigateTo(capturedRoute);
            menu.Items.Add(item);
        }

        Point location;
        try { location = PointToClient(Cursor.Position); }
        catch { location = new Point(Width / 2, AppTheme.Metrics.TitleBarHeight + AppTheme.Metrics.NavigationBarHeight); }

        menu.Show(this, location);
    }
}
