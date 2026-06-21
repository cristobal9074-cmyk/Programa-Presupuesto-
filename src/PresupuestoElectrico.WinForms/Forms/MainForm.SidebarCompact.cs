using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int SidebarWidth() => sidebarCompactMode ? AppTheme.Metrics.SidebarCompactWidth : AppTheme.Metrics.SidebarWidth;

    private void ToggleSidebarCompactMode()
    {
        sidebarCompactMode = !sidebarCompactMode;
        _prefs.SidebarCompactMode = sidebarCompactMode;
        UserPreferencesStore.Save(_prefs);
        ApplySidebarCompactMode();
        if (status != null && !status.IsDisposed)
            status.Text = sidebarCompactMode
                ? "Navegación compacta activada · sólo íconos"
                : "Navegación expandida activada";
    }

    private void ApplySidebarCompactMode()
    {
        try
        {
            if (sidebar == null || sidebar.IsDisposed) return;
            sidebar.Height = AppNavigationBar.TotalHeight;
            sidebar.PerformLayout();
            sidebar.Invalidate(true);
        }
        catch
        {
            // El modo compacto no debe bloquear navegación.
        }
    }

}
