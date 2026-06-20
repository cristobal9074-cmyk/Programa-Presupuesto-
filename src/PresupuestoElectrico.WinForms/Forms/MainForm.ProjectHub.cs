using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectHubService projectHub = null!;

    internal Form ShellForm => this;

    Form IProjectLifecycleShell.ShellForm => this;
    MainForm.ShellPresentationAccessor IProjectLifecycleShell.ShellPresentation => ShellPresentation;
    MainForm.ShellNavigationAccessor IProjectLifecycleShell.ShellNavigation => ShellNavigation;
    MainForm.ShellLayoutAccessor IProjectLifecycleShell.ShellLayout => ShellLayout;
    MainForm.ShellOperationsAccessor IProjectLifecycleShell.ShellOps => ShellOps;
    MainForm.ShellPersistenceAccessor IProjectLifecycleShell.ShellPersistence => ShellPersistence;
    MainForm.ShellProjectStateAccessor IProjectLifecycleShell.ShellState => ShellState;

    private void InitializeProjectHub() => projectHub = new ProjectHubService(this);

    internal void ShowProjectSwitcherFlyout() => projectHub.ShowProjectSwitcherFlyout();

    private void EnsureProjectWorkspaceShell() => projectHub.EnsureProjectWorkspaceShell();

    private async Task LoadProjectWithProgressAsync() => await projectHub.LoadProjectWithProgressAsync();

    private void StartNewProjectWizardFromCenter() => projectHub.StartNewProjectWizardFromCenter();
}
