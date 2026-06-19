using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectHubService projectHub = null!;

    private void InitializeProjectHub() => projectHub = new ProjectHubService(this);

    private void ShowProjectCenter() => projectHub.ShowProjectCenter();

    internal void ShowProjectSwitcherFlyout() => projectHub.ShowProjectSwitcherFlyout();

    private void EnsureProjectWorkspaceShell() => projectHub.EnsureProjectWorkspaceShell();

    private async Task LoadProjectWithProgressAsync() => await projectHub.LoadProjectWithProgressAsync();

    private void StartNewProjectWizardFromCenter() => projectHub.StartNewProjectWizardFromCenter();
}
