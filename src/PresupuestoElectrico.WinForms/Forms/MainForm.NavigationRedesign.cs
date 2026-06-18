using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private string NormalizeNavigationRequest(string? page)
    {
        string clean = string.IsNullOrWhiteSpace(page) ? "Dashboard" : page.Trim();

        if (clean.Equals("ListaCompra", StringComparison.OrdinalIgnoreCase))
        {
            projectSession.PendingBuscadorTab = "Compra";
            return "Buscador";
        }

        if (clean.Equals("AuditoriaPrecios", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("AuditoríaPrecios", StringComparison.OrdinalIgnoreCase))
        {
            projectSession.PendingBuscadorTab = "Auditoria";
            return "Buscador";
        }

        if (clean.Equals("Buscador", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("Materiales", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(projectSession.PendingBuscadorTab))
                projectSession.PendingBuscadorTab = "Catalogo";

            return "Buscador";
        }

        if (clean.Equals("Dashboard", StringComparison.OrdinalIgnoreCase))
        {
            dashboardActivePanel = "Resumen";
            return "Dashboard";
        }

        // Inicio abre el Centro de proyectos (no es lo mismo que el Dashboard/Resumen).
        if (clean.Equals("Inicio", StringComparison.OrdinalIgnoreCase))
            return "Inicio";

        // Monedas/UF ya no es una página principal: queda absorbida por Proyecto.
        if (clean.Equals("Monedas", StringComparison.OrdinalIgnoreCase))
            return "Proyecto";

        // Páginas de análisis heredadas: quedan como compatibilidad interna y vuelven al resumen.
        return clean;
    }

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

        // Accesos secundarios del flujo real de presupuestos eléctricos.
        Add("Centro de proyectos", () => Navigate("Inicio"));
        Add("Cubicación S.C.", () => Navigate("CubicacionSC"));
        Add("Plantillas de cubicación", () => Navigate("Plantillas"));
        menu.Items.Add(new ToolStripSeparator());
        Add("Configuración", () => Navigate("Preferencias"));

        if (experimental)
        {
            menu.Items.Add(new ToolStripSeparator());
            var expHeader = new ToolStripMenuItem("Funciones experimentales");
            expHeader.Enabled = false;
            expHeader.ForeColor = AppTheme.Muted;
            menu.Items.Add(expHeader);

            Add("  Resumen / Dashboard", () => Navigate("Dashboard"));
            Add("  Lista de compra", () => Navigate("ListaCompra"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripSeparator());
            Add("  Auditoría de precios", () => Navigate("AuditoriaPrecios"));
            Add("  Monedas (pantalla separada)", () => Navigate("Monedas"));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Preferencias", () => Navigate("Preferencias"));
        }

        Point location;
        try
        {
            location = PointToClient(Cursor.Position);
        }
        catch
        {
            location = new Point(Width / 2, AppTheme.Metrics.TitleBarHeight + AppTheme.Metrics.PageHeaderHeight);
        }

        menu.Show(this, location);
    }

    // Materiales hub moved to Features/Precios/PreciosPage.cs
}
