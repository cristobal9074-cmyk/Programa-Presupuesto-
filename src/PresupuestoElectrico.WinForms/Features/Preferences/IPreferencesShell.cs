using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IPreferencesShell
{
    // Ventana
    FormWindowState WindowState { get; set; }
    Rectangle Bounds { get; set; }
    void ApplyCustomMaximizedBounds();

    // Fuente global
    float FontSize { get; set; }

    // Estado de navegación (solo lectura)
    string CurrentPage { get; }
    string CurrentProjectPath { get; }

    // Grillas
    int MaterialGridPageSize { get; set; }
    int CubicacionGridPageSize { set; }

    // Sidebar
    bool SidebarCompactMode { get; set; }

    // Presentación
    void ApplyThemeFromPreferences();
    void RefreshChrome();
    void SetStatus(string text);
}
