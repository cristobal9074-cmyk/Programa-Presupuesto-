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
                ? "Sidebar compacto activado · sólo íconos"
                : "Sidebar expandido activado";
    }

    private void ApplySidebarCompactMode()
    {
        try
        {
            if (sidebar == null || sidebar.IsDisposed) return;
            bool topNavigation = sidebar.Dock == DockStyle.Top;
            if (topNavigation)
            {
                sidebar.Height = 174;
            }
            else
            {
                sidebar.Width = SidebarWidth();
            }

            foreach (var button in navButtons.Values)
                button.SetCompactMode(topNavigation ? false : sidebarCompactMode);

            foreach (var group in navGroups)
                group.SetCompactMode(topNavigation ? false : sidebarCompactMode);

            if (lblSidebarFooter != null && !lblSidebarFooter.IsDisposed)
            {
                lblSidebarFooter.Height = sidebarCompactMode ? 40 : 86;
                lblSidebarFooter.Text = sidebarCompactMode ? ProductVersionInfo.ProductVersionLabel : BuildSidebarFooterText();
                lblSidebarFooter.Font = sidebarCompactMode ? AppTheme.Fonts.Micro(FontStyle.Bold) : AppTheme.Fonts.Caption(FontStyle.Bold);
            }

            if (sidebarProjectCard != null && !sidebarProjectCard.IsDisposed && !topNavigation)
                sidebarProjectCard.Visible = !sidebarCompactMode;

            if (!topNavigation)
                ApplySidebarCompactToTree(sidebar);
            sidebar.PerformLayout();
            sidebar.Invalidate(true);
        }
        catch
        {
            // El modo compacto no debe bloquear navegación.
        }
    }

    private void ApplySidebarCompactToTree(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (string.Equals(c.AccessibleName, "SidebarCompactToggle", StringComparison.OrdinalIgnoreCase))
            {
                c.Text = sidebarCompactMode ? "»" : "«";
                c.Visible = true;
                if (c is Button toggleBtn)
                {
                    toggleBtn.AccessibleDescription = sidebarCompactMode
                        ? "Expandir menú lateral"
                        : "Compactar menú lateral a solo íconos";
                }
            }
            else if (c is Label label)
            {
                if (sidebarCompactMode)
                {
                    string text = label.Text ?? string.Empty;
                    if (text.Contains("Presupuesto", StringComparison.OrdinalIgnoreCase)
                        || text.Contains("Layout", StringComparison.OrdinalIgnoreCase))
                    {
                        label.Visible = false;
                    }
                }
                else
                {
                    label.Visible = true;
                }
            }

            ApplySidebarCompactToTree(c);
        }
    }

}
