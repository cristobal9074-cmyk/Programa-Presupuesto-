using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowSecondaryToolsMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        void Add(string text, Action action)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        bool experimental = _prefs?.ExperimentalFeaturesEnabled ?? false;

        Add("Centro de proyectos", () => Navigate(NavigationPage.Inicio));
        Add("Cubicación S.C.", () => Navigate(NavigationPage.CubicacionSC));
        Add("Plantillas de cubicación", () => Navigate(NavigationPage.Plantillas));
        Add("Conjuntos eléctricos", () => Navigate(NavigationPage.ConjuntosElectricos));
        menu.Items.Add(new ToolStripSeparator());
        Add("Configuración", () => Navigate(NavigationPage.Preferencias));

        if (experimental)
        {
            menu.Items.Add(new ToolStripSeparator());
            var expHeader = new ToolStripMenuItem("Funciones experimentales")
            {
                Enabled = false,
                ForeColor = AppTheme.Muted
            };
            menu.Items.Add(expHeader);
            Add("  Resumen / Dashboard", () => Navigate(NavigationPage.Dashboard));
            Add("  Lista de compra", () => Navigate(NavigationPage.ListaCompra));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Auditoría de precios", () => Navigate(NavigationPage.AuditoriaPrecios));
            Add("  Monedas (pantalla separada)", () => Navigate(NavigationPage.Monedas));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Preferencias", () => Navigate(NavigationPage.Preferencias));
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
