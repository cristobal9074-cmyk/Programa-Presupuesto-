using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: builder explícito del layout base del shell.
/// MainForm queda como orquestador y esta clase concentra la creación de contenedores.
/// </summary>
internal sealed class ShellLayoutBuilder
{
    public ShellLayoutParts Build(int sidebarWidth)
    {
        var titleBar = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.SidebarDark,
            Name = "appTitleBar"
        };

        var body = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Name = "shellBody"
        };

        var main = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Name = "mainWorkspaceHost"
        };

        var sidebar = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = 116,
            BackColor = Color.White,
            Name = "sidebar"
        };

        body.Controls.Add(main);
        body.Controls.Add(sidebar);
        return new ShellLayoutParts(titleBar, body, main, sidebar);
    }

    public SmoothPanel BuildHeader()
    {
        return new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = AppTheme.Metrics.PageHeaderHeight,
            BackColor = AppTheme.Panel,
            Name = "pageHeader"
        };
    }

    public SmoothPanel BuildWorkspace()
    {
        return new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            AutoScroll = false,
            Name = "workspace"
        };
    }

    public SmoothPanel BuildHiddenToolbarCompatibilityPanel()
    {
        return new SmoothPanel
        {
            Height = 0,
            Visible = false,
            BackColor = AppTheme.Panel,
            Name = "legacyToolbarCompatibilityPanel"
        };
    }
}

internal sealed record ShellLayoutParts(SmoothPanel TitleBar, SmoothPanel Body, SmoothPanel Main, SmoothPanel Sidebar);

/// <summary>
/// Construye el modelo de breadcrumb sin depender de controles WinForms.
/// Esto permite testear navegación textual y evita lógica de ruta dentro de MainForm.
/// </summary>
internal sealed class BreadcrumbBuilder
{
    public IReadOnlyList<BreadcrumbSegmentModel> Build(
        string currentPage,
        string pageTitle,
        string? detail,
        Func<string, string>? pageLabel = null)
    {
        pageLabel ??= static p => p;
        string module = ResolveModule(currentPage);
        string moduleTarget = module switch
        {
            "Flujo de trabajo" => "Proyecto",
            "Recursos" => "Dashboard",
            "Herramientas" => "Dashboard",
            _ => "Dashboard"
        };

        var segments = new List<BreadcrumbSegmentModel>
        {
            new(module, moduleTarget, false),
            new(pageLabel(currentPage), currentPage, false)
        };

        if (!string.IsNullOrWhiteSpace(detail))
            segments.Add(new(detail.Trim(), currentPage, true));
        else
            segments[^1] = segments[^1] with { IsCurrent = true };

        return segments.Where(x => !string.IsNullOrWhiteSpace(x.Text)).ToArray();
    }

    public static string ResolveModule(string currentPage)
    {
        return currentPage switch
        {
            "Proyecto" or "Itemizado" or "Cubicacion" or "HojaCosto" or "RevisionFinal" or "Exportar" or "Monedas" => "Flujo de trabajo",
            "Buscador" or "ListaCompra" or "AuditoriaPrecios" or "Plantillas" or "Dashboard" or "Sensibilidad" or "AnalisisPro" or "AnalisisLive" => "Recursos",
            "Versiones" or "Comparador" or "ComparadorVisual" or "AdjuntosCubicacion" or "ManoObraJornada" or "CurvaSAvance" or "OfertaFirmaDigital" or "PreciosVencidos" or "Varianza" or "KanbanWorkflow" or "TimelinePartidas" or "AlertasProactivas" or "ImportacionInteligente" or "ReporteEjecutivo" or "Calculadora" or "Preferencias" or "OrdenesCambio" or "Clientes" => "Herramientas",
            _ => "Flujo de trabajo"
        };
    }
}

internal sealed record BreadcrumbSegmentModel(string Text, string PageKey, bool IsCurrent);

/// <summary>
/// Builder visual reutilizable para toolbars contextuales. MainForm decide qué acciones mostrar;
/// esta clase solo crea controles consistentes y reduce duplicación visual.
/// </summary>
internal sealed class ToolbarBuilder
{
    public FlowLayoutPanel CreateFlow(FlowDirection direction)
    {
        return new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = false,
            AutoSize = false,
            FlowDirection = direction,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
    }

    public Panel CreateSeparator()
    {
        return new Panel
        {
            Width = 1,
            Height = 26,
            Margin = AppTheme.Pad(AppTheme.SpaceSM, 3, AppTheme.SpaceSM, 3),
            BackColor = AppTheme.Border
        };
    }

    public Label CreateMiniCaption(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            Width = 50,
            Height = 30,
            Margin = AppTheme.Pad(AppTheme.SpaceXS, 1, 0, 1),
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleCenter
        };
    }
}

internal static class WorkspaceControlLifecycle
{
    public static void ClearAndDispose(Control? host)
    {
        if (host == null || host.IsDisposed) return;
        var old = host.Controls.Cast<Control>().ToArray();
        host.Controls.Clear();
        foreach (var control in old)
        {
            try { control.Dispose(); }
            catch { /* Un control visual no debe bloquear navegación. */ }
        }
    }
}
