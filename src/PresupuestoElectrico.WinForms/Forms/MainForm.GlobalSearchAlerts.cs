using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private GlobalSearchService globalSearch = null!;

    private void InitializeGlobalSearch() => globalSearch = new GlobalSearchService(this);

    private void ShowGlobalCommandPalette(Control? anchor = null) => globalSearch.ShowGlobalCommandPalette(anchor);
    private void UpdateAlertIndicators() => globalSearch.UpdateAlertIndicators();
    private void ShowAlertsPanel() => globalSearch.ShowAlertsPanel();
    private void ShowNotificationsFlyout() => globalSearch.ShowNotificationsFlyout();
    private void CloseNotificationsFlyout(bool animated) => globalSearch.CloseNotificationsFlyout(animated);
    private void InvalidateAlertCountCache() => globalSearch.InvalidateAlertCountCache();
    private List<string> EvaluateProactiveAlerts() => globalSearch.EvaluateProactiveAlerts();
    private void ShowProactiveAlertsConfig() => globalSearch.ShowProactiveAlertsConfig();
}
