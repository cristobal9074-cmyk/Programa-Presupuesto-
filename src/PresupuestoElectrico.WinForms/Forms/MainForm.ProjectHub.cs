using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectHubService projectHub = null!;

    internal Form ShellForm => this;

    Form IProjectLifecycleShell.ShellForm => this;
    Form IProjectHubShell.ShellForm => this;
    MainForm.ShellPresentationAccessor IProjectLifecycleShell.ShellPresentation => ShellPresentation;
    MainForm.ShellPresentationAccessor IProjectHubShell.ShellPresentation => ShellPresentation;
    MainForm.ShellNavigationAccessor IProjectLifecycleShell.ShellNavigation => ShellNavigation;
    MainForm.ShellNavigationAccessor IProjectHubShell.ShellNavigation => ShellNavigation;
    MainForm.ShellLayoutAccessor IProjectLifecycleShell.ShellLayout => ShellLayout;
    MainForm.ShellLayoutAccessor IProjectHubShell.ShellLayout => ShellLayout;
    MainForm.ShellOperationsAccessor IProjectLifecycleShell.ShellOps => ShellOps;
    MainForm.ShellOperationsAccessor IProjectHubShell.ShellOps => ShellOps;
    MainForm.ShellPersistenceAccessor IProjectLifecycleShell.ShellPersistence => ShellPersistence;
    MainForm.ShellPersistenceAccessor IProjectHubShell.ShellPersistence => ShellPersistence;
    MainForm.ShellProjectStateAccessor IProjectLifecycleShell.ShellState => ShellState;
    MainForm.ShellProjectStateAccessor IProjectHubShell.ShellState => ShellState;

    private void InitializeProjectHub() => projectHub = new ProjectHubService(this, this);

    internal void ShowProjectSwitcherFlyout() => projectHub.ShowProjectSwitcherFlyout();

    private void EnsureProjectWorkspaceShell() => projectHub.EnsureProjectWorkspaceShell();

    private async Task LoadProjectWithProgressAsync() => await projectHub.LoadProjectWithProgressAsync();

    private void StartNewProjectWizardFromCenter() => projectHub.StartNewProjectWizardFromCenter();
}
