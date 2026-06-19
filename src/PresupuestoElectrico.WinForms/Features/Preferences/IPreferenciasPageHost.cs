namespace PresupuestoElectrico;

public interface IPreferenciasPageHost
{
    float CurrentFontSize { get; }
    int MaterialGridPageSize { get; set; }
    bool SidebarCompactMode { get; set; }
    Form OwnerForm { get; }
    void ZoomIn();
    void ZoomOut();
    void ZoomReset();
    void ApplyThemeFromPreferences();
    void ApplySidebarCompactMode();
    void RefreshChrome();
    void ShowCorporateThemeDialog();
    void ShowReportDesignerDialog();
    void ShowProjectAlertRules();
    void SetStatus(string text);
    void Navigate(NavigationPage page);
}
