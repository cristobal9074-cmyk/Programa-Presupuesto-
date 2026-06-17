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
            materialesActiveTab = "Compra";
            return "Buscador";
        }

        if (clean.Equals("AuditoriaPrecios", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("AuditoríaPrecios", StringComparison.OrdinalIgnoreCase))
        {
            materialesActiveTab = "Auditoria";
            return "Buscador";
        }

        if (clean.Equals("Buscador", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("Materiales", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(materialesActiveTab))
                materialesActiveTab = "Catalogo";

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

        // Páginas de reportes duplicadas: el Dashboard ejecutivo absorbe sus mejores vistas.
        if (clean.Equals("AnalisisPro", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("AnalisisLive", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("Sensibilidad", StringComparison.OrdinalIgnoreCase))
        {
            dashboardActivePanel = clean.Equals("Sensibilidad", StringComparison.OrdinalIgnoreCase)
                ? "Sensibilidad"
                : "Resumen";
            return "Dashboard";
        }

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

        // Accesos secundarios principales (siempre visibles)
        Add("Materiales", () => Navigate("Buscador"));
        Add("Cubicación S.C.", () => Navigate("CubicacionSC"));
        Add("Mediciones", () => Navigate("Mediciones"));
        menu.Items.Add(new ToolStripSeparator());
        Add("Versiones", () => Navigate("Versiones"));
        Add("Configuración", () => Navigate("Preferencias"));

        if (experimental)
        {
            menu.Items.Add(new ToolStripSeparator());
            var expHeader = new ToolStripMenuItem("Funciones experimentales");
            expHeader.Enabled = false;
            expHeader.ForeColor = AppTheme.Muted;
            menu.Items.Add(expHeader);

            Add("  Centro de proyectos", () => Navigate("Inicio"));
            Add("  Resumen / Dashboard", () => Navigate("Dashboard"));
            Add("  Lista de compra", () => Navigate("ListaCompra"));
            Add("  Comparador de versiones", () => Navigate("Comparador"));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Órdenes de cambio", () => Navigate("OrdenesCambio"));
            Add("  Estados de pago", () => Navigate("EstadosPago"));
            Add("  Clientes / CRM", () => Navigate("Clientes"));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Panel de varianza", () => Navigate("Varianza"));
            Add("  Mano de obra por jornada", () => Navigate("ManoObraJornada"));
            Add("  Vencimiento de precios", () => Navigate("PreciosVencidos"));
            Add("  Hoja de cálculos", () => Navigate("Calculadora"));
            Add("  Análisis Pro / Live", () => Navigate("AnalisisPro"));
            Add("  Análisis de sensibilidad", () => Navigate("Sensibilidad"));
            Add("  Auditoría de precios", () => Navigate("AuditoriaPrecios"));
            Add("  Importación inteligente", () => Navigate("ImportacionInteligente"));
            Add("  Reajuste de precios", () => Navigate("ReajustePrecios"));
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

    private Panel BuildMaterialesHub()
    {
        var root = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.Controls.Add(layout);

        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 6, AppTheme.SpaceMD, 4),
            Margin = AppTheme.Pad(0)
        };
        layout.Controls.Add(tabBar, 0, 0);

        var content = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.Controls.Add(content, 0, 1);

        var buttons = new List<Button>();
        var btnCatalogo = MaterialesTabButton("Catálogo", "Catalogo");
        var btnCompra = MaterialesTabButton("Lista de compra", "Compra");
        var btnAuditoria = MaterialesTabButton("Auditoría", "Auditoria");
        buttons.Add(btnCatalogo);
        buttons.Add(btnCompra);
        buttons.Add(btnAuditoria);

        tabBar.Controls.Add(btnCatalogo);
        tabBar.Controls.Add(btnCompra);
        tabBar.Controls.Add(btnAuditoria);

        btnCatalogo.Click += (_, _) => ActivateMaterialesTab(content, buttons, "Catalogo");
        btnCompra.Click += (_, _) => ActivateMaterialesTab(content, buttons, "Compra");
        btnAuditoria.Click += (_, _) => ActivateMaterialesTab(content, buttons, "Auditoria");

        ActivateMaterialesTab(content, buttons, materialesActiveTab);
        return root;
    }

    private Button MaterialesTabButton(string text, string key)
    {
        var button = new Button
        {
            Text = text,
            Tag = key,
            Width = key == "Compra" ? 142 : 112,
            Height = 32,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private void ActivateMaterialesTab(Panel content, IEnumerable<Button> buttons, string? tab)
    {
        string clean = string.IsNullOrWhiteSpace(tab) ? "Catalogo" : tab.Trim();
        if (!clean.Equals("Compra", StringComparison.OrdinalIgnoreCase) &&
            !clean.Equals("Auditoria", StringComparison.OrdinalIgnoreCase))
        {
            clean = "Catalogo";
        }

        materialesActiveTab = clean;

        foreach (var button in buttons)
        {
            bool active = string.Equals(Convert.ToString(button.Tag), clean, StringComparison.OrdinalIgnoreCase);
            button.BackColor = active ? AppTheme.Blue : AppTheme.Panel;
            button.ForeColor = active ? Color.White : AppTheme.Navy;
            button.FlatAppearance.BorderColor = active ? AppTheme.Blue : AppTheme.Border;
            button.FlatAppearance.MouseOverBackColor = active ? AppTheme.Blue : AppTheme.LightBlue;
        }

        content.SuspendLayout();
        try
        {
            content.Controls.Clear();
            Panel card = clean switch
            {
                "Compra" => BuildListaCompraCard(),
                "Auditoria" => BuildPriceAuditCard(),
                _ => BuildMaterialSearchCard()
            };
            content.Controls.Add(card);
        }
        finally
        {
            content.ResumeLayout(true);
        }

        UpdateHeaderBreadcrumbText();
        UpdateModernStatusBar("Listo", $"Materiales · {MaterialesTabTitle(clean)}");
    }

    private string MaterialesTabTitle(string tab)
    {
        return tab switch
        {
            "Compra" => "Lista de compra",
            "Auditoria" => "Auditoría de precios",
            _ => "Catálogo"
        };
    }
}
