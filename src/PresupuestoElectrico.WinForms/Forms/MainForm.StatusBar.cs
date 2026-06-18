using System;
using System.Drawing;
using System.Net.NetworkInformation;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void InstallConnectivityStatusUpdates()
    {
        if (sidebarConnectivityEventsInstalled) return;
        sidebarConnectivityEventsInstalled = true;

        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            SafeBeginInvoke(UpdateConnectivityStatusBar);
    }

    private static string GetConnectivityStatusLabel()
    {
        try
        {
            return NetworkInterface.GetIsNetworkAvailable() ? "Red conectada" : "Sin red";
        }
        catch
        {
            return "Red no disponible";
        }
    }

    private static string GetProductVersionLabel()
        => ProductVersionInfo.ProductVersionLabel;

    private void UpdateConnectivityStatusBar()
    {
        try
        {
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateConnectivity(GetConnectivityStatusLabel(), AppTheme.Green);
                modernStatusBar.UpdateVersion(GetProductVersionLabel());
            }
        }
        catch
        {
        }
    }

    private void UpdateModernStatusBar(string state, string detail = "", Color? dotColor = null)
    {
        try
        {
            if (modernStatusBar != null)
            {
                string project = ProjectTitle();
                modernStatusBar.UpdateStatusText(string.IsNullOrWhiteSpace(detail)
                    ? $"{state} · {project}"
                    : $"{state} · {detail} · {project}");

                modernStatusBar.UpdateStatusColor(dotColor ?? AppTheme.Green);
            }

            UpdateBudgetStatusBar();
            UpdateAutoSaveStatusBar();
            UpdateAlertIndicators();
            UpdateConnectivityStatusBar();
        }
        catch
        {
            // La barra de estado no debe bloquear el funcionamiento principal.
        }
    }
}
