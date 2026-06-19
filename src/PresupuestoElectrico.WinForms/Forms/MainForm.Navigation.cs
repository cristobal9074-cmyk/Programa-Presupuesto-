namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void InitializeNavigation()
    {
        appNavigation = new AppNavigationService();
    }

    private void Navigate(NavigationPage page) => appNavigation.Navigate(page);

    private void Navigate(string page) => appNavigation.Navigate(page);

    private void UpdateSidebarSelection() => ShellLayout.AppNavigationBar?.SetActivePage(appNavigation.CurrentKey);
}
