namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private MainFormNavigationService formNavigation = null!;

    private void InitializeNavigation()
    {
        formNavigation = new MainFormNavigationService(this);
        appNavigation = new AppNavigationService(formNavigation.Navigate);
    }

    private void Navigate(NavigationPage page) => formNavigation.Navigate(page);

    private void Navigate(string page) => formNavigation.Navigate(page);

    private void UpdateSidebarSelection() => formNavigation.UpdateSidebarSelection();
}
