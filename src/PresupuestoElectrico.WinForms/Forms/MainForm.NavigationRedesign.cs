using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowSecondaryToolsMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        void Add(string text, AppRoute route)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) => appNavigation.NavigateTo(route);
            menu.Items.Add(item);
        }

        bool experimental = _prefs?.ExperimentalFeaturesEnabled ?? false;

        foreach (var entry in ShellNavigationCatalog.SecondaryTools)
        {
            Add(entry.Text, entry.Route);
        }

        if (experimental)
        {
            menu.Items.Add(new ToolStripSeparator());
            var expHeader = new ToolStripMenuItem("Funciones experimentales")
            {
                Enabled = false,
                ForeColor = AppTheme.Muted
            };
            menu.Items.Add(expHeader);

            foreach (var entry in ShellNavigationCatalog.ExperimentalTools)
            {
                Add($"  {entry.Text}", entry.Route);
            }
        }

        Point location;
        try
        {
            location = PointToClient(Cursor.Position);
        }
        catch
        {
            location = new Point(Width / 2, AppTheme.Metrics.TitleBarHeight + AppTheme.Metrics.NavigationBarHeight);
        }

        menu.Show(this, location);
    }
}
