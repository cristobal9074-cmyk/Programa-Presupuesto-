using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Punto de extensión para descomponer MainForm.Shell.cs.
/// Esta clase encapsula la creación de contenedores base y deja MainForm como orquestador.
/// </summary>
public sealed class ShellBuilder
{
    public (SmoothPanel TitleBar, SmoothPanel Body, SmoothPanel Main, SmoothPanel Sidebar) CreateBaseShell(int navBarHeight)
    {
        var titleBar = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.SidebarDark
        };

        var body = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg };
        var main = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg };
        var sidebar = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = navBarHeight,
            BackColor = AppTheme.Panel,
            Name = "navigationBarHost"
        };

        body.Controls.Add(main);
        body.Controls.Add(sidebar);
        return (titleBar, body, main, sidebar);
    }
}

/// <summary>
/// Controlador liviano de navegación lateral: estado activo, modo compacto y refresco de proyecto.
/// </summary>
public sealed class SidebarController
{
    public void ApplyCompactMode(Control sidebar, bool compact)
    {
        if (sidebar == null || sidebar.IsDisposed) return;
        foreach (Control child in sidebar.Controls)
        {
            if (child is SidebarProjectCard projectCard)
                projectCard.Visible = !compact;
            if (child is SidebarNavButton nav)
                nav.SetCompactMode(compact);
            if (child is SidebarModuleGroup group)
                group.SetCompactMode(compact);
        }
    }
}

/// <summary>
/// Aísla decisiones de chrome/ventana para migrar DWM/DPI sin tocar la navegación.
/// </summary>
public sealed class WindowChromeManager
{
    public Rectangle GetWorkingArea(Form form)
    {
        if (form == null || form.IsDisposed)
            return Rectangle.Empty;

        try { return Screen.FromControl(form).WorkingArea; }
        catch { return Rectangle.Empty; }
    }
}

/// <summary>
/// API central para estados de la barra inferior. Permite testear copy/colores sin reconstruir MainForm.
/// </summary>
public sealed class StatusBarController
{
    public (string Text, Color DotColor) BuildState(string state, string detail, string project, bool dirty)
    {
        string text = string.IsNullOrWhiteSpace(detail)
            ? $"{state} · {project}"
            : $"{state} · {detail} · {project}";
        return (text, dirty ? AppTheme.Amber : AppTheme.Green);
    }
}
